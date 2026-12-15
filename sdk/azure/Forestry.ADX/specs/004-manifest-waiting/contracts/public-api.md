# Public API: ADX spec 004

Forestry.ADX gains, and nothing else changes publicly:

```csharp
namespace Forestry.ADX
{
    public sealed class UploadResult
    {
        /// <summary>The time the upload spent per phase (ADX spec 004, R5)</summary>
        public UploadTimings Timings { get; }
    }

    /// <summary>The time an upload spent per phase; the phases add up to <see cref="Total"/></summary>
    public sealed class UploadTimings
    {
        /// <summary>Waiting for this document's turn behind other uploads of this client</summary>
        public TimeSpan DocumentWait { get; init; }
        /// <summary>Waiting while another process holds the identification</summary>
        public TimeSpan IdentificationContention { get; init; }
        /// <summary>Loading the identification</summary>
        public TimeSpan IdentificationLoad { get; init; }
        /// <summary>Reading the document and serializing its metrics</summary>
        public TimeSpan MetricSerialization { get; init; }
        /// <summary>Uploading metrics</summary>
        public TimeSpan MetricUploads { get; init; }
        /// <summary>Committing metrics</summary>
        public TimeSpan MetricCommit { get; init; }
        /// <summary>Saving the identification</summary>
        public TimeSpan IdentificationSave { get; init; }
        /// <summary>Releasing the identification</summary>
        public TimeSpan IdentificationRelease { get; init; }
        public TimeSpan Total { get; }
    }
}
```

Behaviour changes without API changes: uploads of one client wait for a manifest in order (R1); `MaxManifestWait`
counts only the wait for another process's lease, the line has no deadline (R2); retries are spread at random (R3).

The upload sample gains `--parallel <n>`; a new sample, `samples/stanford/transfers`, takes `--documents <folder>` and
`--update`.
