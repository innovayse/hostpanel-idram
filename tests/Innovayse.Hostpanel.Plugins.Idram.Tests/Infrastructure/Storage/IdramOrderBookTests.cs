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
        book.MarkPaid("A", 100, "payer", "t1");

        Assert.Throws<InvalidOperationException>(() => book.Register("A", 100));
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
