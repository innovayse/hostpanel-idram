namespace Innovayse.Hostpanel.Plugins.Idram.Domain;

/// <summary>
/// What the plugin keeps in the host's data store about a payment it started and Idram has not confirmed yet: the amount
/// the payer was asked to pay, which the callbacks are compared with. Once Idram confirms the payment the record is
/// replaced by an <see cref="IdramPaidRecord"/>.
/// </summary>
/// <param name="BillNo">The merchant order number sent as <c>EDP_BILL_NO</c>.</param>
/// <param name="AmountMinor">The amount the payer was asked to pay, in minor units.</param>
internal sealed record IdramOrderRecord(string BillNo, long AmountMinor);
