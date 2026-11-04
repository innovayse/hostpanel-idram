using System.Text;
using Innovayse.Hostpanel.Plugins.Idram.Domain;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Domain;

/// <summary>Tests for <see cref="IdramFormBody"/>.</summary>
public class IdramFormBodyTests
{
    /// <summary>Parses text as the UTF-8 body the host forwards.</summary>
    /// <param name="text">The form text.</param>
    /// <returns>The fields.</returns>
    private static IReadOnlyDictionary<string, string> Parse(string text)
    {
        return IdramFormBody.Parse(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>Plain pairs become fields.</summary>
    [Fact]
    public void Parse_ReadsPairs()
    {
        var fields = Parse("EDP_BILL_NO=INV7&EDP_AMOUNT=1500.00");

        Assert.Equal("INV7", fields["EDP_BILL_NO"]);
        Assert.Equal("1500.00", fields["EDP_AMOUNT"]);
    }

    /// <summary>Percent escapes and plus signs are decoded the way a form is encoded.</summary>
    [Fact]
    public void Parse_DecodesEscapesAndPlus()
    {
        var fields = Parse("EDP_DESCRIPTION=Invoice+%237%20paid&A%20B=%D5%A1");

        Assert.Equal("Invoice #7 paid", fields["EDP_DESCRIPTION"]);
        Assert.Equal("ա", fields["A B"]);
    }

    /// <summary>An empty body gives no fields, and a pair without a value gives an empty value.</summary>
    [Fact]
    public void Parse_HandlesEmptyBodyAndMissingValues()
    {
        Assert.Empty(Parse(string.Empty));
        Assert.Equal(string.Empty, Parse("EDP_PRECHECK")["EDP_PRECHECK"]);
        Assert.Equal(string.Empty, Parse("EDP_PRECHECK=")["EDP_PRECHECK"]);
    }

    /// <summary>A repeated name keeps its first value, so a later duplicate cannot replace what was signed.</summary>
    [Fact]
    public void Parse_KeepsTheFirstValueOfARepeatedName()
    {
        var fields = Parse("EDP_AMOUNT=1500.00&EDP_AMOUNT=1.00");

        Assert.Equal("1500.00", fields["EDP_AMOUNT"]);
    }

    /// <summary>A pair with no name and stray separators are skipped.</summary>
    [Fact]
    public void Parse_SkipsPairsWithoutAName()
    {
        var fields = Parse("&=orphan&&A=1&");

        Assert.Equal("1", Assert.Single(fields).Value);
    }
}
