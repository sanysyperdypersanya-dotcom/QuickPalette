namespace QuickPalette.Core.Usage;

public sealed class UsageEntry
{
    public int Count { get; set; }

    public DateTimeOffset LastUsedUtc { get; set; }
}

public sealed class UsageData
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    public Dictionary<string, UsageEntry> Items { get; set; } = new(StringComparer.Ordinal);

    public UsageEntry? Get(string id) =>
        Items.TryGetValue(id, out var entry) ? entry : null;

    public void RecordLaunch(string id, DateTimeOffset when)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);

        if (Items.TryGetValue(id, out var entry))
        {
            entry.Count++;
            entry.LastUsedUtc = when;
        }
        else
        {
            Items[id] = new UsageEntry { Count = 1, LastUsedUtc = when };
        }
    }
}

public sealed record UsageLoadResult(UsageData Usage, string? Warning);
