using Innovayse.Hostpanel.Plugins.Idram.Domain;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Domain;

/// <summary>Tests for <see cref="IdramRedirectForm"/>.</summary>
public class IdramRedirectFormTests
{
    /// <summary>Builds a form whose values need escaping.</summary>
    /// <param name="url">The action URL.</param>
    /// <returns>The form.</returns>
    private static IdramRedirectForm Create(string url = "https://banking.example.test/pay")
    {
        return new IdramRedirectForm(url, new List<KeyValuePair<string, string>>
        {
            new("EDP_DESCRIPTION", "A&B <b>\"x\"</b> 100%"),
            new("EDP_AMOUNT", "10.00"),
        });
    }

    /// <summary>Query values are percent-encoded, so a description cannot add or end a parameter.</summary>
    [Fact]
    public void ToQueryUrl_PercentEncodesValues()
    {
        var url = Create().ToQueryUrl();

        Assert.Equal(
            "https://banking.example.test/pay?EDP_DESCRIPTION=A%26B%20%3Cb%3E%22x%22%3C%2Fb%3E%20100%25&EDP_AMOUNT=10.00",
            url);
    }

    /// <summary>An action URL that already has a query string gets the fields appended with an ampersand.</summary>
    [Fact]
    public void ToQueryUrl_AppendsToAnExistingQuery()
    {
        Assert.Contains("?a=1&EDP_DESCRIPTION=", Create("https://banking.example.test/pay?a=1").ToQueryUrl());
    }
}
