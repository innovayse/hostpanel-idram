namespace Innovayse.Hostpanel.Plugins.Idram.Domain;

/// <summary>
/// The rule for the payer's e-mail address sent to Idram as <c>EDP_EMAIL</c>. The address is personal data and is sent
/// only to Idram, so the plugin sends it only when it is a plain address and leaves the field out otherwise: a payment
/// is never refused over a receipt address.
/// </summary>
internal static class IdramPayerEmail
{
    /// <summary>The longest address sent, in characters; the limit of an e-mail address.</summary>
    public const int MaxLength = 254;

    /// <summary>Cleans the address the host knows for the payer.</summary>
    /// <param name="email">The host's address for the payer, possibly <see langword="null"/>.</param>
    /// <returns>
    /// The trimmed address, or <see langword="null"/> when it is missing, blank, longer than <see cref="MaxLength"/>,
    /// holds white space or a control character inside, or has no <c>@</c> with text on both sides.
    /// </returns>
    public static string? Clean(string? email)
    {
        var text = email?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxLength)
        {
            return null;
        }

        if (text.Any(character => char.IsControl(character) || char.IsWhiteSpace(character)))
        {
            return null;
        }

        var at = text.IndexOf('@');
        return at > 0 && at < text.Length - 1 && at == text.LastIndexOf('@') ? text : null;
    }
}
