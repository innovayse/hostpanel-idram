namespace Innovayse.Hostpanel.Plugins.Idram.Domain;

/// <summary>The names of the form fields exchanged with Idram, exactly as the merchant API spells them.</summary>
internal static class IdramFormFields
{
    /// <summary>Outbound and inbound: the merchant's Idram account number.</summary>
    public const string RecAccount = "EDP_REC_ACCOUNT";

    /// <summary>Outbound and inbound: the amount in main currency units with a dot, for example <c>1500.00</c>.</summary>
    public const string Amount = "EDP_AMOUNT";

    /// <summary>Outbound and inbound: the merchant's order number.</summary>
    public const string BillNo = "EDP_BILL_NO";

    /// <summary>Outbound: the payment form language, <c>AM</c>, <c>EN</c> or <c>RU</c>.</summary>
    public const string Language = "EDP_LANGUAGE";

    /// <summary>Outbound: free text shown to the payer.</summary>
    public const string Description = "EDP_DESCRIPTION";

    /// <summary>Outbound, optional: the payer's e-mail address, so Idram can send the payer a receipt.</summary>
    public const string Email = "EDP_EMAIL";

    /// <summary>Inbound pre-check marker: <c>YES</c> on the first callback, absent on the confirmation.</summary>
    public const string PreCheck = "EDP_PRECHECK";

    /// <summary>Inbound confirmation: the payer's Idram account.</summary>
    public const string PayerAccount = "EDP_PAYER_ACCOUNT";

    /// <summary>Inbound confirmation: Idram's transaction id.</summary>
    public const string TransId = "EDP_TRANS_ID";

    /// <summary>Inbound confirmation: the transaction date, <c>dd/MM/yyyy</c>.</summary>
    public const string TransDate = "EDP_TRANS_DATE";

    /// <summary>Inbound confirmation: the MD5 checksum, in hexadecimal.</summary>
    public const string Checksum = "EDP_CHECKSUM";

    /// <summary>The value of <see cref="PreCheck"/> that marks a pre-check callback.</summary>
    public const string PreCheckYes = "YES";

    /// <summary>The body Idram requires to treat a callback as accepted.</summary>
    public const string AcceptBody = "OK";

    /// <summary>The body this plugin answers a refused callback with; anything but <see cref="AcceptBody"/> is a refusal.</summary>
    public const string RejectBody = "REJECTED";
}
