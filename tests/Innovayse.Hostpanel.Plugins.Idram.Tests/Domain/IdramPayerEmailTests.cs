using Innovayse.Hostpanel.Plugins.Idram.Domain;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Domain;

/// <summary>Tests for <see cref="IdramPayerEmail"/>.</summary>
public class IdramPayerEmailTests
{
    /// <summary>A plain address is kept, trimmed.</summary>
    [Fact]
    public void Clean_KeepsAPlainAddressTrimmed()
    {
        Assert.Equal("payer@example.com", IdramPayerEmail.Clean("  payer@example.com\t"));
    }

    /// <summary>An address that is missing, blank, malformed or holds white space or control characters is dropped.</summary>
    /// <param name="email">The address text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("payer")]
    [InlineData("@example.com")]
    [InlineData("payer@")]
    [InlineData("a@b@example.com")]
    [InlineData("two words@example.com")]
    [InlineData("payer@exam\nple.com")]
    public void Clean_DropsAnUnusableAddress(string? email)
    {
        Assert.Null(IdramPayerEmail.Clean(email));
    }

    /// <summary>An address over the length limit is dropped, and one at the limit is kept.</summary>
    [Fact]
    public void Clean_EnforcesTheLengthLimit()
    {
        var atLimit = new string('a', IdramPayerEmail.MaxLength - "@b.co".Length) + "@b.co";

        Assert.Equal(atLimit, IdramPayerEmail.Clean(atLimit));
        Assert.Null(IdramPayerEmail.Clean("x" + atLimit));
    }
}
