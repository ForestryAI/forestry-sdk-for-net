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
        public TimeSpan ManifestWait { get; init; }
        public TimeSpan ManifestRead { get; init; }
        public TimeSpan BlockUploads { get; init; }
        public TimeSpan Reading { get; init; }
        public TimeSpan Commit { get; init; }
        public TimeSpan ManifestSave { get; init; }
        public TimeSpan Release { get; init; }
        public TimeSpan Total { get; }
    }
}
```

Behaviour changes without API changes: uploads of one client wait for a manifest in order (R1); `MaxManifestWait`
counts the line and the lease (R2); retries are spread at random (R3).

The upload sample gains `--parallel <n>`; a new sample, `samples/stanford/transfers`, takes `--documents <folder>` and
`--update`.
