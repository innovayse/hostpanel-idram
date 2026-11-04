namespace Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Configuration;

/// <summary>
/// Keys of the plugin's admin-configured settings, matching the <c>key</c> values declared in
/// <c>plugin.json</c> (which stays literal: it is data read by the plugin loader, not compiled C#).
/// </summary>
internal static class IdramConfigKeys
{
    /// <summary>Key for the merchant Idram account number (<c>EDP_REC_ACCOUNT</c>).</summary>
    public const string RecAccount = "EDP_REC_ACCOUNT";

    /// <summary>Key for the merchant secret key used to verify confirmation checksums.</summary>
    public const string SecretKey = "SECRET_KEY";

    /// <summary>Key for the default payment form language.</summary>
    public const string Language = "EDP_LANGUAGE";

    /// <summary>Key for the payment form URL, overridable to reach a test environment.</summary>
    public const string PaymentUrl = "PAYMENT_URL";
}
