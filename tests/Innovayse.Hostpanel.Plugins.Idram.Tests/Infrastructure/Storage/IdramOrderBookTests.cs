using Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Storage;
using Innovayse.Hostpanel.Plugins.Idram.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Infrastructure.Storage;

/// <summary>Tests for <see cref="IdramOrderBook"/>.</summary>
public class IdramOrderBookTests
{
    /// <summary>Starting an unpaid order again replaces it, so a payer can retry with a new amount.</summary>
    [Fact]
    public void Register_ReplacesAnUnpaidOrder()
    {
        var book = IdramTestData.Book();
        book.Register("A", 100);

        book.Register("A", 200);

        Assert.Equal(200, book.Find("A")!.AmountMinor);
    }

    /// <summary>A paid order cannot be started again.</summary>
    [Fact]
    public void Register_RefusesAPaidOrder()
    {
        var book = IdramTestData.Book();
        book.Register("A", 100);
        book.TryConfirm("A", 100, "payer", "t1");

        Assert.Throws<InvalidOperationException>(() => book.Register("A", 100));
    }

    /// <summary>Confirming needs the exact amount; a different amount leaves the order unpaid.</summary>
    [Fact]
    public void TryConfirm_RequiresTheExactAmount()
    {
        var book = IdramTestData.Book();
        book.Register("A", 100);

        Assert.False(book.TryConfirm("A", 99, "payer", "t1"));
        Assert.Equal(IdramOrderState.Registered, IdramTestData.StateOf(book, "A"));
    }

    /// <summary>Confirming an unknown order is refused.</summary>
    [Fact]
    public void TryConfirm_RefusesAnUnknownOrder()
    {
        Assert.False(IdramTestData.Book().TryConfirm("A", 100, "payer", "t1"));
    }

    /// <summary>The same transaction confirms again; another transaction does not.</summary>
    [Fact]
    public void TryConfirm_IsIdempotentOnlyForTheSameTransaction()
    {
        var book = IdramTestData.Book();
        book.Register("A", 100);

        Assert.True(book.TryConfirm("A", 100, "payer", "t1"));
        Assert.True(book.TryConfirm("A", 100, "payer", "t1"));
        Assert.False(book.TryConfirm("A", 100, "payer", "t2"));
    }

    /// <summary>Records older than the retention window are forgotten the next time an order is registered.</summary>
    [Fact]
    public void Register_PurgesExpiredRecords()
    {
        var clock = new FakeTimeProvider();
        var book = new IdramOrderBook(clock);
        book.Register("OLD", 100);

        clock.Advance(TimeSpan.FromDays(15));
        book.Register("NEW", 100);

        Assert.Null(book.Find("OLD"));
        Assert.NotNull(book.Find("NEW"));
    }

    /// <summary>Concurrent confirmations of one order let exactly one transaction win.</summary>
    [Fact]
    public async Task TryConfirm_LetsExactlyOneConcurrentTransactionWin()
    {
        var book = IdramTestData.Book();
        book.Register("A", 100);

        var results = await Task.WhenAll(Enumerable.Range(0, 32)
            .Select(index => Task.Run(() => book.TryConfirm("A", 100, "payer", $"t{index}"))));

        Assert.Single(results, won => won);
    }

    /// <summary>Marking an order this instance never started paid records it, so the status poll can answer Paid after a restart.</summary>
    [Fact]
    public void MarkPaid_RecordsAnOrderTheBookDidNotStart()
    {
        var book = IdramTestData.Book();

        book.MarkPaid("A", 100, "payer", "t1");

        var order = book.Find("A")!;
        Assert.Equal(IdramOrderState.Paid, order.State);
        Assert.Equal(100, order.AmountMinor);
        Assert.Equal("t1", order.TransactionId);
    }

    /// <summary>Marking a started order paid keeps the time it was started.</summary>
    [Fact]
    public void MarkPaid_KeepsTheStartTimeOfAStartedOrder()
    {
        var clock = new FakeTimeProvider();
        var book = new IdramOrderBook(clock);
        book.Register("A", 100);
        var startedAt = book.Find("A")!.CreatedAt;

        clock.Advance(TimeSpan.FromHours(1));
        book.MarkPaid("A", 100, "payer", "t1");

        Assert.Equal(startedAt, book.Find("A")!.CreatedAt);
        Assert.Equal(IdramOrderState.Paid, IdramTestData.StateOf(book, "A"));
    }
}
