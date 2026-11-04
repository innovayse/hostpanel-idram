using Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Idram.Domain;

/// <summary>Converts between the languages Idram supports, their wire codes and the host's ISO 639-1 codes.</summary>
internal static class IdramLanguageCodes
{
    /// <summary>The <c>EDP_LANGUAGE</c> wire code for Armenian.</summary>
    public const string ArmenianWire = "AM";

    /// <summary>The <c>EDP_LANGUAGE</c> wire code for English.</summary>
    public const string EnglishWire = "EN";

    /// <summary>The <c>EDP_LANGUAGE</c> wire code for Russian.</summary>
    public const string RussianWire = "RU";

    /// <summary>The ISO 639-1 code the host uses for Armenian.</summary>
    public const string ArmenianIso = "hy";

    /// <summary>The ISO 639-1 code the host uses for English.</summary>
    public const string EnglishIso = "en";

    /// <summary>The ISO 639-1 code the host uses for Russian.</summary>
    public const string RussianIso = "ru";

    /// <summary>Gets the code Idram expects in <c>EDP_LANGUAGE</c>.</summary>
    /// <param name="language">The language.</param>
    /// <returns>The two-letter upper-case wire code.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="language"/> is not a defined language.</exception>
    public static string ToWire(IdramLanguage language)
    {
        return language switch
        {
            IdramLanguage.Armenian => ArmenianWire,
            IdramLanguage.English => EnglishWire,
            IdramLanguage.Russian => RussianWire,
            _ => throw new ArgumentOutOfRangeException(nameof(language), language, "Not an Idram language."),
        };
    }

    /// <summary>Reads a wire code (as stored in the settings), without regard to case.</summary>
    /// <param name="code">The code, for example <c>AM</c>; may be <see langword="null"/>.</param>
    /// <returns>The language, or <see langword="null"/> when the code is empty or unknown.</returns>
    public static IdramLanguage? FromWire(string? code)
    {
        return code?.Trim().ToUpperInvariant() switch
        {
            ArmenianWire => IdramLanguage.Armenian,
            EnglishWire => IdramLanguage.English,
            RussianWire => IdramLanguage.Russian,
            _ => null,
        };
    }

    /// <summary>Reads the ISO 639-1 language the host passes in a payment instruction.</summary>
    /// <param name="iso">The code, for example <c>hy</c>; may be <see langword="null"/>.</param>
    /// <returns>The language, or <see langword="null"/> when the code is empty or Idram does not offer it.</returns>
    public static IdramLanguage? FromIso(string? iso)
    {
        return iso?.Trim().ToLowerInvariant() switch
        {
            ArmenianIso => IdramLanguage.Armenian,
            EnglishIso => IdramLanguage.English,
            RussianIso => IdramLanguage.Russian,
            _ => null,
        };
    }
}
