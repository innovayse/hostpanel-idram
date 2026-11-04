using Innovayse.Hostpanel.Plugins.Idram.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Idram.Domain;
using Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Idram.Application;

/// <summary>
/// Decides what to answer Idram's two server-to-server callbacks to the merchant result address: the pre-check
/// (<c>EDP_PRECHECK=YES</c>) that asks whether the order may be paid, and the confirmation that reports a payment
/// together with its <c>EDP_CHECKSUM</c>. Decision logic over a form dictionary: no HTTP types, so the entry point that
/// receives the call only has to pass the form fields in and write the body back.
/// </summary>
/// <remarks>
/// What decides "paid" is the durable ledger (<see cref="IIdramPaidLedger"/>), which every instance and every restart
/// shares. The in-memory book only knows the payments this instance started, so it supplies the amount asked for when
/// it has it; an order it does not know (started by another instance, or before a restart) is judged on the ledger and
/// on Idram's checksum alone, because refusing it would make a second instance unable to take any payment.
/// </remarks>
internal sealed class IdramCallbackProcessor
{
    /// <summary>The payments this instance started: the amount asked for, and the status cache.</summary>
    private readonly IIdramOrderBook _orders;

    /// <summary>The durable record of confirmed payments, bound to the current call.</summary>
    private readonly IIdramPaidLedger _ledger;

    /// <summary>The merchant account every callback must name.</summary>
    private readonly string _recAccount;

    /// <summary>The merchant secret key the confirmation checksum is verified with.</summary>
    private readonly string _secretKey;

    /// <summary>Initializes the processor.</summary>
    /// <param name="orders">The payments this instance started.</param>
    /// <param name="ledger">The durable record of confirmed payments.</param>
    /// <param name="recAccount">The configured merchant account (<c>EDP_REC_ACCOUNT</c>).</param>
    /// <param name="secretKey">The configured merchant secret key.</param>
    /// <exception cref="ArgumentNullException"><paramref name="orders"/> or <paramref name="ledger"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="recAccount"/> or <paramref name="secretKey"/> is empty.</exception>
    public IdramCallbackProcessor(IIdramOrderBook orders, IIdramPaidLedger ledger, string recAccount, string secretKey)
    {
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentException.ThrowIfNullOrWhiteSpace(recAccount);
        ArgumentException.ThrowIfNullOrWhiteSpace(secretKey);

        _orders = orders;
        _ledger = ledger;
        _recAccount = recAccount;
        _secretKey = secretKey;
    }

    /// <summary>Handles one callback.</summary>
    /// <param name="form">The decoded form fields Idram posted, by name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The verdict and the body to answer with. Never throws for bad input.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> is <see langword="null"/>.</exception>
    public async Task<IdramCallbackResult> ProcessAsync(IReadOnlyDictionary<string, string> form, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);

        var isPreCheck = form.TryGetValue(IdramFormFields.PreCheck, out var marker)
            && string.Equals(marker, IdramFormFields.PreCheckYes, StringComparison.OrdinalIgnoreCase);
        return isPreCheck ? await PreCheckAsync(form, ct) : await ConfirmAsync(form, ct);
    }

    /// <summary>
    /// Answers the pre-check: the amount must be valid, the order must not be recorded as paid and, when this instance
    /// started the order, must be unpaid and carry the amount we asked for.
    /// </summary>
    /// <param name="form">The callback fields.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or a refusal with a reason.</returns>
    private async Task<IdramCallbackResult> PreCheckAsync(IReadOnlyDictionary<string, string> form, CancellationToken ct)
    {
        var account = Read(form, IdramFormFields.RecAccount);
        var amount = Read(form, IdramFormFields.Amount);
        var billNo = Read(form, IdramFormFields.BillNo);
        if (account is null || amount is null || billNo is null)
        {
            return IdramCallbackResult.Reject("pre-check is missing a required field");
        }

        if (!string.Equals(account, _recAccount, StringComparison.Ordinal))
        {
            return IdramCallbackResult.Reject("pre-check names another merchant account");
        }

        if (!IdramAmount.TryParseMinor(amount, out var amountMinor))
        {
            return IdramCallbackResult.Reject("pre-check amount is not a valid amount");
        }

        if (await _ledger.FindAsync(billNo, ct) is not null)
        {
            return IdramCallbackResult.Reject("pre-check for an order that is not payable");
        }

        var order = _orders.Find(billNo);
        if (order is not null && order.State != IdramOrderState.Registered)
        {
            return IdramCallbackResult.Reject("pre-check for an order that is not payable");
        }

        if (order is not null && order.AmountMinor != amountMinor)
        {
            return IdramCallbackResult.Reject("pre-check amount differs from the order");
        }

        return IdramCallbackResult.Accept(IdramCallbackVerdict.PreCheckAccepted);
    }

    /// <summary>
    /// Answers the payment confirmation. The checksum is verified first, before the order is looked at, so a forged
    /// callback learns nothing about which order numbers exist.
    /// </summary>
    /// <param name="form">The callback fields.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted once the order is recorded as paid, or a refusal with a reason.</returns>
    private async Task<IdramCallbackResult> ConfirmAsync(IReadOnlyDictionary<string, string> form, CancellationToken ct)
    {
        var account = Read(form, IdramFormFields.RecAccount);
        var amount = Read(form, IdramFormFields.Amount);
        var billNo = Read(form, IdramFormFields.BillNo);
        var payer = Read(form, IdramFormFields.PayerAccount);
        var transId = Read(form, IdramFormFields.TransId);
        var transDate = Read(form, IdramFormFields.TransDate);
        var checksum = Read(form, IdramFormFields.Checksum);
        if (account is null || amount is null || billNo is null || payer is null
            || transId is null || transDate is null || checksum is null)
        {
            return IdramCallbackResult.Reject("confirmation is missing a required field");
        }

        var expected = IdramChecksum.Compute(account, amount, _secretKey, billNo, payer, transId, transDate);
        if (!IdramChecksum.Matches(checksum, expected))
        {
            return IdramCallbackResult.Reject("confirmation checksum does not match");
        }

        if (!string.Equals(account, _recAccount, StringComparison.Ordinal))
        {
            return IdramCallbackResult.Reject("confirmation names another merchant account");
        }

        if (!IdramAmount.TryParseMinor(amount, out var amountMinor))
        {
            return IdramCallbackResult.Reject("confirmation amount is not a valid amount");
        }

        // A validly signed underpayment of an order this instance started is still refused.
        var order = _orders.Find(billNo);
        if (order is not null && order.AmountMinor != amountMinor)
        {
            return IdramCallbackResult.Reject("confirmation amount differs from the order");
        }

        if (!await _ledger.TryRecordPaidAsync(billNo, amountMinor, transId, ct))
        {
            return IdramCallbackResult.Reject("confirmation does not match a payable order");
        }

        _orders.MarkPaid(billNo, amountMinor, payer, transId);
        return IdramCallbackResult.Accept(IdramCallbackVerdict.PaymentConfirmed);
    }

    /// <summary>Reads a field, treating a missing or blank value as absent.</summary>
    /// <param name="form">The callback fields.</param>
    /// <param name="name">The field name.</param>
    /// <returns>The value, or <see langword="null"/> when absent or blank.</returns>
    private static string? Read(IReadOnlyDictionary<string, string> form, string name)
    {
        return form.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
    }
}
