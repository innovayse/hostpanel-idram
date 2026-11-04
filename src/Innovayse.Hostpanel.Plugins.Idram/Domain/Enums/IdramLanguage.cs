namespace Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;

/// <summary>
/// The languages the Idram payment form is shown in. Values start at 1; 0 is not a language.
/// The wire code Idram expects in <c>EDP_LANGUAGE</c> is produced by <see cref="IdramLanguageCodes"/>.
/// </summary>
internal enum IdramLanguage
{
    /// <summary>Armenian, wire code <c>AM</c>.</summary>
    Armenian = 1,

    /// <summary>English, wire code <c>EN</c>.</summary>
    English = 2,

    /// <summary>Russian, wire code <c>RU</c>.</summary>
    Russian = 3,
}
