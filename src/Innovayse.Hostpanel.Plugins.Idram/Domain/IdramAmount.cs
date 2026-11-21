using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.Idram.Domain;

/// <summary>
/// Converts between the host's minor units (luma) and the decimal text Idram uses in <c>EDP_AMOUNT</c>. The digits of the
/// currency's minor unit come from <see cref="PluginMoney"/>; what stays here is the rule that an Idram amount is
/// positive.
/// </summary>
internal static class IdramAmount
{
    /// <summary>
    /// Formats an amount the way Idram expects it: invariant culture, dot separator, the decimals of the currency.
    /// </summary>
    /// <param name="amountMinor">The amount in minor units; must be positive.</param>
    /// <param name="currency">The ISO 4217 numeric code of the currency, for example <c>051</c>.</param>
    /// <returns>The text, for example <c>1500.50</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is zero or negative.</exception>
    public static string ToWire(long amountMinor, string currency)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amountMinor);

        return PluginMoney.ToDecimalText(amountMinor, currency);
    }

    /// <summary>Reads Idram's amount text into minor units, refusing anything finer than a luma.</summary>
    /// <param name="wire">The text received in <c>EDP_AMOUNT</c>.</param>
    /// <param name="currency">The ISO 4217 numeric code of the currency, for example <c>051</c>.</param>
    /// <param name="amountMinor">The amount in minor units when the text is a valid positive amount.</param>
    /// <returns>
    /// <see langword="true"/> when the text is a plain, exact, positive amount that fits a <see cref="long"/>.
    /// </returns>
    public static bool TryParseMinor(string? wire, string currency, out long amountMinor)
    {
        amountMinor = 0;
        if (string.IsNullOrEmpty(wire))
        {
            return false;
        }

        try
        {
            var minor = PluginMoney.ToMinorUnits(wire, currency);
            if (minor <= 0)
            {
                return false;
            }

            amountMinor = minor;
            return true;
        }
        catch (Exception error) when (error is FormatException or OverflowException)
        {
            return false;
        }
    }
}
