using System.Text;

namespace Innovayse.Hostpanel.Plugins.Idram.Domain;

/// <summary>
/// Reads the <c>application/x-www-form-urlencoded</c> body Idram posts to the merchant result address into the field
/// dictionary the callback processor works on. Pure: bytes in, fields out.
/// </summary>
internal static class IdramFormBody
{
    /// <summary>Splits a form body into its fields.</summary>
    /// <param name="body">The raw request body, UTF-8 form encoding; may be empty.</param>
    /// <returns>
    /// The decoded fields by name. A name sent twice keeps its first value, so a duplicate can never replace the value
    /// a checksum was computed over by the sender. A pair with an empty name is skipped.
    /// </returns>
    public static IReadOnlyDictionary<string, string> Parse(ReadOnlySpan<byte> body)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        var text = Encoding.UTF8.GetString(body);
        foreach (var pair in text.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');
            var name = Decode(separator < 0 ? pair : pair[..separator]);
            var value = separator < 0 ? string.Empty : Decode(pair[(separator + 1)..]);
            if (name.Length > 0)
            {
                fields.TryAdd(name, value);
            }
        }

        return fields;
    }

    /// <summary>Decodes one form-encoded token: <c>+</c> is a space, then percent escapes are resolved.</summary>
    /// <param name="token">The encoded name or value.</param>
    /// <returns>The decoded text; a malformed escape is left as it was written.</returns>
    private static string Decode(string token)
    {
        return Uri.UnescapeDataString(token.Replace('+', ' '));
    }
}
