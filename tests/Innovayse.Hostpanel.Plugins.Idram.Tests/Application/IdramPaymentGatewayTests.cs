using Innovayse.Hostpanel.Plugins.Idram.Application;
using Innovayse.Hostpanel.Plugins.Idram.Domain;
using Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Idram.Tests.Support;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Application;

/// <summary>Tests for <see cref="IdramPaymentGateway"/>: the redirect form, status mapping and callback handling.</summary>
public class IdramPaymentGatewayTests
{
    /// <summary>Builds a payment instruction for a 1500.00 AMD invoice.</summary>
    /// <param name="language">The ISO 639-1 language, or <see langword="null"/>.</param>
    /// <param name="description">The description.</param>
    /// <returns>The instruction.</returns>
    private static PaymentInstruction Instruction(string? language = null, string? description = "Invoice #7")
    {
        return new PaymentInstruction("INV7-1762257600", 150000, "https://panel.example.com/pay/result", description, language);
    }

    /// <summary>Reads a field of the redirect form.</summary>
    /// <param name="form">The form.</param>
    /// <param name="name">The field name.</param>
    /// <returns>The value.</returns>
    private static string Field(IdramRedirectForm form, string name)
    {
        return form.Fields.Single(field => field.Key == name).Value;
    }

    /// <summary>The plugin settles in Armenian dram: the currency code is the ISO 4217 numeric 051.</summary>
    [Fact]
    public void CurrencyCode_IsArmenianDram()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());

        Assert.Equal("051", gateway.CurrencyCode);
        Assert.Equal(IdramPaymentGateway.ArmenianDram, gateway.CurrencyCode);
    }

    /// <summary>The form carries the five documented fields with the amount in main units.</summary>
    [Fact]
    public void BuildRedirectForm_CarriesTheDocumentedFields()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());

        var form = gateway.BuildRedirectForm(Instruction());

        Assert.Equal("https://banking.idram.am/Payment/GetPayment", form.ActionUrl);
        Assert.Equal(IdramTestData.RecAccount, Field(form, "EDP_REC_ACCOUNT"));
        Assert.Equal("1500.00", Field(form, "EDP_AMOUNT"));
        Assert.Equal("INV7-1762257600", Field(form, "EDP_BILL_NO"));
        Assert.Equal("Invoice #7", Field(form, "EDP_DESCRIPTION"));
        Assert.Equal("AM", Field(form, "EDP_LANGUAGE"));
    }

    /// <summary>The secret key never appears in the redirect.</summary>
    [Fact]
    public void BuildRedirectForm_NeverContainsTheSecretKey()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());

        var form = gateway.BuildRedirectForm(Instruction());

        Assert.DoesNotContain(IdramTestData.SecretKey, form.ToQueryUrl());
    }

    /// <summary>The payer's language wins, then the configured one, then Armenian.</summary>
    /// <param name="instructionLanguage">The language in the instruction.</param>
    /// <param name="configured">The configured language code.</param>
    /// <param name="expected">The wire code expected.</param>
    [Theory]
    [InlineData("ru", "EN", "RU")]
    [InlineData("hy", "EN", "AM")]
    [InlineData("en", null, "EN")]
    [InlineData(null, "EN", "EN")]
    [InlineData("de", "RU", "RU")]
    [InlineData(null, null, "AM")]
    [InlineData(null, "xx", "AM")]
    public void BuildRedirectForm_ChoosesTheLanguage(string? instructionLanguage, string? configured, string expected)
    {
        var gateway = IdramTestData.Gateway(
            IdramTestData.Book(), new Dictionary<string, string?> { [IdramConfigKeys.Language] = configured });

        var form = gateway.BuildRedirectForm(Instruction(instructionLanguage));

        Assert.Equal(expected, Field(form, "EDP_LANGUAGE"));
    }

    /// <summary>A configured payment URL on an Idram host replaces the default one, so the address stays operator-editable.</summary>
    [Fact]
    public void BuildRedirectForm_UsesTheConfiguredPaymentUrl()
    {
        var gateway = IdramTestData.Gateway(
            IdramTestData.Book(),
            new Dictionary<string, string?> { [IdramConfigKeys.PaymentUrl] = " https://BANKING.idram.am/Payment/Other " });

        Assert.Equal("https://BANKING.idram.am/Payment/Other", gateway.BuildRedirectForm(Instruction()).ActionUrl);
    }

    /// <summary>A blank payment URL setting means the production address, not an error.</summary>
    [Fact]
    public void BuildRedirectForm_FallsBackToProductionWhenThePaymentUrlIsBlank()
    {
        var gateway = IdramTestData.Gateway(
            IdramTestData.Book(), new Dictionary<string, string?> { [IdramConfigKeys.PaymentUrl] = "  " });

        Assert.Equal(IdramPaymentUrl.Production, gateway.BuildRedirectForm(Instruction()).ActionUrl);
    }

    /// <summary>
    /// A payment URL that is not an absolute https address on an Idram host is refused with a configuration error that
    /// names the setting but not the value, and no order is registered.
    /// </summary>
    /// <param name="url">The configured address.</param>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Theory]
    [InlineData("http://banking.idram.am/Payment/GetPayment")]
    [InlineData("https://evil.example.test/Payment/GetPayment")]
    [InlineData("https://banking.idram.am.evil.example.test/pay")]
    [InlineData("https://banking.idram.am@evil.example.test/pay")]
    [InlineData("https://user:pass@banking.idram.am/pay")]
    [InlineData("https://banking.idram.am:8443/pay")]
    [InlineData("//banking.idram.am/pay")]
    [InlineData("/Payment/GetPayment")]
    [InlineData("javascript:alert(1)")]
    [InlineData("banking.idram.am")]
    public async Task CreatePaymentAsync_RefusesAPaymentUrlOutsideIdram(string url)
    {
        var book = IdramTestData.Book();
        var gateway = IdramTestData.Gateway(book, new Dictionary<string, string?> { [IdramConfigKeys.PaymentUrl] = url });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => gateway.CreatePaymentAsync(Instruction(), CancellationToken.None));

        Assert.Contains("PAYMENT_URL", error.Message);
        Assert.DoesNotContain(url, error.Message);
        Assert.Null(book.Find("INV7-1762257600"));
    }

    /// <summary>A blank description falls back to the order number and control characters are stripped.</summary>
    [Fact]
    public void BuildRedirectForm_CleansTheDescription()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());

        Assert.Equal("INV7-1762257600", Field(gateway.BuildRedirectForm(Instruction(description: "  ")), "EDP_DESCRIPTION"));
        Assert.Equal("a b", Field(gateway.BuildRedirectForm(Instruction(description: "a\nb")), "EDP_DESCRIPTION"));
        Assert.Equal(255, Field(gateway.BuildRedirectForm(Instruction(description: new string('x', 500))), "EDP_DESCRIPTION").Length);
    }

    /// <summary>A description cut at the limit never splits a surrogate pair, so the text sent is valid UTF-16.</summary>
    [Fact]
    public void BuildRedirectForm_DoesNotSplitASurrogatePairWhenCutting()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());
        var description = new string('x', 254) + "😀" + "tail";

        var sent = Field(gateway.BuildRedirectForm(Instruction(description: description)), "EDP_DESCRIPTION");

        Assert.Equal(new string('x', 254), sent);
        Assert.False(char.IsHighSurrogate(sent[^1]));
    }

    /// <summary>A missing merchant account is a configuration error that names the setting, not the value.</summary>
    [Fact]
    public void BuildRedirectForm_ThrowsWhenTheMerchantAccountIsMissing()
    {
        var gateway = IdramTestData.Gateway(
            IdramTestData.Book(), new Dictionary<string, string?> { [IdramConfigKeys.RecAccount] = null });

        var error = Assert.Throws<InvalidOperationException>(() => gateway.BuildRedirectForm(Instruction()));

        Assert.Contains("EDP_REC_ACCOUNT", error.Message);
    }

    /// <summary>An empty or oversized order number and a non-positive amount are refused before anything is sent.</summary>
    [Fact]
    public void BuildRedirectForm_RefusesInvalidInstructions()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());

        Assert.Throws<ArgumentException>(() => gateway.BuildRedirectForm(Instruction() with { OrderNumber = " " }));
        Assert.Throws<ArgumentException>(() => gateway.BuildRedirectForm(Instruction() with { OrderNumber = new string('9', 65) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => gateway.BuildRedirectForm(Instruction() with { AmountMinor = 0 }));
    }

    /// <summary>Creating a payment returns the order number as gateway id and a redirect to Idram, and registers the order.</summary>
    [Fact]
    public async Task CreatePaymentAsync_ReturnsTheSessionAndRegistersTheOrder()
    {
        var book = IdramTestData.Book();
        var gateway = IdramTestData.Gateway(book);

        var session = await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        Assert.Equal("INV7-1762257600", session.GatewayOrderId);
        Assert.StartsWith("https://banking.idram.am/Payment/GetPayment?", session.RedirectUrl);
        Assert.Contains("EDP_AMOUNT=1500.00", session.RedirectUrl);
        Assert.Equal(IdramOrderState.Registered, IdramTestData.StateOf(book, "INV7-1762257600"));
    }

    /// <summary>An order that is not known, or known but unpaid, reads Pending, never Declined.</summary>
    [Fact]
    public async Task GetStatusAsync_IsPendingUntilPaid()
    {
        var book = IdramTestData.Book();
        var gateway = IdramTestData.Gateway(book);

        var unknown = await gateway.GetStatusAsync("INV7-1762257600", CancellationToken.None);
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);
        var registered = await gateway.GetStatusAsync("INV7-1762257600", CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, unknown.State);
        Assert.Equal(IdramRawStatus.Unknown, unknown.RawStatus);
        Assert.Equal(GatewayPaymentState.Pending, registered.State);
        Assert.Equal(IdramRawStatus.Registered, registered.RawStatus);
        Assert.Null(registered.TransactionId);
    }

    /// <summary>After a verified confirmation the status is Paid with Idram's transaction id, amount and currency.</summary>
    [Fact]
    public async Task GetStatusAsync_IsPaidAfterAVerifiedConfirmation()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);
        await gateway.HandleCallbackAsync(IdramTestData.ConfirmationForm("INV7-1762257600", "1500.00"), new FakePluginStore(), CancellationToken.None);

        var status = await gateway.GetStatusAsync("INV7-1762257600", CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(IdramRawStatus.Paid, status.RawStatus);
        Assert.Equal(IdramTestData.TransId, status.TransactionId);
        Assert.Equal(150000, status.AmountMinor);
        Assert.Equal("051", status.Currency);
    }

    /// <summary>The whole callback sequence works through the gateway: pre-check OK, then confirmation OK.</summary>
    [Fact]
    public async Task HandleCallback_AnswersPreCheckThenConfirmation()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        var preCheck = await gateway.HandleCallbackAsync(IdramTestData.PreCheckForm("INV7-1762257600", "1500.00"), new FakePluginStore(), CancellationToken.None);
        var confirmation = await gateway.HandleCallbackAsync(IdramTestData.ConfirmationForm("INV7-1762257600", "1500.00"), new FakePluginStore(), CancellationToken.None);

        Assert.Equal("OK", preCheck.ResponseBody);
        Assert.Equal("OK", confirmation.ResponseBody);
    }

    /// <summary>A forged confirmation through the gateway leaves the payment pending.</summary>
    [Fact]
    public async Task HandleCallback_KeepsThePaymentPendingOnAForgedChecksum()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        var result = await gateway.HandleCallbackAsync(IdramTestData.ConfirmationForm("INV7-1762257600", "1500.00", secretKey: "wrong"), new FakePluginStore(), CancellationToken.None);
        var status = await gateway.GetStatusAsync("INV7-1762257600", CancellationToken.None);

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
        Assert.Equal(GatewayPaymentState.Pending, status.State);
    }

    /// <summary>Without the secret key the plugin refuses every callback instead of skipping verification.</summary>
    [Fact]
    public async Task HandleCallback_RefusesEverythingWhenTheSecretKeyIsMissing()
    {
        var book = IdramTestData.Book();
        var gateway = IdramTestData.Gateway(book, new Dictionary<string, string?> { [IdramConfigKeys.SecretKey] = null });
        book.Register("INV7-1762257600", 150000);

        var result = await gateway.HandleCallbackAsync(IdramTestData.ConfirmationForm("INV7-1762257600", "1500.00"), new FakePluginStore(), CancellationToken.None);

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
        Assert.Equal(IdramOrderState.Registered, IdramTestData.StateOf(book, "INV7-1762257600"));
    }

    /// <summary>Idram has no refund call, so a refund says so instead of pretending to succeed.</summary>
    [Fact]
    public async Task RefundAsync_IsNotSupported()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());

        await Assert.ThrowsAsync<NotSupportedException>(
            () => gateway.RefundAsync("INV7-1762257600", 100, CancellationToken.None));
    }

    /// <summary>The refund overload the host calls says the same thing: no refund call exists, and the refund id changes nothing.</summary>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Fact]
    public async Task RefundAsync_WithInstruction_IsNotSupported()
    {
        IPaymentPlugin gateway = IdramTestData.Gateway(IdramTestData.Book());

        var error = await Assert.ThrowsAsync<NotSupportedException>(
            () => gateway.RefundAsync(new RefundInstruction("INV7-1762257600", 100, "refund-1", AlreadyRefundedMinor: 0), CancellationToken.None));

        Assert.Contains("no refund", error.Message);
        await Assert.ThrowsAsync<ArgumentNullException>(() => gateway.RefundAsync(null!, CancellationToken.None));
    }

    /// <summary>The confirmation call answers a raw 200 text/plain OK and records the payment in the call's store.</summary>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Fact]
    public async Task HandleAsync_AnswersARawOkAndRecordsThePaymentInTheStore()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);
        var store = new FakePluginStore();

        var reply = await gateway.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm("INV7-1762257600", "1500.00"), store), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal(200, reply.Status);
        Assert.StartsWith("text/plain", reply.ContentType);
        Assert.Equal("OK", System.Text.Encoding.UTF8.GetString(reply.RawBody.Span));
        Assert.Single(store.Values);
    }

    /// <summary>The pre-check call is answered OK for a payable order.</summary>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Fact]
    public async Task HandleAsync_AnswersPreCheckOk()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        var reply = await gateway.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.PreCheckForm("INV7-1762257600", "1500.00"), new FakePluginStore()), CancellationToken.None);

        Assert.Equal("OK", System.Text.Encoding.UTF8.GetString(reply.RawBody.Span));
    }

    /// <summary>A forged confirmation is answered with the refusal text, not OK, and nothing is stored.</summary>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Fact]
    public async Task HandleAsync_RefusesAForgedConfirmationWithoutStoringIt()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);
        var store = new FakePluginStore();

        var reply = await gateway.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm("INV7-1762257600", "1500.00", secretKey: "wrong"), store),
            CancellationToken.None);

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal(200, reply.Status);
        Assert.NotEqual("OK", System.Text.Encoding.UTF8.GetString(reply.RawBody.Span));
        Assert.Empty(store.Values);
    }

    /// <summary>An empty or malformed body is refused rather than throwing.</summary>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Fact]
    public async Task HandleAsync_RefusesAnEmptyBody()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());

        var reply = await gateway.HandleAsync(
            IdramTestData.CallbackCall(new Dictionary<string, string>(), new FakePluginStore()), CancellationToken.None);

        Assert.NotEqual("OK", System.Text.Encoding.UTF8.GetString(reply.RawBody.Span));
    }

    /// <summary>A call from a panel rather than from outside is a 403 problem, never a payment decision.</summary>
    /// <param name="area">The panel the call claims to come from.</param>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Theory]
    [InlineData(PluginArea.Client)]
    [InlineData(PluginArea.Admin)]
    public async Task HandleAsync_RefusesACallThatIsNotACallback(PluginArea area)
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());
        var store = new FakePluginStore();

        var reply = await gateway.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm("INV7-1762257600", "1500.00"), store, area), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Problem, reply.Kind);
        Assert.Equal(403, reply.Status);
        Assert.Empty(store.Values);
    }

    /// <summary>A null call is refused.</summary>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Fact]
    public async Task HandleAsync_RefusesANullCall()
    {
        var gateway = IdramTestData.Gateway(IdramTestData.Book());

        await Assert.ThrowsAsync<ArgumentNullException>(() => gateway.HandleAsync(null!, CancellationToken.None));
    }

    /// <summary>
    /// Two gateways with separate memory over one store behave like a restart or a second host instance: a payment
    /// confirmed through the first is refused a second time through the other, and a retry of the same transaction is OK.
    /// </summary>
    /// <returns>A task that completes when both replies have been checked.</returns>
    [Fact]
    public async Task HandleAsync_ShareConfirmationsBetweenInstancesThroughTheStore()
    {
        var store = new FakePluginStore();
        var first = IdramTestData.Gateway(IdramTestData.Book());
        var second = IdramTestData.Gateway(IdramTestData.Book());
        await first.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm("INV7-1762257600", "1500.00"), store), CancellationToken.None);

        var preCheck = await second.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.PreCheckForm("INV7-1762257600", "1500.00"), store), CancellationToken.None);
        var otherTransaction = await second.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm("INV7-1762257600", "1500.00", transId: "99999"), store),
            CancellationToken.None);
        var retry = await second.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm("INV7-1762257600", "1500.00"), store), CancellationToken.None);

        Assert.NotEqual("OK", System.Text.Encoding.UTF8.GetString(preCheck.RawBody.Span));
        Assert.NotEqual("OK", System.Text.Encoding.UTF8.GetString(otherTransaction.RawBody.Span));
        Assert.Equal("OK", System.Text.Encoding.UTF8.GetString(retry.RawBody.Span));
    }

    /// <summary>The gateway is an endpoints plugin: the host reaches the callbacks through <see cref="IPluginEndpoints"/>.</summary>
    [Fact]
    public void Gateway_ImplementsThePluginEndpointsContract()
    {
        Assert.IsAssignableFrom<IPluginEndpoints>(IdramTestData.Gateway(IdramTestData.Book()));
    }
}
