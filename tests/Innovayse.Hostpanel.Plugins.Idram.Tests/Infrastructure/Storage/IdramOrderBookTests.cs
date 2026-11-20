using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Storage;
using Innovayse.Hostpanel.Plugins.Idram.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Infrastructure.Storage;

/// <summary>Tests for <see cref="IdramOrderBook"/> over a fake host data store.</summary>
public class IdramOrderBookTests
{
    /// <summary>An order nobody started is not found.</summary>
    /// <returns>A task that completes when the lookup has been checked.</returns>
    [Fact]
    public async Task FindAsync_ReturnsNothingForAnUnknownOrder()
    {
        var book = new IdramOrderBook(new FakePluginStore());

        Assert.Null(await book.FindAsync("A", CancellationToken.None));
    }

    /// <summary>A registered order is found again with the amount that was asked.</summary>
    /// <returns>A task that completes when the lookup has been checked.</returns>
    [Fact]
    public async Task RegisterAsync_RecordsTheAmountAsked()
    {
        var book = new IdramOrderBook(new FakePluginStore());

        await book.RegisterAsync("A", 100, CancellationToken.None);

        var record = await book.FindAsync("A", CancellationToken.None);
        Assert.Equal("A", record!.BillNo);
        Assert.Equal(100, record.AmountMinor);
    }

    /// <summary>Starting an unpaid order again replaces the record, so a payer can retry with a new amount.</summary>
    /// <returns>A task that completes when the lookup has been checked.</returns>
    [Fact]
    public async Task RegisterAsync_ReplacesAnUnpaidOrder()
    {
        var store = new FakePluginStore();
        var book = new IdramOrderBook(store);
        await book.RegisterAsync("A", 100, CancellationToken.None);

        await book.RegisterAsync("A", 200, CancellationToken.None);

        Assert.Equal(200, (await book.FindAsync("A", CancellationToken.None))!.AmountMinor);
        Assert.Single(store.Values);
    }

    /// <summary>Two books over one store see each other's records, which is what survives a restart or a second instance.</summary>
    /// <returns>A task that completes when the lookup has been checked.</returns>
    [Fact]
    public async Task FindAsync_SeesARecordWrittenByAnotherBookOverTheSameStore()
    {
        var store = new FakePluginStore();
        await new IdramOrderBook(store).RegisterAsync("A", 100, CancellationToken.None);

        Assert.NotNull(await new IdramOrderBook(store).FindAsync("A", CancellationToken.None));
    }

    /// <summary>A forgotten order is gone, and forgetting an order that is not there is harmless.</summary>
    /// <returns>A task that completes when the lookups have been checked.</returns>
    [Fact]
    public async Task ForgetAsync_RemovesTheRecord()
    {
        var store = new FakePluginStore();
        var book = new IdramOrderBook(store);
        await book.RegisterAsync("A", 100, CancellationToken.None);

        await book.ForgetAsync("A", CancellationToken.None);
        await book.ForgetAsync("A", CancellationToken.None);

        Assert.Null(await book.FindAsync("A", CancellationToken.None));
        Assert.Empty(store.Values);
    }

    /// <summary>A store that can expire values gets the record with the retention time, so abandoned payments free their key.</summary>
    /// <returns>A task that completes when the write has been checked.</returns>
    [Fact]
    public async Task RegisterAsync_LetsTheRecordExpireWhenTheStoreCan()
    {
        var store = new FakeAdvancedPluginStore();
        var book = new IdramOrderBook(store);

        await book.RegisterAsync("A", 100, CancellationToken.None);

        Assert.Equal(IdramOrderBook.Retention, Assert.Single(store.TimesToLive).Value);
        Assert.Equal(PluginStoreLimits.MaxTimeToLive, IdramOrderBook.Retention);
        Assert.NotNull(await book.FindAsync("A", CancellationToken.None));
    }

    /// <summary>Whatever the order number holds, the key is within the store's rules, and two numbers never share a key.</summary>
    /// <param name="billNo">An order number with characters a store key does not allow.</param>
    /// <returns>A task that completes when the records have been checked.</returns>
    [Theory]
    [InlineData("INV 7/2026 #1")]
    [InlineData("Ö-ordér")]
    [InlineData("a:b;c,d")]
    public async Task RegisterAsync_ProducesAValidKeyForAnyOrderNumber(string billNo)
    {
        var store = new FakePluginStore();
        var book = new IdramOrderBook(store);

        await book.RegisterAsync(billNo, 100, CancellationToken.None);
        await book.RegisterAsync(billNo + "x", 100, CancellationToken.None);

        Assert.Equal(2, store.Values.Count);
        Assert.NotNull(await book.FindAsync(billNo, CancellationToken.None));
    }

    /// <summary>A stored value that is not a record this plugin wrote is never read as an order.</summary>
    /// <returns>A task that completes when the lookup has been checked.</returns>
    [Fact]
    public async Task FindAsync_IgnoresAnUnreadableStoredValue()
    {
        var store = new FakePluginStore();
        var book = new IdramOrderBook(store);
        await book.RegisterAsync("A", 100, CancellationToken.None);
        await store.SetAsync(store.Values.Keys.Single(), "not json", CancellationToken.None);

        Assert.Null(await book.FindAsync("A", CancellationToken.None));
    }

    /// <summary>The order record and the paid record of one order use different keys, so confirming never overwrites the other.</summary>
    [Fact]
    public void Keys_OfOneOrderDifferByKind()
    {
        Assert.NotEqual(IdramStoreKeys.Order("A"), IdramStoreKeys.Paid("A"));
        Assert.StartsWith("idram:order:", IdramStoreKeys.Order("A"), StringComparison.Ordinal);
        Assert.StartsWith("idram:paid:", IdramStoreKeys.Paid("A"), StringComparison.Ordinal);
    }

    /// <summary>A null store is refused.</summary>
    [Fact]
    public void Constructor_RefusesANullStore()
    {
        Assert.Throws<ArgumentNullException>(() => new IdramOrderBook(null!));
    }
}
