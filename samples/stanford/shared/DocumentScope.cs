using System.Buffers;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using Forestry.Xml;
using Forestry.Xml.Reading;

namespace Forestry.Samples.StanForD
{
    /// <summary>
    /// A StanForD document's scope, as the upload client's (its contract and machine), and when it was created, read
    /// from the start of the document (ADX spec 004, research R6, R7). Shared by the samples that measure or order
    /// documents before uploading them; the client works out the scope itself while uploading
    /// </summary>
    /// <param name="Contract">The first <c>ContractNumber</c>, or null when there is none</param>
    /// <param name="Machine">The <c>MachineUserID</c>, else the <c>MachineKey</c>, or null when there is neither</param>
    /// <param name="Created">The <c>CreationDate</c> with its offset, or null when there is none</param>
    public sealed record DocumentScope(string? Contract, string? Machine, DateTimeOffset? Created)
    {
        private const int ChunkSize = 16 * 1024;

        /// <summary>
        /// Reads a document's scope and creation time, decompressing a <c>.gz</c> document. Reading stops once the
        /// creation date, the first contract number and the machine user id are found; without a machine user id the
        /// whole document is read, for its machine key
        /// </summary>
        /// <param name="path">The document, gzipped or not</param>
        /// <exception cref="XmlException">The document is not well-formed before what is looked for is found</exception>
        public static DocumentScope Read(string path)
        {
            using Stream file = File.OpenRead(path);
            using Stream document = path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)
                ? new GZipStream(file, CompressionMode.Decompress)
                : file;

            return Read(document);
        }

        /// <inheritdoc cref="Read(string)"/>
        /// <param name="document">The document's bytes, read as far as needed</param>
        public static DocumentScope Read(Stream document)
        {
            Scan scan = new();
            byte[] buffer = ArrayPool<byte>.Shared.Rent(ChunkSize * 2);
            int length = 0;
            ReaderState state = new();

            try
            {
                bool completed = false;

                while (!completed && !scan.IsDone)
                {
                    if (buffer.Length - length < ChunkSize)
                    {
                        byte[] larger = ArrayPool<byte>.Shared.Rent(buffer.Length * 2);
                        buffer.AsSpan(0, length).CopyTo(larger);
                        ArrayPool<byte>.Shared.Return(buffer);
                        buffer = larger;
                    }

                    int read = document.ReadAtLeast(buffer.AsSpan(length, ChunkSize), ChunkSize, throwOnEndOfStream: false);
                    length += read;
                    completed = read < ChunkSize;

                    int consumed = scan.Read(buffer.AsSpan(0, length), completed, ref state);

                    // keep the bytes of a token cut by the chunk's end for the next reader
                    buffer.AsSpan(consumed, length - consumed).CopyTo(buffer);
                    length -= consumed;
                }

                return new DocumentScope(scan.Contract, scan.MachineUserId ?? scan.MachineKey, scan.Created);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        /// <summary>
        /// What has been found so far, carried from one chunk's reader to the next
        /// </summary>
        private sealed class Scan
        {
            private string? _element;
            private bool _inAttribute;

            public string? Contract { get; private set; }

            public string? MachineUserId { get; private set; }

            public string? MachineKey { get; private set; }

            public DateTimeOffset? Created { get; private set; }

            public bool IsDone => Created is not null && Contract is not null && MachineUserId is not null;

            /// <summary>
            /// Reads the tokens complete in <paramref name="bytes"/>, returning how many bytes the reader committed
            /// </summary>
            public int Read(ReadOnlySpan<byte> bytes, bool completed, ref ReaderState state)
            {
                Utf8XmlReader reader = new(bytes, completed, state);

                while (!IsDone && reader.Read())
                {
                    switch (reader.TokenType)
                    {
                        case TokenType.Element:
                            _element = Encoding.UTF8.GetString(reader.Value);
                            _inAttribute = false;
                            break;
                        case TokenType.ElementEnd:
                            _element = null;
                            _inAttribute = false;
                            break;
                        case TokenType.Attribute:
                            _inAttribute = true;
                            break;
                        case TokenType.Value when _inAttribute:
                            // an attribute's value, e.g. MachineUserID's agency
                            _inAttribute = false;
                            break;
                        case TokenType.Value:
                            Found(_element, reader.GetString().Trim());
                            break;
                    }
                }

                state = reader.ReaderState;
                return (int)reader.Position;
            }

            private void Found(string? element, string value)
            {
                if (value.Length == 0)
                {
                    return;
                }

                switch (element)
                {
                    case "CreationDate" when Created is null:
                        Created = DateTimeOffset.Parse(value, CultureInfo.InvariantCulture);
                        break;
                    case "ContractNumber" when Contract is null:
                        Contract = value;
                        break;
                    case "MachineUserID" when MachineUserId is null:
                        MachineUserId = value;
                        break;
                    case "MachineKey" when MachineKey is null:
                        MachineKey = value;
                        break;
                }
            }
        }
    }
}
