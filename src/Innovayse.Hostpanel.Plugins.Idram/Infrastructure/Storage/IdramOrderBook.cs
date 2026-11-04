using Innovayse.Hostpanel.Plugins.Idram.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Idram.Domain;
using Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Storage;

/// <summary>
/// The in-process memory of payments the plugin started, so the callbacks Idram sends later can be checked
/// against what was asked and the host's status poll can be answered.
/// </summary>
/// <remarks>
/// Memory only: a host restart forgets what it holds, and a second host instance does not see the first one's. It is
/// not the record of what was paid: that is the ledger in the host's data store (<see cref="IdramPaidLedger"/>), which
/// the callbacks write. This book is only the start-time expectation (the amount asked for) and the cache the status
/// poll reads, because the SDK hands a plugin its store only on a routed call (<c>PluginCall.Store</c>), not in
/// <c>CreatePaymentAsync</c> or <c>GetStatusAsync</c>. See the readme.
/// </remarks>
internal sealed class IdramOrderBook : IIdramOrderBook
{
    /// <summary>How long a record is kept; far longer than Idram's own payment session.</summary>
    private static readonly TimeSpan Retention = TimeSpan.FromDays(14);

    /// <summary>Guards <see cref="_orders"/>: every change is a read, a decision and a write.</summary>
    private readonly object _gate = new();

    /// <summary>The records by order number.</summary>
    private readonly Dictionary<string, IdramOrderRecord> _orders = new(StringComparer.Ordinal);

    /// <summary>The clock; replaceable so tests control time.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes an empty book.</summary>
    /// <param name="time">The clock used to stamp and expire records.</param>
    /// <exception cref="ArgumentNullException"><paramref name="time"/> is <see langword="null"/>.</exception>
    public IdramOrderBook(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
    }

    /// <inheritdoc/>
    public void Register(string billNo, long amountMinor)
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            Purge(now);
            if (_orders.TryGetValue(billNo, out var existing) && existing.State == IdramOrderState.Paid)
            {
                throw new InvalidOperationException($"Idram order '{billNo}' is already paid.");
            }

            _orders[billNo] = new IdramOrderRecord(billNo, amountMinor, IdramOrderState.Registered, now);
        }
    }

    /// <inheritdoc/>
    public IdramOrderRecord? Find(string billNo)
    {
        lock (_gate)
        {
            return _orders.GetValueOrDefault(billNo);
        }
    }

    /// <inheritdoc/>
    public bool TryConfirm(string billNo, long amountMinor, string payerAccount, string transactionId)
    {
        lock (_gate)
        {
            if (!_orders.TryGetValue(billNo, out var order) || order.AmountMinor != amountMinor)
            {
                return false;
            }

            if (order.State == IdramOrderState.Paid)
            {
                return string.Equals(order.TransactionId, transactionId, StringComparison.Ordinal);
            }

            _orders[billNo] = order with
            {
                State = IdramOrderState.Paid,
                TransactionId = transactionId,
                PayerAccount = payerAccount,
            };
            return true;
        }
    }

    /// <inheritdoc/>
    public void MarkPaid(string billNo, long amountMinor, string payerAccount, string transactionId)
    {
        lock (_gate)
        {
            var startedAt = _orders.TryGetValue(billNo, out var existing) ? existing.CreatedAt : _time.GetUtcNow();
            _orders[billNo] = new IdramOrderRecord(
                billNo, amountMinor, IdramOrderState.Paid, startedAt, transactionId, payerAccount);
        }
    }

    /// <summary>Drops records older than <see cref="Retention"/>; called with the gate held.</summary>
    /// <param name="now">The current time.</param>
    private void Purge(DateTimeOffset now)
    {
        var expired = _orders.Where(pair => now - pair.Value.CreatedAt > Retention).Select(pair => pair.Key).ToList();
        foreach (var key in expired)
        {
            _orders.Remove(key);
        }
    }
}
