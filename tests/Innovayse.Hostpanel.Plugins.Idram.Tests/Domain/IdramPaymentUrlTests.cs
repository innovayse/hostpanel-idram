using Innovayse.Hostpanel.Plugins.Idram.Domain;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Domain;

/// <summary>Tests for <see cref="IdramPaymentUrl"/>.</summary>
public class IdramPaymentUrlTests
{
    /// <summary>The production address passes its own rule, so the default can never be refused.</summary>
    [Fact]
    public void IsAllowed_AcceptsTheProductionAddress()
    {
        Assert.True(IdramPaymentUrl.IsAllowed(IdramPaymentUrl.Production));
    }

    /// <summary>Anything that is not an https address on a listed host is refused, null and blank included.</summary>
    /// <param name="url">The address text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("http://banking.idram.am/pay")]
    [InlineData("https://idram.am/pay")]
    [InlineData("https://banking.idram.am:444/pay")]
    [InlineData("https://x@banking.idram.am/pay")]
    [InlineData("https://user:pass@banking.idram.am/pay")]
    [InlineData("https://banking.idram.am.evil.example.test/pay")]
    [InlineData("https://banking.idram.am@evil.example.test/pay")]
    [InlineData("https://evil.example.test/Payment/GetPayment")]
    [InlineData("ftp://banking.idram.am/pay")]
    [InlineData("//banking.idram.am/pay")]
    [InlineData("/Payment/GetPayment")]
    [InlineData("javascript:alert(1)")]
    [InlineData("banking.idram.am")]
    public void IsAllowed_RefusesEverythingElse(string? url)
    {
        Assert.False(IdramPaymentUrl.IsAllowed(url));
    }
}
