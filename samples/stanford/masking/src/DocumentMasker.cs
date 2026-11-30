using System.Globalization;
using System.Xml.Linq;
using Forestry.Raindrop;

namespace Forestry.Samples.StanForD.Masking
{
    /// <summary>
    /// Masks one StanForD document with the allow-list rules (StanForD spec 002, research R12-R15): kept
    /// elements stay as written, removed ones go, every other value gets its mask from the mapping
    /// </summary>
    /// <remarks>
    /// The document is changed in place and returned. Whitespace is kept as loaded, so only masked text
    /// changes (R15). An element or attribute without a rule refuses the whole document (FR-014): nothing of
    /// it is masked or written.
    /// </remarks>
    public sealed class DocumentMasker
    {
        private readonly MaskingRules _rules;

        private readonly MaskingMap _map;

        private readonly IdentityFactory _contracts;

        private readonly Random _random = new();

        /// <param name="rules">The allow-list</param>
        /// <param name="map">The mapping masks come from and are added to</param>
        /// <param name="clock">The clock new contract numbers are made with; the system's by default</param>
        public DocumentMasker(MaskingRules rules, MaskingMap map, TimeProvider? clock = null)
        {
            _rules = rules;
            _map = map;
            clock ??= TimeProvider.System;

            // R13: 8 digits, no prefix or separator; a 12-hour lifetime from an hour ago holds one run
            IdentityOptions options = new()
            {
                Prefix = "",
                Separator = null,
                Alphabet = IdentityAlphabet.Digits,
                Length = 8,
                Lifetime = TimeSpan.FromHours(12),
                CreationRate = 1000,
                Epoch = clock.GetUtcNow().AddHours(-1),
            };
            _contracts = new IdentityFactory(options, 0, clock);
        }

        /// <summary>
        /// Mask <paramref name="document"/> in place and return it
        /// </summary>
        /// <exception cref="MaskingRefusedException">An element or attribute has no rule</exception>
        public XDocument Mask(XDocument document)
        {
            XElement root = document.Root ?? throw new MaskingRefusedException("#document", "", "The document has no root element.");

            // Check every rule first, so a refused document is left as it was
            Check(root, null, root.Name.LocalName);
            List<XElement> names = [];
            Walk(root, null, document, names);
            ReplaceNames(names);
            return document;
        }

        /// <summary>
        /// The label kinds whose real values are names of actors and places: replaced where kept text, such as
        /// a product's name, holds them (rule <c>names</c>)
        /// </summary>
        private static readonly string[] s_nameKinds = ["Business", "Delivery", "Destination", "Location", "Object", "SubObject", "RealEstate", "LastName", "District", "Team", "Street", "City"];

        /// <summary>
        /// Shorter names are left, so a common word is not taken for one
        /// </summary>
        private const int ShortestName = 5;

        /// <summary>
        /// In each element of rule <c>names</c>, every known name, as a whole word, replaced by its mask; done
        /// after the walk, so names later in the document count too
        /// </summary>
        private void ReplaceNames(List<XElement> elements)
        {
            if (elements.Count == 0)
            {
                return;
            }

            List<(string Real, string Mask)> names =
            [
                .. s_nameKinds
                    .Where(_map.Values.ContainsKey)
                    .SelectMany(kind => _map.Values[kind])
                    .Where(name => name.Key.Trim().Length >= ShortestName)
                    .Select(name => (name.Key.Trim(), name.Value))
                    .OrderByDescending(name => name.Item1.Length)
                    .ThenBy(name => name.Item1, StringComparer.Ordinal),
            ];

            foreach (XElement element in elements)
            {
                string text = element.Value;

                foreach ((string real, string mask) in names)
                {
                    text = ReplaceWord(text, real, mask);
                }

                if (text != element.Value)
                {
                    element.Value = text;
                }
            }
        }

        /// <summary>
        /// <paramref name="text"/> with each <paramref name="word"/> (ignoring case) that starts or ends a word
        /// replaced by <paramref name="replacement"/>: the whole word, so a genitive or compound such as
        /// <c>Names timmer</c> goes too; one inside a longer word is left
        /// </summary>
        public static string ReplaceWord(string text, string word, string replacement)
        {
            for (int at = text.IndexOf(word, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(word, at, StringComparison.OrdinalIgnoreCase))
            {
                int end = at + word.Length;
                bool starts = at == 0 || !char.IsLetterOrDigit(text[at - 1]);
                bool ends = end == text.Length || !char.IsLetterOrDigit(text[end]);

                if (starts || ends)
                {
                    while (at > 0 && char.IsLetterOrDigit(text[at - 1]))
                    {
                        at--;
                    }

                    while (end < text.Length && char.IsLetterOrDigit(text[end]))
                    {
                        end++;
                    }

                    text = string.Concat(text.AsSpan(0, at), replacement, text.AsSpan(end));
                    at += replacement.Length;
                }
                else
                {
                    at = end;
                }
            }

            return text;
        }

        /// <summary>
        /// The mask of a contract number, here a contract folder's name: the same as in its documents when the
        /// folder is named by the number
        /// </summary>
        internal string MaskContract(string real) => MaskValue("contract", "ContractNumber", real);

        private void Check(XElement element, string? parent, string path)
        {
            string name = element.Name.LocalName;
            string rule = _rules.ForElement(parent, name) ?? throw MaskingRefusedException.ForElement(name, path);

            if (rule is "remove")
            {
                return;
            }

            if (rule is "coordinates")
            {
                return;   // the container is masked whole, its attributes included
            }

            foreach (XAttribute attribute in element.Attributes().Where(attribute => !attribute.IsNamespaceDeclaration))
            {
                string attributeName = attribute.Name.LocalName;

                if (_rules.ForAttribute(name, attributeName) is null)
                {
                    throw MaskingRefusedException.ForElement($"@{attributeName}", $"{path}/@{attributeName}");
                }
            }

            foreach (XNode node in element.Nodes())
            {
                if (node is XElement child)
                {
                    Check(child, name, $"{path}/{child.Name.LocalName}");
                }
                else if (node is XComment or XProcessingInstruction)
                {
                    throw MaskingRefusedException.ForElement("#comment", path);   // its text cannot be checked
                }
            }

            if (rule is not "keep" && element.HasElements && element.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value)))
            {
                throw MaskingRefusedException.ForElement(name, path, $"The element '{name}' at '{path}' holds both text and elements; masking cannot split them.");
            }
        }

        private void Walk(XElement element, string? parent, XDocument document, List<XElement> names)
        {
            string name = element.Name.LocalName;
            string rule = _rules.ForElement(parent, name)!;

            switch (rule)
            {
                case "remove":
                    Remove(element);
                    return;

                case "coordinates":
                    MoveCoordinates(element, document);
                    return;

                case "names" when !element.HasElements:
                    names.Add(element);
                    return;
            }

            foreach (XAttribute attribute in element.Attributes().Where(attribute => !attribute.IsNamespaceDeclaration).ToList())
            {
                string attributeRule = _rules.ForAttribute(name, attribute.Name.LocalName)!;

                if (attributeRule is "remove")
                {
                    attribute.Remove();
                }
                else if (attributeRule is not "keep")
                {
                    attribute.Value = MaskValue(attributeRule, attribute.Name.LocalName, attribute.Value);
                }
            }

            // A masked element holding elements, such as an Address of Street and City, is a container: its
            // elements are masked by their own rules
            if (rule is "keep" || element.HasElements)
            {
                foreach (XElement child in element.Elements().ToList())
                {
                    Walk(child, name, document, names);
                }

                return;
            }

            if (element.Value.Length > 0)
            {
                element.Value = MaskValue(rule, name, element.Value);
            }
        }

        /// <summary>
        /// Remove an element and the whitespace before it, so no empty line is left
        /// </summary>
        private static void Remove(XElement element)
        {
            if (element.PreviousNode is XText text && string.IsNullOrWhiteSpace(text.Value))
            {
                text.Remove();
            }

            element.Remove();
        }

        private string MaskValue(string rule, string name, string real)
        {
            if (rule.StartsWith("label:", StringComparison.Ordinal))
            {
                string label = rule["label:".Length..];
                return _map.MaskOf(label, real, () => $"{label} {_map.NextLabel(label)}");
            }

            return rule switch
            {
                "contract" => _map.MaskOf(name, real, () => _contracts.NewIdentity().ToString()),
                "code" => CodeMask(name, real),
                "guid" => GuidMask(name, real),
                "email" => _map.MaskOf(name, real, () => $"person{_map.NextLabel("Email")}@example.com"),
                "phone" => _map.MaskOf(name, real, Phone),
                _ => throw new InvalidOperationException($"rules.json names an unknown rule '{rule}' for '{name}'."),
            };
        }

        /// <summary>
        /// A GUID's mask: another GUID written the same way (dashes or not, case), or, for a value that is not a
        /// GUID (real machines write 18 digits), a code of the same shape. A mapping made before shapes were kept
        /// (a GUID for a value that is none) is made again
        /// </summary>
        private string GuidMask(string name, string real)
        {
            if (!Guid.TryParse(real, out _))
            {
                if (_map.Values.TryGetValue(name, out Dictionary<string, string>? masks)
                    && masks.TryGetValue(real, out string? stored)
                    && Guid.TryParse(stored, out _))
                {
                    masks.Remove(real);
                }

                return CodeMask(name, real);
            }

            return _map.MaskOf(name, real, () =>
            {
                string guid = Guid.NewGuid().ToString(real.Contains('-') ? "D" : "N");
                return real.Any(char.IsUpper) ? guid.ToUpperInvariant() : guid;
            });
        }

        /// <summary>
        /// A code's mask, of the same shape; when 50 attempts find none free (a 1-digit id holds only 10), one
        /// more character of the same kind as the last, and so on
        /// </summary>
        private string CodeMask(string name, string real)
        {
            int attempts = 0;
            return _map.MaskOf(name, real, () =>
            {
                int longer = attempts++ / 50;
                char last = real.Length > 0 && char.IsLetterOrDigit(real[^1]) ? real[^1] : '0';
                return Code(real + new string(last, longer));
            });
        }

        /// <summary>
        /// Another value of the same shape: each digit another random digit, each letter a random letter of the
        /// same case, everything else kept
        /// </summary>
        private string Code(string real) => string.Create(real.Length, (real, _random), static (span, state) =>
        {
            for (int i = 0; i < span.Length; i++)
            {
                char c = state.real[i];
                span[i] = c switch
                {
                    >= '0' and <= '9' => (char)('0' + state._random.Next(10)),
                    >= 'A' and <= 'Z' => (char)('A' + state._random.Next(26)),
                    >= 'a' and <= 'z' => (char)('a' + state._random.Next(26)),
                    _ when char.IsLetter(c) => char.IsUpper(c) ? (char)('A' + state._random.Next(26)) : (char)('a' + state._random.Next(26)),
                    _ => c,
                };
            }
        });

        /// <summary>
        /// The next number of the range Sweden keeps for fiction, +46 70 174 06 05 to 99
        /// </summary>
        private string Phone()
        {
            int index = _map.NextPhone();

            if (index > 94)
            {
                throw new InvalidOperationException("The 95 fictional phone numbers are used up.");
            }

            return $"+46 70 174 06 {5 + index:00}";
        }

        /// <summary>
        /// Move a coordinates container (Latitude, Longitude, Altitude) with its forest object's transform
        /// (R14): North and West after the move, decimals as written
        /// </summary>
        private void MoveCoordinates(XElement coordinates, XDocument document)
        {
            XNamespace ns = coordinates.Name.Namespace;
            XElement? latitude = coordinates.Element(ns + "Latitude");
            XElement? longitude = coordinates.Element(ns + "Longitude");

            if (latitude is null || longitude is null)
            {
                throw MaskingRefusedException.ForElement(coordinates.Name.LocalName, coordinates.Name.LocalName, $"The element '{coordinates.Name.LocalName}' has no Latitude or Longitude.");
            }

            foreach (XElement child in coordinates.Elements())
            {
                if (child.Name.LocalName is not ("Latitude" or "Longitude" or "Altitude" or "CoordinateDate"))
                {
                    throw MaskingRefusedException.ForElement(child.Name.LocalName, $"{coordinates.Name.LocalName}/{child.Name.LocalName}");
                }
            }

            double realLatitude = Signed(latitude, "latitudeCategory", "South");
            double realLongitude = Signed(longitude, "longitudeCategory", "West");

            string key = ObjectOf(coordinates, document);

            if (!_map.Objects.TryGetValue(key, out ObjectTransform? transform))
            {
                _map.Objects[key] = transform = Geography.NewTransform(realLatitude, realLongitude, _random);
            }

            (double movedLatitude, double movedLongitude) = Geography.Move(transform, realLatitude, realLongitude);
            latitude.Value = Format(Math.Abs(movedLatitude), latitude.Value);
            latitude.SetAttributeValue("latitudeCategory", movedLatitude < 0 ? "South" : "North");
            longitude.Value = Format(Math.Abs(movedLongitude), longitude.Value);
            longitude.SetAttributeValue("longitudeCategory", movedLongitude < 0 ? "West" : "East");

            if (coordinates.Element(ns + "Altitude") is XElement altitude)
            {
                double value = double.Parse(altitude.Value, CultureInfo.InvariantCulture);
                altitude.Value = Format(value + transform.AltitudeOffset, altitude.Value);
            }
        }

        /// <summary>
        /// Which forest object a coordinate belongs to: a stem's by its ObjectKey, otherwise the document's
        /// first object, otherwise its contract; the key is the real ObjectUserID (or contract), kept only in
        /// the mapping
        /// </summary>
        private string ObjectOf(XElement coordinates, XDocument document)
        {
            XNamespace ns = coordinates.Name.Namespace;

            // Looked up once per document: a Harvesting document holds thousands of stems
            if (!ReferenceEquals(_objectsOf, document))
            {
                _objectsOf = document;
                _objects.Clear();
                string? contract = document.Descendants(ns + "ContractNumber").FirstOrDefault()?.Value;
                _firstObject = contract is not null ? $"ContractNumber:{contract}" : "Document";
                bool first = true;

                foreach (XElement definition in document.Descendants(ns + "ObjectDefinition"))
                {
                    if (definition.Element(ns + "ObjectUserID")?.Value is not string userId)
                    {
                        continue;
                    }

                    if (first)
                    {
                        _firstObject = $"ObjectUserID:{userId}";
                        first = false;
                    }

                    if (definition.Element(ns + "ObjectKey")?.Value is string objectKey)
                    {
                        _objects.TryAdd(objectKey, $"ObjectUserID:{userId}");
                    }
                }
            }

            string? stemObject = coordinates.Ancestors(ns + "Stem").FirstOrDefault()?.Element(ns + "ObjectKey")?.Value;
            return stemObject is not null && _objects.TryGetValue(stemObject, out string? key) ? key : _firstObject;
        }

        private XDocument? _objectsOf;

        private readonly Dictionary<string, string> _objects = new(StringComparer.Ordinal);

        private string _firstObject = "Document";

        private static double Signed(XElement element, string category, string negative)
        {
            double value = double.Parse(element.Value, CultureInfo.InvariantCulture);
            return element.Attribute(category)?.Value == negative ? -value : value;
        }

        /// <summary>
        /// <paramref name="value"/> with as many decimals as <paramref name="written"/>
        /// </summary>
        private static string Format(double value, string written)
        {
            int point = written.IndexOf('.');
            int decimals = point < 0 ? 0 : written.Length - point - 1;
            return value.ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }
    }
}
