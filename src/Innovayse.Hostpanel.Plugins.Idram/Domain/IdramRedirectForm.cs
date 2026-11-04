using System.Text;

namespace Innovayse.Hostpanel.Plugins.Idram.Domain;

/// <summary>
/// The merchant payment form the payer's browser must submit to Idram: a target address and the
/// <c>EDP_*</c> fields in the order Idram documents them.
/// </summary>
/// <param name="ActionUrl">The Idram payment form address the form is posted to.</param>
/// <param name="Fields">The fields, in order; names are unique.</param>
public sealed record IdramRedirectForm(string ActionUrl, IReadOnlyList<KeyValuePair<string, string>> Fields)
{
    /// <summary>
    /// Renders the same fields as a query string appended to <see cref="ActionUrl"/>. This is the only shape
    /// the host's <c>PaymentSession.RedirectUrl</c> can carry. Whether Idram's form accepts a GET is an open
    /// assumption that needs the sandbox to confirm; see the readme.
    /// </summary>
    /// <returns>The absolute URL with every value percent-encoded.</returns>
    public string ToQueryUrl()
    {
        var builder = new StringBuilder(ActionUrl);
        builder.Append(ActionUrl.Contains('?', StringComparison.Ordinal) ? '&' : '?');
        builder.Append(string.Join(
            '&',
            Fields.Select(field => $"{Uri.EscapeDataString(field.Key)}={Uri.EscapeDataString(field.Value)}")));
        return builder.ToString();
    }
}
