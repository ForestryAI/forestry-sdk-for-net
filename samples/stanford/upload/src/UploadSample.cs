using System.ClientModel;
using System.ClientModel.Primitives;
using System.Globalization;
using Azure.Identity;
using Forestry.ADX;
using Forestry.ADX.StanForD;

namespace Forestry.Samples.StanForD.Upload
{
    /// <summary>
    /// Uploads masked Harvesting documents, oldest first, to a container ADX reads as external tables, and prints Blob
    /// Storage's response for each blob
    /// </summary>
    public static class UploadSample
    {
        /// <summary>
        /// The most documents uploaded by default
        /// </summary>
        public const int DefaultCount = 5;

        /// <summary>
        /// Runs the sample with command-line <paramref name="args"/>, printing to <paramref name="output"/>
        /// </summary>
        /// <returns>0; 1 when there is no document or an upload failed; 2 for a wrong option</returns>
        public static async Task<int> RunAsync(
            string[] args, TextWriter output, AuthenticationTokenProvider credential, AzureDataExplorerClientOptions? options = null)
        {
            Uri? container = null;
            int count = DefaultCount;
            string? contract = null;
            string documents = HarvestingDocuments.DefaultFolder;

            for (int i = 0; i < args.Length; i += 2)
            {
                string? value = i + 1 < args.Length ? args[i + 1] : null;
                bool valid = value is not null;

                switch (args[i])
                {
                    case "--container":
                        valid = IsContainer(value, out container);
                        break;

                    case "--count":
                        valid = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out count) && count > 0;
                        break;

                    case "--contract":
                        contract = value;
                        break;

                    case "--documents":
                        documents = value ?? documents;
                        break;

                    default:
                        valid = false;
                        break;
                }

                if (!valid)
                {
                    return Usage(output, $"Unknown, incomplete or wrong option '{args[i]}'.");
                }
            }

            if (container is null)
            {
                return Usage(output, "The container is missing.");
            }

            List<(string Name, string Path)> files = [.. HarvestingDocuments.Find(documents, contract).Take(count)];

            if (files.Count == 0)
            {
                output.WriteLine($"No masked Harvesting documents{(contract is null ? "" : $" for contract {contract}")} in {Path.GetFullPath(documents)}.");
                return 1;
            }

            AzureDataExplorerClient client = new(container, credential, options);
            List<UploadedBlob> blobs = [];

            foreach ((string name, string path) in files)
            {
                output.WriteLine(name);

                try
                {
                    await using Stream document = HarvestingDocuments.Open(path);
                    ClientResult<UploadResult> result = await client.UploadHarvestingAsync(document);

                    foreach (UploadedBlob blob in result.Value.Blobs)
                    {
                        string refusal = blob.ResponseType == UploadResponseType.NotCommitted ? $" [{blob.Status} {blob.ErrorCode}]" : "";
                        output.WriteLine($"  {blob.ResponseType} {blob.Name} ({blob.Count}){refusal}");
                        blobs.Add(blob);
                    }

                    // ADX spec 003: stems stored before are left out; the manifest records what this upload stored
                    PrintCounts(output, "Copies", result.Value.Copies);
                    PrintCounts(output, "Ignored", result.Value.Ignored);

                    foreach (UploadedManifest manifest in result.Value.Manifests)
                    {
                        output.WriteLine($"  Manifest {manifest.Name}: {manifest.Added} added, {(manifest.Saved ? "saved" : "not saved")}");
                    }
                }
                catch (Exception exception) when (exception is ClientResultException or AuthenticationFailedException or AggregateException or InvalidDataException or TimeoutException)
                {
                    // Stops here: what refused this document, e.g. a missing role, would refuse the next ones too
                    output.WriteLine($"  Nothing committed: {exception.Message}");
                    PrintTotals(output, blobs);
                    return 1;
                }
            }

            PrintTotals(output, blobs);
            return blobs.Exists(blob => blob.ResponseType == UploadResponseType.NotCommitted) ? 1 : 0;
        }

        /// <summary>
        /// How many telemetries of each type were committed by this run: what each external table's count grows by
        /// </summary>
        private static void PrintTotals(TextWriter output, List<UploadedBlob> blobs)
        {
            foreach (IGrouping<string, UploadedBlob> type in blobs.GroupBy(blob => blob.TelemetryType.Name))
            {
                output.WriteLine($"{type.Key}: {type.Where(blob => blob.ResponseType == UploadResponseType.Committed).Sum(blob => blob.Count)} committed");
            }
        }

        /// <summary>
        /// Counts by type on one line, e.g. <c>Copies: Stem 12, Log 30</c>; nothing when there are none
        /// </summary>
        private static void PrintCounts(TextWriter output, string label, IReadOnlyDictionary<Type, long> counts)
        {
            if (counts.Count > 0)
            {
                output.WriteLine($"  {label}: {string.Join(", ", counts.Select(count => $"{count.Key.Name} {count.Value}"))}");
            }
        }

        /// <summary>
        /// Only <c>https://account.blob.core.windows.net/container</c>: no SAS, which would be a secret on the command line
        /// </summary>
        private static bool IsContainer(string? value, out Uri? container) =>
            Uri.TryCreate(value, UriKind.Absolute, out container)
            && container.Scheme == Uri.UriSchemeHttps
            && container.Query.Length == 0
            && container.AbsolutePath.Length > 1;

        private static int Usage(TextWriter output, string problem)
        {
            output.WriteLine(problem);
            output.WriteLine("Usage: --container https://<account>.blob.core.windows.net/<container> [--count <n>] [--contract <masked number>] [--documents <folder>]");
            return 2;
        }
    }
}
