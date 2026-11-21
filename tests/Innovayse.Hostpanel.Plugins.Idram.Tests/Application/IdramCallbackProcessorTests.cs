using Innovayse.Hostpanel.Plugins.Idram.Application;
using Innovayse.Hostpanel.Plugins.Idram.Domain;
using Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Storage;
using Innovayse.Hostpanel.Plugins.Idram.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Application;

/// <summary>Tests for <see cref="IdramCallbackProcessor"/>: the pre-check and the checksum-verified confirmation.</summary>
public class IdramCallbackProcessorTests
{
    /// <summary>The order number used by most tests.</summary>
    private const string BillNo = "INV7-1762257600";

    /// <summary>The amount, in luma, the order asks for: 1500.00 AMD.</summary>
    private const long AmountMinor = 150000;

    /// <summary>The amount text matching <see cref="AmountMinor"/>.</summary>
    private const string Amount = "1500.00";

    /// <summary>Builds a processor over a store that already holds the standard unpaid order.</summary>
    /// <param name="store">The store the book and the ledger write to; a fresh one when <see langword="null"/>.</param>
    /// <returns>The processor.</returns>
    private static async Task<IdramCallbackProcessor> CreateAsync(FakePluginStore? store = null)
    {
        store ??= new FakePluginStore();
        var book = new IdramOrderBook(store);
        await book.RegisterAsync(BillNo, AmountMinor, CancellationToken.None);
        return new IdramCallbackProcessor(
            book, new IdramPaidLedger(store), IdramTestData.RecAccount, IdramTestData.SecretKey);
    }

    /// <summary>Runs one callback to completion.</summary>
    /// <param name="processor">The processor.</param>
    /// <param name="form">The fields.</param>
    /// <returns>The result.</returns>
    private static Task<IdramCallbackResult> Run(IdramCallbackProcessor processor, IReadOnlyDictionary<string, string> form)
    {
        return processor.ProcessAsync(form, CancellationToken.None);
    }

    /// <summary>A pre-check for an unpaid order with the right amount is answered OK.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task PreCheck_AcceptsAnUnpaidOrderWithTheRightAmount()
    {
        var processor = await CreateAsync();

        var result = await Run(processor, IdramTestData.PreCheckForm(BillNo, Amount));

        Assert.Equal(IdramCallbackVerdict.PreCheckAccepted, result.Verdict);
        Assert.Null(result.BillNo);
        Assert.Equal("OK", result.ResponseBody);
    }

    /// <summary>
    /// A pre-check for an order the plugin holds no record of is accepted, because the record may have expired or the order
    /// may predate the records; the confirmation is still verified by checksum and recorded in the ledger.
    /// </summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task PreCheck_AcceptsAnOrderWithNoRecord()
    {
        var processor = await CreateAsync();

        var result = await Run(processor, IdramTestData.PreCheckForm("STARTED-ELSEWHERE", Amount));

        Assert.Equal(IdramCallbackVerdict.PreCheckAccepted, result.Verdict);
    }

    /// <summary>A pre-check whose amount differs from the order is refused, so a payer cannot underpay.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task PreCheck_RefusesADifferentAmount()
    {
        var processor = await CreateAsync();

        var result = await Run(processor, IdramTestData.PreCheckForm(BillNo, "1.00"));

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
        Assert.NotEqual("OK", result.ResponseBody);
    }

    /// <summary>A pre-check whose amount is not a valid amount is refused, even for an order with no record.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task PreCheck_RefusesAnAmountThatIsNotAnAmount()
    {
        var processor = await CreateAsync();

        var result = await Run(processor, IdramTestData.PreCheckForm("STARTED-ELSEWHERE", "abc"));

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
    }

    /// <summary>A pre-check naming another merchant account is refused.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task PreCheck_RefusesAnotherMerchantAccount()
    {
        var processor = await CreateAsync();

        var result = await Run(processor, IdramTestData.PreCheckForm(BillNo, Amount, "999"));

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
    }

    /// <summary>A pre-check for an order that is already paid is refused, so it cannot be paid twice.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task PreCheck_RefusesAnAlreadyPaidOrder()
    {
        var processor = await CreateAsync();
        await Run(processor, IdramTestData.ConfirmationForm(BillNo, Amount));

        var result = await Run(processor, IdramTestData.PreCheckForm(BillNo, Amount));

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
    }

    /// <summary>A pre-check missing a field is refused rather than throwing.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task PreCheck_RefusesAMissingField()
    {
        var processor = await CreateAsync();
        var form = IdramTestData.PreCheckForm(BillNo, Amount);
        form.Remove(IdramFormFields.Amount);

        Assert.Equal(IdramCallbackVerdict.Rejected, (await Run(processor, form)).Verdict);
    }

    /// <summary>A correctly signed confirmation records the order paid in the store and is answered OK.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Confirmation_AcceptsAValidChecksumAndRecordsThePayment()
    {
        var store = new FakePluginStore();
        var processor = await CreateAsync(store);

        var result = await Run(processor, IdramTestData.ConfirmationForm(BillNo, Amount));

        Assert.Equal(IdramCallbackVerdict.PaymentConfirmed, result.Verdict);
        Assert.Equal(BillNo, result.BillNo);
        Assert.Equal("OK", result.ResponseBody);
        // One key: the paid record replaced the order record.
        Assert.Single(store.Values);
        Assert.Equal(IdramTestData.TransId, (await new IdramPaidLedger(store).FindAsync(BillNo, CancellationToken.None))!.TransactionId);
        Assert.Null(await new IdramOrderBook(store).FindAsync(BillNo, CancellationToken.None));
    }

    /// <summary>The store holds the order number, amount and transaction, and never the payer's account.</summary>
    /// <returns>A task that completes when the stored value has been checked.</returns>
    [Fact]
    public async Task Confirmation_StoresNoPayerAccount()
    {
        var store = new FakePluginStore();
        var processor = await CreateAsync(store);

        await Run(processor, IdramTestData.ConfirmationForm(BillNo, Amount));

        var stored = Assert.Single(store.Values).Value;
        Assert.Contains(IdramTestData.TransId, stored);
        Assert.DoesNotContain(IdramTestData.PayerAccount, stored);
        Assert.DoesNotContain(IdramTestData.SecretKey, stored);
    }

    /// <summary>A checksum made with another secret key is refused and nothing is recorded.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Confirmation_RefusesAForgedChecksum()
    {
        var store = new FakePluginStore();
        var processor = await CreateAsync(store);

        var result = await Run(processor, IdramTestData.ConfirmationForm(BillNo, Amount, secretKey: "attacker-guess"));

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
        Assert.Null(await new IdramPaidLedger(store).FindAsync(BillNo, CancellationToken.None));
        Assert.NotNull(await new IdramOrderBook(store).FindAsync(BillNo, CancellationToken.None));
    }

    /// <summary>Changing the amount after signing breaks the checksum and the confirmation is refused.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Confirmation_RefusesATamperedAmount()
    {
        var store = new FakePluginStore();
        var processor = await CreateAsync(store);
        var form = IdramTestData.ConfirmationForm(BillNo, Amount);
        form[IdramFormFields.Amount] = "1.00";

        Assert.Equal(IdramCallbackVerdict.Rejected, (await Run(processor, form)).Verdict);
        Assert.Null(await new IdramPaidLedger(store).FindAsync(BillNo, CancellationToken.None));
        Assert.NotNull(await new IdramOrderBook(store).FindAsync(BillNo, CancellationToken.None));
    }

    /// <summary>A validly signed confirmation for a smaller amount than the order asked is still refused.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Confirmation_RefusesAValidlySignedUnderpayment()
    {
        var store = new FakePluginStore();
        var processor = await CreateAsync(store);

        var result = await Run(processor, IdramTestData.ConfirmationForm(BillNo, "1.00"));

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
        Assert.Null(await new IdramPaidLedger(store).FindAsync(BillNo, CancellationToken.None));
        Assert.NotNull(await new IdramOrderBook(store).FindAsync(BillNo, CancellationToken.None));
    }

    /// <summary>
    /// A validly signed confirmation for an order the plugin holds no record of is accepted and recorded, because the record
    /// may have expired; the checksum is what makes it Idram's word.
    /// </summary>
    /// <returns>A task that completes when the record has been checked.</returns>
    [Fact]
    public async Task Confirmation_RecordsAnOrderWithNoRecord()
    {
        var store = new FakePluginStore();
        var processor = await CreateAsync(store);

        var result = await Run(processor, IdramTestData.ConfirmationForm("STARTED-ELSEWHERE", Amount));

        Assert.Equal(IdramCallbackVerdict.PaymentConfirmed, result.Verdict);
        Assert.NotNull(await new IdramPaidLedger(store).FindAsync("STARTED-ELSEWHERE", CancellationToken.None));
    }

    /// <summary>Idram retrying the same confirmation is answered OK again and changes nothing.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Confirmation_IsIdempotentForTheSameTransaction()
    {
        var store = new FakePluginStore();
        var processor = await CreateAsync(store);
        await Run(processor, IdramTestData.ConfirmationForm(BillNo, Amount));
        var before = store.Values.Single().Value;

        var retry = await Run(processor, IdramTestData.ConfirmationForm(BillNo, Amount));

        Assert.Equal(IdramCallbackVerdict.PaymentConfirmed, retry.Verdict);
        Assert.Equal(before, store.Values.Single().Value);
    }

    /// <summary>A second, different transaction for an already paid order is refused.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Confirmation_RefusesADifferentTransactionForAPaidOrder()
    {
        var store = new FakePluginStore();
        var processor = await CreateAsync(store);
        await Run(processor, IdramTestData.ConfirmationForm(BillNo, Amount));

        var second = await Run(processor, IdramTestData.ConfirmationForm(BillNo, Amount, transId: "99999"));

        Assert.Equal(IdramCallbackVerdict.Rejected, second.Verdict);
        Assert.Equal(IdramTestData.TransId, (await new IdramPaidLedger(store).FindAsync(BillNo, CancellationToken.None))!.TransactionId);
    }

    /// <summary>
    /// A payment recorded through one processor is seen by another with an empty order book over the same ledger store: the restart
    /// and second-instance case that motivated the ledger.
    /// </summary>
    /// <returns>A task that completes when both answers have been checked.</returns>
    [Fact]
    public async Task Confirmation_IsVisibleToAnInstanceThatHoldsNoMemoryOfTheOrder()
    {
        var store = new FakePluginStore();
        var first = await CreateAsync(store);
        await Run(first, IdramTestData.ConfirmationForm(BillNo, Amount));
        var restarted = new IdramCallbackProcessor(
            new IdramOrderBook(new FakePluginStore()), new IdramPaidLedger(store), IdramTestData.RecAccount, IdramTestData.SecretKey);

        var preCheck = await Run(restarted, IdramTestData.PreCheckForm(BillNo, Amount));
        var otherTransaction = await Run(restarted, IdramTestData.ConfirmationForm(BillNo, Amount, transId: "99999"));
        var retry = await Run(restarted, IdramTestData.ConfirmationForm(BillNo, Amount));

        Assert.Equal(IdramCallbackVerdict.Rejected, preCheck.Verdict);
        Assert.Equal(IdramCallbackVerdict.Rejected, otherTransaction.Verdict);
        Assert.Equal(IdramCallbackVerdict.PaymentConfirmed, retry.Verdict);
    }

    /// <summary>Each required confirmation field is needed; dropping any one is refused.</summary>
    /// <param name="field">The field to drop.</param>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Theory]
    [InlineData(IdramFormFields.RecAccount)]
    [InlineData(IdramFormFields.Amount)]
    [InlineData(IdramFormFields.BillNo)]
    [InlineData(IdramFormFields.PayerAccount)]
    [InlineData(IdramFormFields.TransId)]
    [InlineData(IdramFormFields.TransDate)]
    [InlineData(IdramFormFields.Checksum)]
    public async Task Confirmation_RefusesAMissingField(string field)
    {
        var processor = await CreateAsync();
        var form = IdramTestData.ConfirmationForm(BillNo, Amount);
        form.Remove(field);

        Assert.Equal(IdramCallbackVerdict.Rejected, (await Run(processor, form)).Verdict);
    }

    /// <summary>A confirmation naming another merchant account is refused even when its checksum is consistent.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Confirmation_RefusesAnotherMerchantAccount()
    {
        var processor = await CreateAsync();
        var digest = IdramChecksum.Compute("999", Amount, IdramTestData.SecretKey, BillNo,
            IdramTestData.PayerAccount, IdramTestData.TransId, IdramTestData.TransDate);
        var form = IdramTestData.ConfirmationForm(BillNo, Amount);
        form[IdramFormFields.RecAccount] = "999";
        form[IdramFormFields.Checksum] = Convert.ToHexString(digest);

        Assert.Equal(IdramCallbackVerdict.Rejected, (await Run(processor, form)).Verdict);
    }

    /// <summary>A rejection reason never contains the secret key or the received checksum.</summary>
    /// <returns>A task that completes when the reason has been checked.</returns>
    [Fact]
    public async Task Rejection_ReasonDoesNotLeakSecrets()
    {
        var processor = await CreateAsync();
        var form = IdramTestData.ConfirmationForm(BillNo, Amount, secretKey: "x");

        var result = await Run(processor, form);

        Assert.DoesNotContain(IdramTestData.SecretKey, result.Reason);
        Assert.DoesNotContain(form[IdramFormFields.Checksum], result.Reason);
    }
}
