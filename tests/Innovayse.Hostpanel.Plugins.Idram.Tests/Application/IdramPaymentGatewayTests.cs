using Innovayse.Hostpanel.Plugins.Idram.Application;
using Innovayse.Hostpanel.Plugins.Idram.Domain;
using Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Idram.Tests.Support;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Application;

/// <summary>Tests for <see cref="IdramPaymentGateway"/>: the form post session, status mapping and callback handling.</summary>
public class IdramPaymentGatewayTests
{
    /// <summary>The order number of the instruction every test starts.</summary>
    private const string BillNo = "INV7-1762257600";

    /// <summary>Builds a payment instruction for a 1500.00 AMD invoice.</summary>
    /// <param name="language">The ISO 639-1 language, or <see langword="null"/>.</param>
    /// <param name="description">The description.</param>
    /// <param name="payerEmail">The payer's e-mail address, or <see langword="null"/>.</param>
    /// <returns>The instruction.</returns>
    private static PaymentInstruction Instruction(
        string? language = null, string? description = "Invoice #7", string? payerEmail = null)
    {
        return new PaymentInstruction(
            BillNo, 150000, "https://panel.example.com/pay/result", description, language, PayerEmail: payerEmail);
    }

    /// <summary>Reads a field of the form post.</summary>
    /// <param name="form">The form.</param>
    /// <param name="name">The field name.</param>
    /// <returns>The value.</returns>
    private static string Field(PaymentFormPost form, string name)
    {
        return form.Fields.Single(field => field.Key == name).Value;
    }

    /// <summary>Reads the body text of a raw reply.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The text.</returns>
    private static string Body(PluginReply reply)
    {
        return System.Text.Encoding.UTF8.GetString(reply.RawBody.Span);
    }

    /// <summary>The plugin settles in Armenian dram: the currency code is the ISO 4217 numeric 051.</summary>
    [Fact]
    public void CurrencyCode_IsArmenianDram()
    {
        var gateway = IdramTestData.Gateway();

        Assert.Equal("051", gateway.CurrencyCode);
        Assert.Equal(IdramPaymentGateway.ArmenianDram, gateway.CurrencyCode);
    }

    /// <summary>The form carries the five documented fields with the amount in main units, and no e-mail without a payer address.</summary>
    [Fact]
    public void BuildFormPost_CarriesTheDocumentedFields()
    {
        var gateway = IdramTestData.Gateway();

        var form = gateway.BuildFormPost(Instruction());

        Assert.Equal("https://banking.idram.am/Payment/GetPayment", form.Action);
        Assert.Equal(IdramTestData.RecAccount, Field(form, "EDP_REC_ACCOUNT"));
        Assert.Equal("1500.00", Field(form, "EDP_AMOUNT"));
        Assert.Equal(BillNo, Field(form, "EDP_BILL_NO"));
        Assert.Equal("Invoice #7", Field(form, "EDP_DESCRIPTION"));
        Assert.Equal("AM", Field(form, "EDP_LANGUAGE"));
        Assert.Equal(5, form.Fields.Count);
    }

    /// <summary>The secret key never appears in the form.</summary>
    [Fact]
    public void BuildFormPost_NeverContainsTheSecretKey()
    {
        var gateway = IdramTestData.Gateway();

        var form = gateway.BuildFormPost(Instruction());

        Assert.DoesNotContain(form.Fields, field => field.Value.Contains(IdramTestData.SecretKey, StringComparison.Ordinal));
    }

    /// <summary>The payer's address is sent as <c>EDP_EMAIL</c> so Idram can send the receipt.</summary>
    [Fact]
    public void BuildFormPost_SendsThePayerEmail()
    {
        var gateway = IdramTestData.Gateway();

        var form = gateway.BuildFormPost(Instruction(payerEmail: " payer@example.com "));

        Assert.Equal("payer@example.com", Field(form, "EDP_EMAIL"));
    }

    /// <summary>A missing, blank or unusable payer address leaves the field out and never refuses the payment.</summary>
    /// <param name="email">The address the host knows.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("not-an-address")]
    [InlineData("two words@example.com")]
    public void BuildFormPost_LeavesTheEmailOutWhenThereIsNoUsableAddress(string? email)
    {
        var gateway = IdramTestData.Gateway();

        var form = gateway.BuildFormPost(Instruction(payerEmail: email));

        Assert.DoesNotContain(form.Fields, field => field.Key == "EDP_EMAIL");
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
    public void BuildFormPost_ChoosesTheLanguage(string? instructionLanguage, string? configured, string expected)
    {
        var gateway = IdramTestData.Gateway(
            overrides: new Dictionary<string, string?> { [IdramConfigKeys.Language] = configured });

        var form = gateway.BuildFormPost(Instruction(instructionLanguage));

        Assert.Equal(expected, Field(form, "EDP_LANGUAGE"));
    }

    /// <summary>A configured payment URL on an Idram host replaces the default one, so the address stays operator-editable.</summary>
    [Fact]
    public void BuildFormPost_UsesTheConfiguredPaymentUrl()
    {
        var gateway = IdramTestData.Gateway(
            overrides: new Dictionary<string, string?> { [IdramConfigKeys.PaymentUrl] = " https://BANKING.idram.am/Payment/Other " });

        Assert.Equal("https://BANKING.idram.am/Payment/Other", gateway.BuildFormPost(Instruction()).Action);
    }

    /// <summary>A blank payment URL setting means the production address, not an error.</summary>
    [Fact]
    public void BuildFormPost_FallsBackToProductionWhenThePaymentUrlIsBlank()
    {
        var gateway = IdramTestData.Gateway(
            overrides: new Dictionary<string, string?> { [IdramConfigKeys.PaymentUrl] = "  " });

        Assert.Equal(IdramPaymentUrl.Production, gateway.BuildFormPost(Instruction()).Action);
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
        var store = new FakePluginStore();
        var gateway = IdramTestData.Gateway(store, new Dictionary<string, string?> { [IdramConfigKeys.PaymentUrl] = url });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => gateway.CreatePaymentAsync(Instruction(), CancellationToken.None));

        Assert.Contains("PAYMENT_URL", error.Message);
        Assert.DoesNotContain(url, error.Message);
        Assert.Empty(store.Values);
    }

    /// <summary>A blank description falls back to the order number and control characters are stripped.</summary>
    [Fact]
    public void BuildFormPost_CleansTheDescription()
    {
        var gateway = IdramTestData.Gateway();

        Assert.Equal(BillNo, Field(gateway.BuildFormPost(Instruction(description: "  ")), "EDP_DESCRIPTION"));
        Assert.Equal("a b", Field(gateway.BuildFormPost(Instruction(description: "a\nb")), "EDP_DESCRIPTION"));
        Assert.Equal(255, Field(gateway.BuildFormPost(Instruction(description: new string('x', 500))), "EDP_DESCRIPTION").Length);
    }

    /// <summary>A description cut at the limit never splits a surrogate pair, so the text sent is valid UTF-16.</summary>
    [Fact]
    public void BuildFormPost_DoesNotSplitASurrogatePairWhenCutting()
    {
        var gateway = IdramTestData.Gateway();
        var description = new string('x', 254) + "😀" + "tail";

        var sent = Field(gateway.BuildFormPost(Instruction(description: description)), "EDP_DESCRIPTION");

        Assert.Equal(new string('x', 254), sent);
        Assert.False(char.IsHighSurrogate(sent[^1]));
    }

    /// <summary>A missing merchant account is a configuration error that names the setting, not the value.</summary>
    [Fact]
    public void BuildFormPost_ThrowsWhenTheMerchantAccountIsMissing()
    {
        var gateway = IdramTestData.Gateway(
            overrides: new Dictionary<string, string?> { [IdramConfigKeys.RecAccount] = null });

        var error = Assert.Throws<InvalidOperationException>(() => gateway.BuildFormPost(Instruction()));

        Assert.Contains("EDP_REC_ACCOUNT", error.Message);
    }

    /// <summary>An empty or oversized order number and a non-positive amount are refused before anything is sent.</summary>
    [Fact]
    public void BuildFormPost_RefusesInvalidInstructions()
    {
        var gateway = IdramTestData.Gateway();

        Assert.Throws<ArgumentException>(() => gateway.BuildFormPost(Instruction() with { OrderNumber = " " }));
        Assert.Throws<ArgumentException>(() => gateway.BuildFormPost(Instruction() with { OrderNumber = new string('9', 65) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => gateway.BuildFormPost(Instruction() with { AmountMinor = 0 }));
    }

    /// <summary>
    /// Creating a payment returns a form post session whose address is the form's action, keeps the order number as the
    /// gateway id, and records the amount asked for in the store.
    /// </summary>
    /// <returns>A task that completes when the session has been checked.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ReturnsAFormPostSessionAndRecordsTheOrder()
    {
        var store = new FakePluginStore();
        var gateway = IdramTestData.Gateway(store);

        var session = await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        Assert.Equal(BillNo, session.GatewayOrderId);
        Assert.Equal(PaymentSessionKind.FormPost, session.Kind);
        Assert.Equal("https://banking.idram.am/Payment/GetPayment", session.RedirectUrl);
        Assert.Equal(session.RedirectUrl, session.FormPost!.Action);
        Assert.Equal("1500.00", Field(session.FormPost, "EDP_AMOUNT"));
        Assert.Single(store.Values);
    }

    /// <summary>The form post stays within the limits the host holds a session to, with and without the payer address.</summary>
    /// <returns>A task that completes when the session has been checked.</returns>
    [Fact]
    public async Task CreatePaymentAsync_KeepsTheFormWithinTheHostLimits()
    {
        var gateway = IdramTestData.Gateway();

        var session = await gateway.CreatePaymentAsync(
            Instruction(description: new string('x', 500), payerEmail: "payer@example.com"), CancellationToken.None);

        var form = session.FormPost!;
        Assert.True(form.Fields.Count <= PaymentFormPostLimits.MaxFields);
        Assert.True(form.Action.Length <= PaymentFormPostLimits.MaxActionLength);
        Assert.All(form.Fields, field =>
        {
            Assert.InRange(field.Key.Length, 1, PaymentFormPostLimits.MaxNameLength);
            Assert.True(field.Value.Length <= PaymentFormPostLimits.MaxValueLength);
        });
    }

    /// <summary>An order that is already paid cannot be started again, and nothing is written for the attempt.</summary>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RefusesAnOrderThatIsAlreadyPaid()
    {
        var store = new FakePluginStore();
        var gateway = IdramTestData.Gateway(store);
        await gateway.HandleCallbackAsync(IdramTestData.ConfirmationForm(BillNo, "1500.00"), CancellationToken.None);
        var before = store.Values.Count;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => gateway.CreatePaymentAsync(Instruction(), CancellationToken.None));

        Assert.Equal(before, store.Values.Count);
    }

    /// <summary>An order that is not known, or known but unpaid, reads Pending, never Declined.</summary>
    /// <returns>A task that completes when both statuses have been checked.</returns>
    [Fact]
    public async Task GetStatusAsync_IsPendingUntilPaid()
    {
        var gateway = IdramTestData.Gateway();

        var unknown = await gateway.GetStatusAsync(BillNo, CancellationToken.None);
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);
        var registered = await gateway.GetStatusAsync(BillNo, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, unknown.State);
        Assert.Equal(IdramRawStatus.Unknown, unknown.RawStatus);
        Assert.Equal(GatewayPaymentState.Pending, registered.State);
        Assert.Equal(IdramRawStatus.Registered, registered.RawStatus);
        Assert.Null(registered.TransactionId);
    }

    /// <summary>After a verified confirmation the status is Paid with Idram's transaction id, amount and currency.</summary>
    /// <returns>A task that completes when the status has been checked.</returns>
    [Fact]
    public async Task GetStatusAsync_IsPaidAfterAVerifiedConfirmation()
    {
        var gateway = IdramTestData.Gateway();
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);
        await gateway.HandleCallbackAsync(IdramTestData.ConfirmationForm(BillNo, "1500.00"), CancellationToken.None);

        var status = await gateway.GetStatusAsync(BillNo, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(IdramRawStatus.Paid, status.RawStatus);
        Assert.Equal(IdramTestData.TransId, status.TransactionId);
        Assert.Equal(150000, status.AmountMinor);
        Assert.Equal("051", status.Currency);
    }

    /// <summary>
    /// A payment started and confirmed through one instance reads Paid through another over the same store, which is
    /// what a restart or a second host instance is: no memory is shared, only the store.
    /// </summary>
    /// <returns>A task that completes when the status has been checked.</returns>
    [Fact]
    public async Task GetStatusAsync_IsPaidOnAnotherInstanceOverTheSameStore()
    {
        var store = new FakePluginStore();
        var first = IdramTestData.Gateway(store);
        var second = IdramTestData.Gateway(store);
        await first.CreatePaymentAsync(Instruction(), CancellationToken.None);
        await first.HandleCallbackAsync(IdramTestData.ConfirmationForm(BillNo, "1500.00"), CancellationToken.None);

        var status = await second.GetStatusAsync(BillNo, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(IdramTestData.TransId, status.TransactionId);
    }

    /// <summary>A payment started on one instance is still pending, with its amount known, on another one.</summary>
    /// <returns>A task that completes when the status has been checked.</returns>
    [Fact]
    public async Task GetStatusAsync_SeesAStartedPaymentOnAnotherInstance()
    {
        var store = new FakePluginStore();
        await IdramTestData.Gateway(store).CreatePaymentAsync(Instruction(), CancellationToken.None);

        var status = await IdramTestData.Gateway(store).GetStatusAsync(BillNo, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Equal(IdramRawStatus.Registered, status.RawStatus);
    }

    /// <summary>The whole callback sequence works through the gateway: pre-check OK, then confirmation OK.</summary>
    /// <returns>A task that completes when both answers have been checked.</returns>
    [Fact]
    public async Task HandleCallback_AnswersPreCheckThenConfirmation()
    {
        var gateway = IdramTestData.Gateway();
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        var preCheck = await gateway.HandleCallbackAsync(IdramTestData.PreCheckForm(BillNo, "1500.00"), CancellationToken.None);
        var confirmation = await gateway.HandleCallbackAsync(IdramTestData.ConfirmationForm(BillNo, "1500.00"), CancellationToken.None);

        Assert.Equal("OK", preCheck.ResponseBody);
        Assert.Equal("OK", confirmation.ResponseBody);
    }

    /// <summary>A forged confirmation through the gateway leaves the payment pending.</summary>
    /// <returns>A task that completes when the status has been checked.</returns>
    [Fact]
    public async Task HandleCallback_KeepsThePaymentPendingOnAForgedChecksum()
    {
        var gateway = IdramTestData.Gateway();
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        var result = await gateway.HandleCallbackAsync(IdramTestData.ConfirmationForm(BillNo, "1500.00", secretKey: "wrong"), CancellationToken.None);
        var status = await gateway.GetStatusAsync(BillNo, CancellationToken.None);

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
        Assert.Equal(GatewayPaymentState.Pending, status.State);
    }

    /// <summary>
    /// The amount asked for survives a restart: a signed underpayment is refused by an instance that did not start the
    /// order, because the expected amount is in the store and not in memory.
    /// </summary>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Fact]
    public async Task HandleCallback_ComparesTheAmountOnAnInstanceThatDidNotStartTheOrder()
    {
        var store = new FakePluginStore();
        await IdramTestData.Gateway(store).CreatePaymentAsync(Instruction(), CancellationToken.None);
        var other = IdramTestData.Gateway(store);

        var preCheck = await other.HandleCallbackAsync(IdramTestData.PreCheckForm(BillNo, "1.00"), CancellationToken.None);
        var confirmation = await other.HandleCallbackAsync(IdramTestData.ConfirmationForm(BillNo, "1.00"), CancellationToken.None);

        Assert.Equal(IdramCallbackVerdict.Rejected, preCheck.Verdict);
        Assert.Equal(IdramCallbackVerdict.Rejected, confirmation.Verdict);
    }

    /// <summary>Without the secret key the plugin refuses every callback instead of skipping verification.</summary>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Fact]
    public async Task HandleCallback_RefusesEverythingWhenTheSecretKeyIsMissing()
    {
        var gateway = IdramTestData.Gateway(
            overrides: new Dictionary<string, string?> { [IdramConfigKeys.SecretKey] = null });
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        var result = await gateway.HandleCallbackAsync(IdramTestData.ConfirmationForm(BillNo, "1500.00"), CancellationToken.None);
        var status = await gateway.GetStatusAsync(BillNo, CancellationToken.None);

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
        Assert.Equal(GatewayPaymentState.Pending, status.State);
    }

    /// <summary>The refund overload the host calls says the same thing: no refund call exists, and the refund id changes nothing.</summary>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Fact]
    public async Task RefundAsync_WithInstruction_IsNotSupported()
    {
        IPaymentPlugin gateway = IdramTestData.Gateway();

        var error = await Assert.ThrowsAsync<NotSupportedException>(
            () => gateway.RefundAsync(new RefundInstruction(BillNo, 100, "refund-1", AlreadyRefundedMinor: 0), CancellationToken.None));

        Assert.Contains("no refund", error.Message);
        await Assert.ThrowsAsync<ArgumentNullException>(() => gateway.RefundAsync(null!, CancellationToken.None));
    }

    /// <summary>The confirmation call answers a raw 200 text/plain OK and records the payment in the store.</summary>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Fact]
    public async Task HandleAsync_AnswersARawOkAndRecordsThePaymentInTheStore()
    {
        var store = new FakePluginStore();
        var gateway = IdramTestData.Gateway(store);
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        var reply = await gateway.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm(BillNo, "1500.00"), store), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal(200, reply.Status);
        Assert.StartsWith("text/plain", reply.ContentType);
        Assert.Equal("OK", Body(reply));
        Assert.Single(store.Values);
    }

    /// <summary>The pre-check call is answered OK for a payable order.</summary>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Fact]
    public async Task HandleAsync_AnswersPreCheckOk()
    {
        var store = new FakePluginStore();
        var gateway = IdramTestData.Gateway(store);
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        var reply = await gateway.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.PreCheckForm(BillNo, "1500.00"), store), CancellationToken.None);

        Assert.Equal("OK", Body(reply));
    }

    /// <summary>A confirmation asks a payment-capable host to read the order, once, by its order number.</summary>
    /// <returns>A task that completes when the request has been checked.</returns>
    [Fact]
    public async Task HandleAsync_ConfirmationRequestsAnOrderRead()
    {
        var store = new FakePluginStore();
        var host = new RecordingPaymentHostApi();
        var gateway = IdramTestData.Gateway(store);
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        var reply = await gateway.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm(BillNo, "1500.00"), store, host: host), CancellationToken.None);

        Assert.Equal("OK", Body(reply));
        Assert.Equal(new[] { BillNo }, host.Requests);
    }

    /// <summary>A repeated confirmation asks again, so a request that failed the first time is retried with Idram's retry.</summary>
    /// <returns>A task that completes when the requests have been checked.</returns>
    [Fact]
    public async Task HandleAsync_RepeatedConfirmationRequestsTheReadAgain()
    {
        var store = new FakePluginStore();
        var host = new RecordingPaymentHostApi();
        var gateway = IdramTestData.Gateway(store);
        var call = IdramTestData.CallbackCall(IdramTestData.ConfirmationForm(BillNo, "1500.00"), store, host: host);

        await gateway.HandleAsync(call, CancellationToken.None);
        var retry = await gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal("OK", Body(retry));
        Assert.Equal(new[] { BillNo, BillNo }, host.Requests);
    }

    /// <summary>A pre-check is not a payment, so the host is not asked to read anything.</summary>
    /// <returns>A task that completes when the request list has been checked.</returns>
    [Fact]
    public async Task HandleAsync_PreCheckDoesNotRequestAnOrderRead()
    {
        var store = new FakePluginStore();
        var host = new RecordingPaymentHostApi();
        var gateway = IdramTestData.Gateway(store);
        await gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        await gateway.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.PreCheckForm(BillNo, "1500.00"), store, host: host), CancellationToken.None);

        Assert.Empty(host.Requests);
    }

    /// <summary>A refused confirmation is not a payment, so the host is not asked to read anything.</summary>
    /// <returns>A task that completes when the request list has been checked.</returns>
    [Fact]
    public async Task HandleAsync_RefusedConfirmationDoesNotRequestAnOrderRead()
    {
        var store = new FakePluginStore();
        var host = new RecordingPaymentHostApi();
        var gateway = IdramTestData.Gateway(store);

        var reply = await gateway.HandleAsync(
            IdramTestData.CallbackCall(
                IdramTestData.ConfirmationForm(BillNo, "1500.00", secretKey: "forged-key"), store, host: host),
            CancellationToken.None);

        Assert.NotEqual("OK", Body(reply));
        Assert.Empty(host.Requests);
    }

    /// <summary>A host without the payment capability gets the same answer as before.</summary>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Fact]
    public async Task HandleAsync_HostWithoutThePaymentCapability_StillAnswersOk()
    {
        var store = new FakePluginStore();
        var gateway = IdramTestData.Gateway(store);

        var reply = await gateway.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm(BillNo, "1500.00"), store, host: new UnusedHostApi()),
            CancellationToken.None);

        Assert.Equal("OK", Body(reply));
    }

    /// <summary>A failing order read request never changes the OK Idram needs: the payment is already recorded.</summary>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Fact]
    public async Task HandleAsync_FailingOrderReadRequest_StillAnswersOk()
    {
        var store = new FakePluginStore();
        var host = new RecordingPaymentHostApi { Failure = new InvalidOperationException("host unavailable") };
        var gateway = IdramTestData.Gateway(store);

        var reply = await gateway.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm(BillNo, "1500.00"), store, host: host), CancellationToken.None);

        Assert.Equal("OK", Body(reply));
        Assert.Single(host.Requests);
        Assert.Equal(GatewayPaymentState.Paid, (await gateway.GetStatusAsync(BillNo, CancellationToken.None)).State);
    }

    /// <summary>A forged confirmation is answered with the refusal text, not OK, and no payment is recorded.</summary>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Fact]
    public async Task HandleAsync_RefusesAForgedConfirmationWithoutRecordingIt()
    {
        var store = new FakePluginStore();
        var gateway = IdramTestData.Gateway(store);

        var reply = await gateway.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm(BillNo, "1500.00", secretKey: "wrong"), store),
            CancellationToken.None);
        var status = await gateway.GetStatusAsync(BillNo, CancellationToken.None);

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal(200, reply.Status);
        Assert.NotEqual("OK", Body(reply));
        Assert.Empty(store.Values);
        Assert.Equal(GatewayPaymentState.Pending, status.State);
    }

    /// <summary>An empty or malformed body is refused rather than throwing.</summary>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Fact]
    public async Task HandleAsync_RefusesAnEmptyBody()
    {
        var store = new FakePluginStore();
        var gateway = IdramTestData.Gateway(store);

        var reply = await gateway.HandleAsync(
            IdramTestData.CallbackCall(new Dictionary<string, string>(), store), CancellationToken.None);

        Assert.NotEqual("OK", Body(reply));
    }

    /// <summary>A call from a panel rather than from outside is a 403 problem, never a payment decision.</summary>
    /// <param name="area">The panel the call claims to come from.</param>
    /// <returns>A task that completes when the reply has been checked.</returns>
    [Theory]
    [InlineData(PluginArea.Client)]
    [InlineData(PluginArea.Admin)]
    public async Task HandleAsync_RefusesACallThatIsNotACallback(PluginArea area)
    {
        var store = new FakePluginStore();
        var gateway = IdramTestData.Gateway(store);

        var reply = await gateway.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm(BillNo, "1500.00"), store, area), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Problem, reply.Kind);
        Assert.Equal(403, reply.Status);
        Assert.Empty(store.Values);
    }

    /// <summary>A null call is refused.</summary>
    /// <returns>A task that completes when the refusal has been checked.</returns>
    [Fact]
    public async Task HandleAsync_RefusesANullCall()
    {
        var gateway = IdramTestData.Gateway();

        await Assert.ThrowsAsync<ArgumentNullException>(() => gateway.HandleAsync(null!, CancellationToken.None));
    }

    /// <summary>
    /// Two gateways over one store behave like a restart or a second host instance: a payment confirmed through the
    /// first is refused a second time through the other, and a retry of the same transaction is OK.
    /// </summary>
    /// <returns>A task that completes when the replies have been checked.</returns>
    [Fact]
    public async Task HandleAsync_ShareConfirmationsBetweenInstancesThroughTheStore()
    {
        var store = new FakePluginStore();
        var first = IdramTestData.Gateway(store);
        var second = IdramTestData.Gateway(store);
        await first.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm(BillNo, "1500.00"), store), CancellationToken.None);

        var preCheck = await second.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.PreCheckForm(BillNo, "1500.00"), store), CancellationToken.None);
        var otherTransaction = await second.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm(BillNo, "1500.00", transId: "99999"), store),
            CancellationToken.None);
        var retry = await second.HandleAsync(
            IdramTestData.CallbackCall(IdramTestData.ConfirmationForm(BillNo, "1500.00"), store), CancellationToken.None);

        Assert.NotEqual("OK", Body(preCheck));
        Assert.NotEqual("OK", Body(otherTransaction));
        Assert.Equal("OK", Body(retry));
    }

    /// <summary>The gateway is an endpoints plugin: the host reaches the callbacks through <see cref="IPluginEndpoints"/>.</summary>
    [Fact]
    public void Gateway_ImplementsThePluginEndpointsContract()
    {
        Assert.IsAssignableFrom<IPluginEndpoints>(IdramTestData.Gateway());
    }

    /// <summary>A gateway built without a store is refused, so the activator cannot hand it a missing one silently.</summary>
    [Fact]
    public void Constructor_RefusesANullStore()
    {
        Assert.Throws<ArgumentNullException>(
            () => new IdramPaymentGateway(
                IdramTestData.Config(), Microsoft.Extensions.Logging.Abstractions.NullLogger<IdramPaymentGateway>.Instance, null!));
    }
}
