using Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Idram.Domain;

/// <summary>The outcome of one Idram callback: what was decided and the plain-text body to answer with.</summary>
/// <param name="Verdict">What the plugin decided.</param>
/// <param name="ResponseBody">The body to return with HTTP 200: <c>OK</c> for an accepted callback, <c>REJECTED</c> otherwise.</param>
/// <param name="Reason">A short log-safe reason for a rejection; <see langword="null"/> when accepted. Never contains the secret key.</param>
/// <param name="BillNo">The order number a confirmed payment is recorded for; <see langword="null"/> for any other verdict.</param>
public sealed record IdramCallbackResult(
    IdramCallbackVerdict Verdict, string ResponseBody, string? Reason = null, string? BillNo = null)
{
    /// <summary>Builds an accepted result.</summary>
    /// <param name="verdict">The accepted verdict, <see cref="IdramCallbackVerdict.PreCheckAccepted"/>.</param>
    /// <returns>The result carrying the <c>OK</c> body.</returns>
    internal static IdramCallbackResult Accept(IdramCallbackVerdict verdict)
    {
        return new IdramCallbackResult(verdict, IdramFormFields.AcceptBody);
    }

    /// <summary>Builds the result of a confirmed payment.</summary>
    /// <param name="billNo">The order number the payment is recorded for.</param>
    /// <returns>The result carrying the <c>OK</c> body and the order number.</returns>
    internal static IdramCallbackResult Confirm(string billNo)
    {
        return new IdramCallbackResult(IdramCallbackVerdict.PaymentConfirmed, IdramFormFields.AcceptBody, BillNo: billNo);
    }

    /// <summary>Builds a refusal.</summary>
    /// <param name="reason">A short log-safe reason.</param>
    /// <returns>The result carrying the rejection body.</returns>
    internal static IdramCallbackResult Reject(string reason)
    {
        return new IdramCallbackResult(IdramCallbackVerdict.Rejected, IdramFormFields.RejectBody, reason);
    }
}
