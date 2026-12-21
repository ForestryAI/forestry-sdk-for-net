using System.ClientModel;
using System.ClientModel.Primitives;
using System.Globalization;
using Azure.Identity;
using Forestry.ADX;
using Forestry.ADX.StanForD;

namespace Forestry.Samples.StanForD.Upload
{
    /// <summary>
    /// Uploads masked Harvesting documents, or Forwarding ones with <c>--message forwarding</c>, oldest first and up to <c>--parallel</c> at a time, to a container ADX reads
    /// as external tables, and prints Blob Storage's response for each blob
    /// </summary>
    public static class UploadSample
    {
        /// <summary>
        /// The most documents uploaded by default
        /// </summary>
        public const int DefaultCount = 5;

        /// <summary>
        /// How many documents are uploaded at a time by default: one, in creation-time order (ADX spec 004, R7)
        /// </summary>
        public const int DefaultParallel = 1;

        /// <summary>
        /// Runs the sample with command-line <paramref name="args"/>, printing to <paramref name="output"/>
        /// </summary>
        /// <returns>0; 1 when there is no document or an upload failed; 2 for a wrong option</returns>
        public static async Task<int> RunAsync(
            string[] args, TextWriter output, AuthenticationTokenProvider credential, AzureDataExplorerClientOptions? options = null)
        {
            Uri? container = null;
            int count = DefaultCount;
            int parallel = DefaultParallel;
            string? contract = null;
            bool forwarding = false;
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

                    case "--parallel":
                        valid = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out parallel) && parallel > 0;
                        break;

                    case "--contract":
                        contract = value;
                        break;

                    case "--message":
                        forwarding = value is "forwarding";
                        valid = value is "harvesting" or "forwarding";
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

            List<(string Name, string Path)> files = [.. (forwarding ? HarvestingDocuments.FindForwarding(documents, contract) : HarvestingDocuments.Find(documents, contract)).Take(count)];

            if (files.Count == 0)
            {
                output.WriteLine($"No masked {(forwarding ? "Forwarding" : "Harvesting")} documents{(contract is null ? "" : $" for contract {contract}")} in {Path.GetFullPath(documents)}.");
                return 1;
            }

            AzureDataExplorerClient client = new(container, credential, options);
            List<UploadedBlob> blobs = [];
            Lock printing = new();
            using CancellationTokenSource stop = new();
            bool failed = false;

            // ADX spec 004 (R4, R7): oldest first, up to --parallel at a time in one client; the client lines up the
            // documents of one scope (contract and machine), so only documents of different scopes go side by side.
            // Each document's lines are gathered and printed together when it ends
            try
            {
                await Parallel.ForEachAsync(files, new ParallelOptions { MaxDegreeOfParallelism = parallel, CancellationToken = stop.Token },
                    async (file, cancellationToken) =>
                    {
                        using StringWriter lines = new();
                        List<UploadedBlob> uploaded = [];
                        bool succeeded = await UploadAsync(client, forwarding, file, lines, uploaded, cancellationToken);

                        lock (printing)
                        {
                            output.Write(lines.ToString());
                            blobs.AddRange(uploaded);
                        }

                        if (!succeeded)
                        {
                            // Stops here: what refused this document, e.g. a missing role, would refuse the next ones too
                            failed = true;
                            await stop.CancelAsync();
                        }
                    });
            }
            catch (OperationCanceledException) when (failed)
            {
                // the documents not started are left out; those under way were cancelled
            }

            PrintTotals(output, blobs);
            return failed || blobs.Exists(blob => blob.ResponseType == UploadResponseType.NotCommitted) ? 1 : 0;
        }

        /// <summary>
        /// Uploads one document, writing its name and what Blob Storage answered to <paramref name="output"/>
        /// </summary>
        /// <returns>False when nothing was committed because the upload failed</returns>
        private static async Task<bool> UploadAsync(
            AzureDataExplorerClient client, bool forwarding, (string Name, string Path) file, TextWriter output, List<UploadedBlob> blobs, CancellationToken cancellationToken)
        {
            output.WriteLine(file.Name);

            try
            {
                await using Stream document = HarvestingDocuments.Open(file.Path);
                ClientResult<UploadResult> result = forwarding
                    ? await client.UploadForwardingAsync(document, cancellationToken: cancellationToken)
                    : await client.UploadHarvestingAsync(document, cancellationToken: cancellationToken);

                foreach (UploadedBlob blob in result.Value.Blobs)
                {
                    string refusal = blob.ResponseType == UploadResponseType.NotCommitted ? $" [{blob.Status} {blob.ErrorCode}]" : "";
                    output.WriteLine($"  {blob.ResponseType} {blob.Name} ({blob.Count}){refusal}");
                    blobs.Add(blob);
                }

                // ADX spec 003: what was stored before is left out; the manifest records what this upload stored
                PrintCounts(output, "Copies", result.Value.Copies);
                PrintCounts(output, "Ignored", result.Value.Ignored);

                foreach (UploadedManifest manifest in result.Value.Manifests)
                {
                    output.WriteLine($"  Manifest {manifest.Name}: {manifest.Added} added, {(manifest.Saved ? "saved" : "not saved")}");
                }

                PrintTimings(output, result.Value.Timings);
                return true;
            }
            catch (Exception exception) when (exception is ClientResultException or AuthenticationFailedException or AggregateException or InvalidDataException or TimeoutException)
            {
                output.WriteLine($"  Nothing committed: {exception.Message}");
                return false;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                output.WriteLine("  Nothing committed: stopped after another document failed.");
                return true;
            }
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
        /// Where the upload's time went, in milliseconds (ADX spec 004, R5): the total, then each phase
        /// </summary>
        private static void PrintTimings(TextWriter output, UploadTimings timings)
        {
            static string Ms(TimeSpan time) => ((long)time.TotalMilliseconds).ToString(CultureInfo.InvariantCulture);

            output.WriteLine(
                $"  Timings: {Ms(timings.Total)} ms in all; document wait {Ms(timings.DocumentWait)}, "
                + $"identification contention {Ms(timings.IdentificationContention)}, identification load {Ms(timings.IdentificationLoad)}, "
                + $"metric serialization {Ms(timings.MetricSerialization)}, metric uploads {Ms(timings.MetricUploads)}, "
                + $"metric commit {Ms(timings.MetricCommit)}, identification save {Ms(timings.IdentificationSave)}, "
                + $"identification release {Ms(timings.IdentificationRelease)}");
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
            output.WriteLine("Usage: --container https://<account>.blob.core.windows.net/<container> [--message harvesting|forwarding] [--count <n>] [--parallel <n>] [--contract <masked number>] [--documents <folder>]");
            return 2;
        }
    }
}
