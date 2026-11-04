using Innovayse.Hostpanel.Plugins.Idram.Domain;
using Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Idram.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Domain;

/// <summary>Tests for <see cref="IdramOrderRecord"/>.</summary>
public class IdramOrderRecordTests
{
    /// <summary>The generated text shows the order but hides the payer's account.</summary>
    [Fact]
    public void ToString_HidesThePayerAccount()
    {
        var record = new IdramOrderRecord(
            "INV7-1762257600", 150000, IdramOrderState.Paid, DateTimeOffset.UnixEpoch, "55501", IdramTestData.PayerAccount);

        var text = record.ToString();

        Assert.DoesNotContain(IdramTestData.PayerAccount, text);
        Assert.DoesNotContain("PayerAccount", text);
        Assert.Contains("BillNo = INV7-1762257600", text);
        Assert.Contains("State = Paid", text);
    }
}
