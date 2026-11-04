namespace Innovayse.Hostpanel.Plugins.Idram.Domain;

/// <summary>
/// The address of Idram's merchant payment form and the rule for an address an operator may configure instead.
/// The payer is sent to this address with the order details in it, so a setting that points anywhere else would
/// hand the payer to a stranger from a page they trust. Only an absolute https address on an Idram host is accepted.
/// </summary>
internal static class IdramPaymentUrl
{
    /// <summary>Idram's production merchant payment form address, used when no address is configured.</summary>
    public const string Production = "https://banking.idram.am/Payment/GetPayment";

    /// <summary>
    /// The hosts a configured payment form address may name, compared without regard to case. Add a host here, with a
    /// CHANGELOG entry, when Idram issues a test environment address; a setting alone can never widen the list.
    /// </summary>
    public static readonly IReadOnlyList<string> AllowedHosts = new[] { "banking.idram.am" };

    /// <summary>Checks that an address is one the plugin may send a payer to.</summary>
    /// <param name="url">The address text from the settings.</param>
    /// <returns>
    /// <see langword="true"/> for an absolute https address with no credentials, on the default port, whose host is
    /// in <see cref="AllowedHosts"/>; otherwise <see langword="false"/>.
    /// </returns>
    public static bool IsAllowed(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        return uri.Scheme == Uri.UriSchemeHttps
            && uri.UserInfo.Length == 0
            && uri.IsDefaultPort
            && AllowedHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
    }
}
