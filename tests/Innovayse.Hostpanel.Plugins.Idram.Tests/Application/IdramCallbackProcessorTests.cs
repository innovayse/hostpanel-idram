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

    /// <summary>Builds a processor over a book that already holds the standard unpaid order and a fresh store.</summary>
    /// <param name="book">Receives the book so the test can inspect it.</param>
    /// <param name="store">Receives the store the ledger writes to.</param>
    /// <returns>The processor.</returns>
    private static IdramCallbackProcessor Create(out IdramOrderBook book, out FakePluginStore store)
    {
        book = IdramTestData.Book();
        IdramTestData.Register(book, BillNo, AmountMinor);
        store = new FakePluginStore();
        return new IdramCallbackProcessor(
            book, new IdramPaidLedger(store), IdramTestData.RecAccount, IdramTestData.SecretKey);
    }

    /// <summary>Builds a processor over the standard unpaid order when the test needs neither the book nor the store.</summary>
    /// <returns>The processor.</returns>
    private static IdramCallbackProcessor Create()
    {
        return Create(out _, out _);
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
        var processor = Create();

        var result = await Run(processor, IdramTestData.PreCheckForm(BillNo, Amount));

        Assert.Equal(IdramCallbackVerdict.PreCheckAccepted, result.Verdict);
        Assert.Equal("OK", result.ResponseBody);
    }

    /// <summary>
    /// A pre-check for an order this instance never started is accepted, because another instance (or the instance before
    /// a restart) may have started it; the confirmation is still verified by checksum and recorded in the ledger.
    /// </summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task PreCheck_AcceptsAnOrderAnotherInstanceStarted()
    {
        var processor = Create();

        var result = await Run(processor, IdramTestData.PreCheckForm("STARTED-ELSEWHERE", Amount));

        Assert.Equal(IdramCallbackVerdict.PreCheckAccepted, result.Verdict);
    }

    /// <summary>A pre-check whose amount differs from the order is refused, so a payer cannot underpay.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task PreCheck_RefusesADifferentAmount()
    {
        var processor = Create();

        var result = await Run(processor, IdramTestData.PreCheckForm(BillNo, "1.00"));

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
        Assert.NotEqual("OK", result.ResponseBody);
    }

    /// <summary>A pre-check whose amount is not a valid amount is refused, even for an order no instance knows.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task PreCheck_RefusesAnAmountThatIsNotAnAmount()
    {
        var processor = Create();

        var result = await Run(processor, IdramTestData.PreCheckForm("STARTED-ELSEWHERE", "abc"));

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
    }

    /// <summary>A pre-check naming another merchant account is refused.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task PreCheck_RefusesAnotherMerchantAccount()
    {
        var processor = Create();

        var result = await Run(processor, IdramTestData.PreCheckForm(BillNo, Amount, "999"));

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
    }

    /// <summary>A pre-check for an order that is already paid is refused, so it cannot be paid twice.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task PreCheck_RefusesAnAlreadyPaidOrder()
    {
        var processor = Create();
        await Run(processor, IdramTestData.ConfirmationForm(BillNo, Amount));

        var result = await Run(processor, IdramTestData.PreCheckForm(BillNo, Amount));

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
    }

    /// <summary>A pre-check missing a field is refused rather than throwing.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task PreCheck_RefusesAMissingField()
    {
        var processor = Create();
        var form = IdramTestData.PreCheckForm(BillNo, Amount);
        form.Remove(IdramFormFields.Amount);

        Assert.Equal(IdramCallbackVerdict.Rejected, (await Run(processor, form)).Verdict);
    }

    /// <summary>A correctly signed confirmation records the order paid in the store and is answered OK.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Confirmation_AcceptsAValidChecksumAndRecordsThePayment()
    {
        var processor = Create(out var book, out var store);

        var result = await Run(processor, IdramTestData.ConfirmationForm(BillNo, Amount));

        Assert.Equal(IdramCallbackVerdict.PaymentConfirmed, result.Verdict);
        Assert.Equal("OK", result.ResponseBody);
        Assert.Single(store.Values);
        Assert.Equal(IdramOrderState.Paid, IdramTestData.StateOf(book, BillNo));
        Assert.Equal(IdramTestData.TransId, book.Find(BillNo)!.TransactionId);
    }

    /// <summary>The store holds the order number, amount and transaction, and never the payer's account.</summary>
    /// <returns>A task that completes when the stored value has been checked.</returns>
    [Fact]
    public async Task Confirmation_StoresNoPayerAccount()
    {
        var processor = Create(out _, out var store);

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
        var processor = Create(out var book, out var store);

        var result = await Run(processor, IdramTestData.ConfirmationForm(BillNo, Amount, secretKey: "attacker-guess"));

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
        Assert.Equal(IdramOrderState.Registered, IdramTestData.StateOf(book, BillNo));
        Assert.Empty(store.Values);
    }

    /// <summary>Changing the amount after signing breaks the checksum and the confirmation is refused.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Confirmation_RefusesATamperedAmount()
    {
        var processor = Create(out var book, out var store);
        var form = IdramTestData.ConfirmationForm(BillNo, Amount);
        form[IdramFormFields.Amount] = "1.00";

        Assert.Equal(IdramCallbackVerdict.Rejected, (await Run(processor, form)).Verdict);
        Assert.Equal(IdramOrderState.Registered, IdramTestData.StateOf(book, BillNo));
        Assert.Empty(store.Values);
    }

    /// <summary>A validly signed confirmation for a smaller amount than the order asked is still refused.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Confirmation_RefusesAValidlySignedUnderpayment()
    {
        var processor = Create(out var book, out var store);

        var result = await Run(processor, IdramTestData.ConfirmationForm(BillNo, "1.00"));

        Assert.Equal(IdramCallbackVerdict.Rejected, result.Verdict);
        Assert.Equal(IdramOrderState.Registered, IdramTestData.StateOf(book, BillNo));
        Assert.Empty(store.Values);
    }

    /// <summary>
    /// A validly signed confirmation for an order this instance never started is accepted and recorded, because the
    /// order may have been started by another instance; the checksum is what makes it Idram's word.
    /// </summary>
    /// <returns>A task that completes when the record has been checked.</returns>
    [Fact]
    public async Task Confirmation_RecordsAnOrderAnotherInstanceStarted()
    {
        var processor = Create(out var book, out var store);

        var result = await Run(processor, IdramTestData.ConfirmationForm("STARTED-ELSEWHERE", Amount));

        Assert.Equal(IdramCallbackVerdict.PaymentConfirmed, result.Verdict);
        Assert.Single(store.Values);
        Assert.Equal(IdramOrderState.Paid, IdramTestData.StateOf(book, "STARTED-ELSEWHERE"));
    }

    /// <summary>Idram retrying the same confirmation is answered OK again and changes nothing.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Confirmation_IsIdempotentForTheSameTransaction()
    {
        var processor = Create(out _, out var store);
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
        var processor = Create(out var book, out _);
        await Run(processor, IdramTestData.ConfirmationForm(BillNo, Amount));

        var second = await Run(processor, IdramTestData.ConfirmationForm(BillNo, Amount, transId: "99999"));

        Assert.Equal(IdramCallbackVerdict.Rejected, second.Verdict);
        Assert.Equal(IdramTestData.TransId, book.Find(BillNo)!.TransactionId);
    }

    /// <summary>
    /// A payment recorded through one processor is seen by another with an empty book over the same store: the restart
    /// and second-instance case that motivated the ledger.
    /// </summary>
    /// <returns>A task that completes when both answers have been checked.</returns>
    [Fact]
    public async Task Confirmation_IsVisibleToAnInstanceThatHoldsNoMemoryOfTheOrder()
    {
        var first = Create(out _, out var store);
        await Run(first, IdramTestData.ConfirmationForm(BillNo, Amount));
        var restarted = new IdramCallbackProcessor(
            IdramTestData.Book(), new IdramPaidLedger(store), IdramTestData.RecAccount, IdramTestData.SecretKey);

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
        var processor = Create();
        var form = IdramTestData.ConfirmationForm(BillNo, Amount);
        form.Remove(field);

        Assert.Equal(IdramCallbackVerdict.Rejected, (await Run(processor, form)).Verdict);
    }

    /// <summary>A confirmation naming another merchant account is refused even when its checksum is consistent.</summary>
    /// <returns>A task that completes when the answer has been checked.</returns>
    [Fact]
    public async Task Confirmation_RefusesAnotherMerchantAccount()
    {
        var processor = Create();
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
        var processor = Create();
        var form = IdramTestData.ConfirmationForm(BillNo, Amount, secretKey: "x");

        var result = await Run(processor, form);

        Assert.DoesNotContain(IdramTestData.SecretKey, result.Reason);
        Assert.DoesNotContain(form[IdramFormFields.Checksum], result.Reason);
    }
}
