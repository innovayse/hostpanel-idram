using Hostpanel.Sdk.Plugins.Store;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Support;

/// <summary>
/// The host's plugin data store with the optional conditional write and expiry, as a test double. It counts the
/// conditional writes and records the time to live of each expiring write, so a test can prove the ledger used the
/// conditional write and the order book let its records expire.
/// </summary>
internal sealed class FakeAdvancedPluginStore : FakePluginStore, IPluginStoreAdvanced
{
    /// <summary>Gets the time to live of every value written with one, by key, so a test can prove the value expires.</summary>
    public Dictionary<string, TimeSpan> TimesToLive { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets how many times a conditional write was attempted.</summary>
    public int ConditionalWrites { get; private set; }

    /// <inheritdoc/>
    public Task SetAsync(string key, string value, TimeSpan timeToLive, CancellationToken ct)
    {
        TimesToLive[key] = timeToLive;
        return SetAsync(key, value, ct);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> ListKeysAsync(string prefix, int limit, CancellationToken ct)
    {
        IReadOnlyList<string> keys = _values.Keys
            .Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
            .Take(limit)
            .ToList();
        return Task.FromResult(keys);
    }

    /// <inheritdoc/>
    public Task<bool> SetIfAbsentAsync(string key, string value, TimeSpan? timeToLive, CancellationToken ct)
    {
        Validate(key);
        ConditionalWrites++;
        return Task.FromResult(_values.TryAdd(key, value));
    }
}
