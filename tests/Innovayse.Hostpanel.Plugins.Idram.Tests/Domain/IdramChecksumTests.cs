using System.Security.Cryptography;
using System.Text;
using Innovayse.Hostpanel.Plugins.Idram.Domain;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Domain;

/// <summary>Tests for <see cref="IdramChecksum"/>.</summary>
public class IdramChecksumTests
{
    /// <summary>The digest is the MD5 of the seven values joined by colons, in Idram's documented order.</summary>
    [Fact]
    public void Compute_HashesTheDocumentedColonJoinedString()
    {
        var expected = MD5.HashData(Encoding.UTF8.GetBytes("100000001:1500.00:key:INV7:100000777:55501:04/11/2026"));

        var actual = IdramChecksum.Compute("100000001", "1500.00", "key", "INV7", "100000777", "55501", "04/11/2026");

        Assert.Equal(expected, actual);
    }

    /// <summary>A received checksum matches in either letter case.</summary>
    /// <param name="upper">Whether the received text is upper case.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Matches_IgnoresHexLetterCase(bool upper)
    {
        var digest = IdramChecksum.Compute("a", "1.00", "k", "b", "c", "d", "e");
        var hex = upper ? Convert.ToHexString(digest) : Convert.ToHexString(digest).ToLowerInvariant();

        Assert.True(IdramChecksum.Matches(hex, digest));
    }

    /// <summary>A different digest, a short value, non-hex text and null are all refused without throwing.</summary>
    /// <param name="received">The received text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABCD")]
    [InlineData("ZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZ")]
    [InlineData("00000000000000000000000000000000")]
    public void Matches_RefusesWrongOrMalformedValues(string? received)
    {
        var digest = IdramChecksum.Compute("a", "1.00", "k", "b", "c", "d", "e");

        Assert.False(IdramChecksum.Matches(received, digest));
    }

    /// <summary>Changing any single input changes the digest, so no field is left unprotected.</summary>
    [Fact]
    public void Compute_ChangesWhenAnyInputChanges()
    {
        var baseline = IdramChecksum.Compute("a", "1.00", "k", "b", "c", "d", "e");

        Assert.NotEqual(baseline, IdramChecksum.Compute("x", "1.00", "k", "b", "c", "d", "e"));
        Assert.NotEqual(baseline, IdramChecksum.Compute("a", "2.00", "k", "b", "c", "d", "e"));
        Assert.NotEqual(baseline, IdramChecksum.Compute("a", "1.00", "x", "b", "c", "d", "e"));
        Assert.NotEqual(baseline, IdramChecksum.Compute("a", "1.00", "k", "x", "c", "d", "e"));
        Assert.NotEqual(baseline, IdramChecksum.Compute("a", "1.00", "k", "b", "x", "d", "e"));
        Assert.NotEqual(baseline, IdramChecksum.Compute("a", "1.00", "k", "b", "c", "x", "e"));
        Assert.NotEqual(baseline, IdramChecksum.Compute("a", "1.00", "k", "b", "c", "d", "x"));
    }
}
