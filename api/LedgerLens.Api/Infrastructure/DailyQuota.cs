namespace LedgerLens.Api.Infrastructure;

public sealed record QuotaResult(bool Allowed, int Remaining, QuotaLimit? HitLimit = null);

public enum QuotaLimit { Visitor, Global }

/// <summary>
/// A small in-memory daily limit, so a public demo can't run up the AI bill.
/// Counts reset at midnight UTC and live in this server process only: several instances count
/// separately and a restart clears the counts. That is enough for a portfolio demo; a real
/// product would keep the counters in a shared store such as Redis.
/// </summary>
public sealed class DailyQuota(int perVisitor, int global, TimeProvider clock)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, int> _used = [];
    private DateOnly _day;
    private int _total;

    public int PerVisitor => perVisitor;

    public QuotaResult TryTake(string visitor)
    {
        lock (_gate)
        {
            RollOver();
            var used = _used.GetValueOrDefault(visitor);
            if (_total >= global) return new QuotaResult(false, 0, QuotaLimit.Global);
            if (used >= perVisitor) return new QuotaResult(false, 0, QuotaLimit.Visitor);

            _used[visitor] = used + 1;
            _total++;
            return new QuotaResult(true, perVisitor - used - 1);
        }
    }

    /// <summary>Gives one request back, for example when the AI call failed.</summary>
    public void Refund(string visitor)
    {
        lock (_gate)
        {
            RollOver();
            if (_used.GetValueOrDefault(visitor) is var used and > 0)
            {
                _used[visitor] = used - 1;
                _total = Math.Max(0, _total - 1);
            }
        }
    }

    public int Remaining(string visitor)
    {
        lock (_gate)
        {
            RollOver();
            if (_total >= global) return 0;
            return Math.Max(0, perVisitor - _used.GetValueOrDefault(visitor));
        }
    }

    private void RollOver()
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (today == _day) return;
        _day = today;
        _used.Clear();
        _total = 0;
    }
}
