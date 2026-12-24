using LedgerLens.Api.Infrastructure;

namespace LedgerLens.Tests.Unit;

public class DailyQuotaTests
{
    [Fact]
    public void Each_visitor_gets_their_own_daily_limit()
    {
        var quota = new DailyQuota(perVisitor: 2, global: 10, TestClock.At(2026, 12, 24));

        Assert.Equal(new QuotaResult(true, 1), quota.TryTake("a"));
        Assert.Equal(new QuotaResult(true, 0), quota.TryTake("a"));
        Assert.Equal(new QuotaResult(false, 0, QuotaLimit.Visitor), quota.TryTake("a"));
        Assert.True(quota.TryTake("b").Allowed);
    }

    [Fact]
    public void Global_limit_stops_everyone()
    {
        var quota = new DailyQuota(perVisitor: 5, global: 2, TestClock.At(2026, 12, 24));
        quota.TryTake("a");
        quota.TryTake("b");

        Assert.Equal(QuotaLimit.Global, quota.TryTake("c").HitLimit);
        Assert.Equal(0, quota.Remaining("c"));
    }

    [Fact]
    public void Refund_gives_a_request_back()
    {
        var quota = new DailyQuota(perVisitor: 1, global: 10, TestClock.At(2026, 12, 24));
        quota.TryTake("a");
        quota.Refund("a");

        Assert.True(quota.TryTake("a").Allowed);
    }

    [Fact]
    public void Refund_never_goes_below_zero()
    {
        var quota = new DailyQuota(perVisitor: 1, global: 1, TestClock.At(2026, 12, 24));
        quota.Refund("a");

        Assert.True(quota.TryTake("a").Allowed);
        Assert.False(quota.TryTake("b").Allowed);
    }

    [Fact]
    public void Counts_reset_at_midnight_utc()
    {
        var clock = TestClock.At(2026, 12, 24);
        var quota = new DailyQuota(perVisitor: 1, global: 10, clock);
        quota.TryTake("a");

        clock.Now = clock.Now.AddDays(1);

        Assert.Equal(1, quota.Remaining("a"));
        Assert.True(quota.TryTake("a").Allowed);
    }
}
