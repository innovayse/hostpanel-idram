using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Idram.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Idram.Domain;

namespace Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Storage;

/// <summary>
/// The record of started payments over the host's plugin data store (<see cref="IPluginStore"/>). One key per order, so
/// two instances of the host and a restart all see the amount that was asked.
/// </summary>
/// <remarks>
/// A host whose store is an <see cref="IPluginStoreAdvanced"/> removes a record after <see cref="Retention"/>, so
/// payments the payer abandoned do not fill the store's key quota. A host without that capability keeps an abandoned
/// record until the order is started again or confirmed; the store has no listing to clean it from.
/// </remarks>
internal sealed class IdramOrderBook : IIdramOrderBook
{
    /// <summary>
    /// How long a record is kept when the store can expire values: the store's longest time to live, 30 days, the same as
    /// the Telcell plugin keeps its records. Idram documents no validity of its own that would call for less, and a record
    /// that outlives any realistic payment session means a late confirmation is still checked against the amount that was
    /// asked for.
    /// </summary>
    public static readonly TimeSpan Retention = PluginStoreLimits.MaxTimeToLive;

    /// <summary>The host's plugin data store.</summary>
    private readonly IPluginStore _store;

    /// <summary>Initializes the book.</summary>
    /// <param name="store">The plugin's data store.</param>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is <see langword="null"/>.</exception>
    public IdramOrderBook(IPluginStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// <inheritdoc/>
    public async Task RegisterAsync(string billNo, long amountMinor, CancellationToken ct)
    {
        var key = IdramStoreKeys.Order(billNo);
        var value = IdramStoreCodec.Write(new IdramOrderRecord(billNo, amountMinor));
        if (_store is IPluginStoreAdvanced advanced)
        {
            await advanced.SetAsync(key, value, Retention, ct);
            return;
        }

        await _store.SetAsync(key, value, ct);
    }

    /// <inheritdoc/>
    public async Task<IdramOrderRecord?> FindAsync(string billNo, CancellationToken ct)
    {
        var stored = await _store.GetAsync(IdramStoreKeys.Order(billNo), ct);
        return stored is null ? null : IdramStoreCodec.Read<IdramOrderRecord>(stored);
    }

    /// <inheritdoc/>
    public async Task ForgetAsync(string billNo, CancellationToken ct)
    {
        await _store.RemoveAsync(IdramStoreKeys.Order(billNo), ct);
    }
}
