namespace Innovayse.Hostpanel.Plugins.Idram.Domain;

/// <summary>
/// What the plugin keeps in the host's data store about a payment Idram confirmed. The payer's account is left out on
/// purpose: it identifies a person and nothing reads it back.
/// </summary>
/// <param name="BillNo">The merchant order number sent as <c>EDP_BILL_NO</c>.</param>
/// <param name="AmountMinor">The amount Idram confirmed, in minor units.</param>
/// <param name="TransactionId">Idram's transaction id of the confirmation.</param>
internal sealed record IdramPaidRecord(string BillNo, long AmountMinor, string TransactionId);
