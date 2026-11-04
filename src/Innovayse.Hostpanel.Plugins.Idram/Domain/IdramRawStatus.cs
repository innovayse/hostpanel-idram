namespace Innovayse.Hostpanel.Plugins.Idram.Domain;

/// <summary>
/// The raw status words the plugin reports to the host in <c>GatewayPaymentStatus.RawStatus</c>. Idram has no status
/// query, so these name what the plugin itself remembers, never something Idram said.
/// </summary>
internal static class IdramRawStatus
{
    /// <summary>A verified confirmation was recorded for the order.</summary>
    public const string Paid = "paid";

    /// <summary>The order was started here and no confirmation has been recorded.</summary>
    public const string Registered = "registered";

    /// <summary>The plugin does not know the order, for example after a restart.</summary>
    public const string Unknown = "unknown";
}
