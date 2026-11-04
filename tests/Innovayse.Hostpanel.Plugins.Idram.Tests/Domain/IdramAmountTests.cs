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
        Assert.Equal(expected, IdramAmount.ToWire(minor));
    }

    /// <summary>A zero or negative amount cannot be charged.</summary>
    /// <param name="minor">The amount.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    public void ToWire_RefusesNonPositiveAmounts(long minor)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => IdramAmount.ToWire(minor));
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
        Assert.True(IdramAmount.TryParseMinor(wire, out var minor));
        Assert.Equal(expected, minor);
    }

    /// <summary>Garbage, zero, negative, thousands separators, exponents and sub-luma precision are all refused.</summary>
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
    public void TryParseMinor_RefusesInvalidAmounts(string? wire)
    {
        Assert.False(IdramAmount.TryParseMinor(wire, out var minor));
        Assert.Equal(0, minor);
    }

    /// <summary>The text written for a payment parses back to the same minor units.</summary>
    [Fact]
    public void ToWire_ThenTryParseMinor_RoundTrips()
    {
        Assert.True(IdramAmount.TryParseMinor(IdramAmount.ToWire(98765L), out var minor));
        Assert.Equal(98765L, minor);
    }
}
