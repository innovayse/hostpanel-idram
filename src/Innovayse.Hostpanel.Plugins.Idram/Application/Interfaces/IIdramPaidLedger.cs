using Innovayse.Hostpanel.Plugins.Idram.Domain;

namespace Innovayse.Hostpanel.Plugins.Idram.Application.Interfaces;

/// <summary>
/// The durable record of the payments Idram confirmed, kept in the host's data store so a restart forgets nothing and
/// every instance of the host sees the same confirmations. Bound to one callback call, because the SDK hands a plugin
/// its store only on a call.
/// </summary>
internal interface IIdramPaidLedger
{
    /// <summary>Looks up the confirmation recorded for an order.</summary>
    /// <param name="billNo">The order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record, or <see langword="null"/> when no confirmation was recorded.</returns>
    Task<IdramPaidRecord?> FindAsync(string billNo, CancellationToken ct);

    /// <summary>
    /// Records a confirmation. Idempotent for the same transaction and amount, because Idram retries a confirmation it
    /// did not see acknowledged.
    /// </summary>
    /// <param name="billNo">The order number.</param>
    /// <param name="amountMinor">The amount Idram reports, in minor units.</param>
    /// <param name="transactionId">Idram's transaction id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see langword="true"/> when the order is now recorded as paid by exactly this transaction and amount;
    /// <see langword="false"/> when it was already recorded with another transaction or amount.
    /// </returns>
    Task<bool> TryRecordPaidAsync(string billNo, long amountMinor, string transactionId, CancellationToken ct);
}
