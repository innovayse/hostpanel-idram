using Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Storage;
using Innovayse.Hostpanel.Plugins.Idram.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Infrastructure.Storage;

/// <summary>Tests for <see cref="IdramPaidLedger"/> over a fake host data store.</summary>
public class IdramPaidLedgerTests
{
    /// <summary>An order nobody confirmed is not found.</summary>
    /// <returns>A task that completes when the lookup has been checked.</returns>
    [Fact]
    public async Task FindAsync_ReturnsNothingForAnUnknownOrder()
    {
        var ledger = new IdramPaidLedger(new FakePluginStore());

        Assert.Null(await ledger.FindAsync("A", CancellationToken.None));
    }

    /// <summary>A recorded confirmation is found again with its amount and transaction.</summary>
    /// <returns>A task that completes when the lookup has been checked.</returns>
    [Fact]
    public async Task TryRecordPaidAsync_RecordsTheConfirmation()
    {
        var ledger = new IdramPaidLedger(new FakePluginStore());

        Assert.True(await ledger.TryRecordPaidAsync("A", 100, "t1", CancellationToken.None));

        var record = await ledger.FindAsync("A", CancellationToken.None);
        Assert.Equal("A", record!.BillNo);
        Assert.Equal(100, record.AmountMinor);
        Assert.Equal("t1", record.TransactionId);
    }

    /// <summary>The same transaction and amount confirm again; another transaction or amount does not.</summary>
    /// <returns>A task that completes when the answers have been checked.</returns>
    [Fact]
    public async Task TryRecordPaidAsync_IsIdempotentOnlyForTheSameTransactionAndAmount()
    {
        var ledger = new IdramPaidLedger(new FakePluginStore());
        await ledger.TryRecordPaidAsync("A", 100, "t1", CancellationToken.None);

        Assert.True(await ledger.TryRecordPaidAsync("A", 100, "t1", CancellationToken.None));
        Assert.False(await ledger.TryRecordPaidAsync("A", 100, "t2", CancellationToken.None));
        Assert.False(await ledger.TryRecordPaidAsync("A", 99, "t1", CancellationToken.None));
        Assert.Equal("t1", (await ledger.FindAsync("A", CancellationToken.None))!.TransactionId);
    }

    /// <summary>Two ledgers over one store see each other's records, which is what survives a restart.</summary>
    /// <returns>A task that completes when the lookup has been checked.</returns>
    [Fact]
    public async Task FindAsync_SeesARecordWrittenByAnotherLedgerOverTheSameStore()
    {
        var store = new FakePluginStore();
        await new IdramPaidLedger(store).TryRecordPaidAsync("A", 100, "t1", CancellationToken.None);

        Assert.NotNull(await new IdramPaidLedger(store).FindAsync("A", CancellationToken.None));
    }

    /// <summary>
    /// Whatever the order number holds, the key is within the store's rules (the fake applies the real key rule), and two
    /// numbers never share a key.
    /// </summary>
    /// <param name="billNo">An order number with characters a store key does not allow.</param>
    /// <returns>A task that completes when the records have been checked.</returns>
    [Theory]
    [InlineData("INV 7/2026 #1")]
    [InlineData("Ö-ordér")]
    [InlineData("a:b;c,d")]
    public async Task TryRecordPaidAsync_ProducesAValidKeyForAnyOrderNumber(string billNo)
    {
        var store = new FakePluginStore();
        var ledger = new IdramPaidLedger(store);

        Assert.True(await ledger.TryRecordPaidAsync(billNo, 100, "t1", CancellationToken.None));
        Assert.True(await ledger.TryRecordPaidAsync(billNo + "x", 100, "t1", CancellationToken.None));

        Assert.Equal(2, store.Values.Count);
        Assert.NotNull(await ledger.FindAsync(billNo, CancellationToken.None));
    }

    /// <summary>A stored value that is not a record this plugin wrote is never read as a confirmation.</summary>
    /// <returns>A task that completes when the answers have been checked.</returns>
    [Fact]
    public async Task TryRecordPaidAsync_DoesNotAcceptAnUnreadableStoredValue()
    {
        var store = new FakePluginStore();
        var ledger = new IdramPaidLedger(store);
        await ledger.TryRecordPaidAsync("A", 100, "t1", CancellationToken.None);
        var key = store.Values.Keys.Single();
        await store.SetAsync(key, "not json", CancellationToken.None);

        Assert.Null(await ledger.FindAsync("A", CancellationToken.None));
        Assert.False(await ledger.TryRecordPaidAsync("A", 100, "t1", CancellationToken.None));
    }

    /// <summary>A store with the conditional write records the order with it, and the answers stay the same.</summary>
    /// <returns>A task that completes when the answers have been checked.</returns>
    [Fact]
    public async Task TryRecordPaidAsync_UsesTheConditionalWriteWhenTheStoreHasIt()
    {
        var store = new FakeAdvancedPluginStore();
        var ledger = new IdramPaidLedger(store);

        Assert.True(await ledger.TryRecordPaidAsync("A", 100, "t1", CancellationToken.None));
        Assert.True(await ledger.TryRecordPaidAsync("A", 100, "t1", CancellationToken.None));
        Assert.False(await ledger.TryRecordPaidAsync("A", 100, "t2", CancellationToken.None));

        Assert.Equal(3, store.ConditionalWrites);
        Assert.Equal("t1", (await ledger.FindAsync("A", CancellationToken.None))!.TransactionId);
    }

    /// <summary>Two different transactions for one order at the same time: exactly one of them is recorded.</summary>
    /// <returns>A task that completes when the answers have been checked.</returns>
    [Fact]
    public async Task TryRecordPaidAsync_RecordsExactlyOneOfTwoConcurrentTransactions()
    {
        var store = new FakeAdvancedPluginStore();

        var results = await Task.WhenAll(
            new IdramPaidLedger(store).TryRecordPaidAsync("A", 100, "t1", CancellationToken.None),
            new IdramPaidLedger(store).TryRecordPaidAsync("A", 100, "t2", CancellationToken.None));

        Assert.Single(results, recorded => recorded);
    }

    /// <summary>The ledger needs a store.</summary>
    [Fact]
    public void Constructor_RefusesANullStore()
    {
        Assert.Throws<ArgumentNullException>(() => new IdramPaidLedger(null!));
    }
}
