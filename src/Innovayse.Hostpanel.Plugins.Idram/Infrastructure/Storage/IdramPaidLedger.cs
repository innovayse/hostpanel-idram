using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Idram.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Idram.Domain;
using Hostpanel.Sdk.Plugins.Store;

namespace Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Storage;

/// <summary>
/// The paid-order ledger over the host's plugin data store (<see cref="IPluginStore"/>). One key per order, so two
/// instances of the host and a restart all read the same confirmations.
/// </summary>
/// <remarks>
/// A host whose store is an <see cref="IPluginStoreAdvanced"/> records an order with one conditional write, so two
/// callbacks for one order at the same instant cannot both record it: exactly one gets the write. A host without that
/// capability gets a read and then a write, which two simultaneous callbacks could both pass; Idram sends one
/// confirmation per payment and retries the same transaction, and the host rejects a second payment for a paid invoice.
/// Entries are never removed, because the plugin cannot tell which orders are old.
/// </remarks>
internal sealed class IdramPaidLedger : IIdramPaidLedger
{
    /// <summary>The prefix of every key the ledger writes; the rest is a digest of the order number.</summary>
    private const string KeyPrefix = "idram:paid:";

    /// <summary>The host's store for the call the ledger is bound to.</summary>
    private readonly IPluginStore _store;

    /// <summary>Initializes the ledger.</summary>
    /// <param name="store">The call's data store.</param>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is <see langword="null"/>.</exception>
    public IdramPaidLedger(IPluginStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// <inheritdoc/>
    public async Task<IdramPaidRecord?> FindAsync(string billNo, CancellationToken ct)
    {
        var stored = await _store.GetAsync(KeyFor(billNo), ct);
        return stored is null ? null : Read(stored);
    }

    /// <inheritdoc/>
    public async Task<bool> TryRecordPaidAsync(string billNo, long amountMinor, string transactionId, CancellationToken ct)
    {
        var key = KeyFor(billNo);
        var record = new IdramPaidRecord(billNo, amountMinor, transactionId);
        if (await TryClaimAsync(key, JsonSerializer.Serialize(record), ct))
        {
            return true;
        }

        var stored = await _store.GetAsync(key, ct);
        var existing = stored is null ? null : Read(stored);
        return existing is not null
            && existing.AmountMinor == amountMinor
            && string.Equals(existing.TransactionId, transactionId, StringComparison.Ordinal);
    }

    /// <summary>
    /// Writes a value only when the key is absent: one atomic conditional write when the store supports it, and a read
    /// followed by a write when it does not.
    /// </summary>
    /// <param name="key">The store key.</param>
    /// <param name="value">The serialized record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see langword="true"/> when this call wrote the value; <see langword="false"/> when the key existed.
    /// </returns>
    private async Task<bool> TryClaimAsync(string key, string value, CancellationToken ct)
    {
        if (_store is IPluginStoreAdvanced advanced)
        {
            return await advanced.SetIfAbsentAsync(key, value, null, ct);
        }

        if (await _store.GetAsync(key, ct) is not null)
        {
            return false;
        }

        await _store.SetAsync(key, value, ct);
        return true;
    }

    /// <summary>
    /// Builds the store key of an order. The order number is arbitrary text up to 64 characters and a key allows only
    /// letters, digits and a few marks, so the key carries a digest of it instead of the number itself.
    /// </summary>
    /// <param name="billNo">The order number.</param>
    /// <returns>The key, always within the store's 200 character limit.</returns>
    private static string KeyFor(string billNo)
    {
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(billNo));
        return KeyPrefix + Convert.ToHexString(digest);
    }

    /// <summary>Reads a stored record.</summary>
    /// <param name="stored">The stored text.</param>
    /// <returns>The record, or <see langword="null"/> when the text is not a record this plugin wrote.</returns>
    private static IdramPaidRecord? Read(string stored)
    {
        try
        {
            return JsonSerializer.Deserialize<IdramPaidRecord>(stored);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
