using Innovayse.Hostpanel.Plugins.Idram.Domain;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Domain;

/// <summary>Tests for <see cref="IdramAmount"/>.</summary>
public class IdramAmountTests
{
    /// <summary>Minor units are written with a dot and two decimals whatever the machine culture.</summary>
    /// <param name="minor">The amount in luma.</param>
    /// <param name="expected">The text Idram expects.</param>
    [Theory]
    [InlineData(1L, "0.01")]
    [InlineData(100L, "1.00")]
    [InlineData(150050L, "1500.50")]
    [InlineData(123456789L, "1234567.89")]
    public void ToWire_FormatsTwoDecimalsWithDot(long minor, string expected)
    {
        Assert.Equal(expected, IdramAmount.ToWire(minor, "051"));
    }

    /// <summary>A zero or negative amount cannot be charged.</summary>
    /// <param name="minor">The amount.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    public void ToWire_RefusesNonPositiveAmounts(long minor)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => IdramAmount.ToWire(minor, "051"));
    }

    /// <summary>Valid amount texts parse back to the exact minor units.</summary>
    /// <param name="wire">The text.</param>
    /// <param name="expected">The minor units.</param>
    [Theory]
    [InlineData("1500.00", 150000L)]
    [InlineData("1500.5", 150050L)]
    [InlineData("1500", 150000L)]
    [InlineData("0.01", 1L)]
    public void TryParseMinor_ReadsValidAmounts(string wire, long expected)
    {
        Assert.True(IdramAmount.TryParseMinor(wire, "051", out var minor));
        Assert.Equal(expected, minor);
    }

    /// <summary>Garbage, zero, negative, thousands separators, exponents, a missing whole or fraction part and sub-luma precision are all refused.</summary>
    /// <param name="wire">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1.00")]
    [InlineData("1,500.00")]
    [InlineData("1e3")]
    [InlineData("1.005")]
    [InlineData("10.")]
    [InlineData(".5")]
    public void TryParseMinor_RefusesInvalidAmounts(string? wire)
    {
        Assert.False(IdramAmount.TryParseMinor(wire, "051", out var minor));
        Assert.Equal(0, minor);
    }

    /// <summary>The text written for a payment parses back to the same minor units.</summary>
    [Fact]
    public void ToWire_ThenTryParseMinor_RoundTrips()
    {
        Assert.True(IdramAmount.TryParseMinor(IdramAmount.ToWire(98765L, "051"), "051", out var minor));
        Assert.Equal(98765L, minor);
    }

    /// <summary>The decimals of the text follow the currency: dram has two, yen has none.</summary>
    /// <param name="currency">The numeric currency code.</param>
    /// <param name="expected">The expected text for 1500 minor units.</param>
    [Theory]
    [InlineData("051", "15.00")]
    [InlineData("392", "1500")]
    public void ToWire_FollowsTheDecimalsOfTheCurrency(string currency, string expected)
    {
        Assert.Equal(expected, IdramAmount.ToWire(1500L, currency));
    }

    /// <summary>Zeros after the last needed decimal carry no value, so the amount still reads exactly.</summary>
    [Fact]
    public void TryParseMinor_ExtraZeroDecimals_AreRead()
    {
        Assert.True(IdramAmount.TryParseMinor("1500.000", "051", out var minor));
        Assert.Equal(150000L, minor);
    }
}
