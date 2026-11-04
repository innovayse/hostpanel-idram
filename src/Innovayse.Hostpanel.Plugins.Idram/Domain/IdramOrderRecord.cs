using System.Text;
using Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Idram.Domain;

/// <summary>What the plugin remembers about one payment it started.</summary>
/// <param name="BillNo">The merchant order number sent as <c>EDP_BILL_NO</c>; the key of the record.</param>
/// <param name="AmountMinor">The amount the payer was asked to pay, in minor units.</param>
/// <param name="State">Whether Idram has confirmed the payment.</param>
/// <param name="CreatedAt">When the payment was started.</param>
/// <param name="TransactionId">Idram's transaction id; set only once <paramref name="State"/> is <see cref="IdramOrderState.Paid"/>.</param>
/// <param name="PayerAccount">The payer's Idram account; set only once paid.</param>
internal sealed record IdramOrderRecord(
    string BillNo,
    long AmountMinor,
    IdramOrderState State,
    DateTimeOffset CreatedAt,
    string? TransactionId = null,
    string? PayerAccount = null)
{
    /// <summary>
    /// Writes the members <c>ToString</c> shows, leaving <see cref="PayerAccount"/> out: it identifies a person, and a
    /// record that lands in a log line or an exception message through its generated text must not carry it.
    /// </summary>
    /// <param name="builder">The builder the record text is written to.</param>
    /// <returns><see langword="true"/>, because members were written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder
            .Append("BillNo = ").Append(BillNo)
            .Append(", AmountMinor = ").Append(AmountMinor)
            .Append(", State = ").Append(State)
            .Append(", CreatedAt = ").Append(CreatedAt)
            .Append(", TransactionId = ").Append(TransactionId);
        return true;
    }
}
