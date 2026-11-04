using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Idram.Domain;

/// <summary>
/// Converts between the host's minor units (luma) and the decimal text Idram uses in <c>EDP_AMOUNT</c>.
/// Idram settles in Armenian dram only, which has two decimals.
/// </summary>
internal static class IdramAmount
{
    /// <summary>Minor units in one main unit.</summary>
    private const int MinorPerMajor = 100;

    /// <summary>Formats an amount the way Idram expects it: invariant culture, dot separator, two decimals.</summary>
    /// <param name="amountMinor">The amount in minor units; must be positive.</param>
    /// <returns>The text, for example <c>1500.50</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is zero or negative.</exception>
    public static string ToWire(long amountMinor)
    {
        if (amountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountMinor), amountMinor, "The amount must be positive.");
        }

        return (amountMinor / (decimal)MinorPerMajor).ToString("F2", CultureInfo.InvariantCulture);
    }

    /// <summary>Reads Idram's amount text into minor units, refusing anything finer than a luma.</summary>
    /// <param name="wire">The text received in <c>EDP_AMOUNT</c>.</param>
    /// <param name="amountMinor">The amount in minor units when the text is a valid positive amount.</param>
    /// <returns><see langword="true"/> when the text parsed.</returns>
    public static bool TryParseMinor(string? wire, out long amountMinor)
    {
        amountMinor = 0;
        if (!decimal.TryParse(wire, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var main))
        {
            return false;
        }

        var minor = main * MinorPerMajor;
        if (minor <= 0 || minor != decimal.Truncate(minor) || minor > long.MaxValue)
        {
            return false;
        }

        amountMinor = (long)minor;
        return true;
    }
}
