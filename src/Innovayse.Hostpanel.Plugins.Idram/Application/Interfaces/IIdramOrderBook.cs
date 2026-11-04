using Innovayse.Hostpanel.Plugins.Idram.Domain;

namespace Innovayse.Hostpanel.Plugins.Idram.Application.Interfaces;

/// <summary>
/// The memory of payments the plugin started, so the callbacks Idram sends later can be checked against what was asked
/// and the host's status poll can be answered. Idram has no status query, so this is the only record of a payment.
/// </summary>
internal interface IIdramOrderBook
{
    /// <summary>Records a payment that is about to be handed to Idram. Starting the same unpaid order again replaces it.</summary>
    /// <param name="billNo">The order number sent as <c>EDP_BILL_NO</c>.</param>
    /// <param name="amountMinor">The amount asked for, in minor units.</param>
    /// <exception cref="InvalidOperationException">The order is already paid.</exception>
    void Register(string billNo, long amountMinor);

    /// <summary>Looks an order up.</summary>
    /// <param name="billNo">The order number.</param>
    /// <returns>The record, or <see langword="null"/> when the plugin never started it or has forgotten it.</returns>
    IdramOrderRecord? Find(string billNo);

    /// <summary>
    /// Marks an order paid. Idempotent for the same transaction id, because Idram retries a confirmation it did
    /// not see acknowledged.
    /// </summary>
    /// <param name="billNo">The order number.</param>
    /// <param name="amountMinor">The amount Idram reports; must equal the amount asked for.</param>
    /// <param name="payerAccount">The payer's Idram account.</param>
    /// <param name="transactionId">Idram's transaction id.</param>
    /// <returns>
    /// <see langword="true"/> when the order is now paid by exactly this transaction; <see langword="false"/> when
    /// the order is unknown, the amount differs or it was already paid by a different transaction.
    /// </returns>
    bool TryConfirm(string billNo, long amountMinor, string payerAccount, string transactionId);

    /// <summary>
    /// Records that an order is paid, whether or not this instance started it. Called after the durable ledger accepted
    /// the confirmation, so the status poll answered by this instance sees it without a store (the SDK gives a status
    /// call none). An existing record keeps its start time.
    /// </summary>
    /// <param name="billNo">The order number.</param>
    /// <param name="amountMinor">The amount Idram confirmed, in minor units.</param>
    /// <param name="payerAccount">The payer's Idram account.</param>
    /// <param name="transactionId">Idram's transaction id.</param>
    void MarkPaid(string billNo, long amountMinor, string payerAccount, string transactionId);
}
