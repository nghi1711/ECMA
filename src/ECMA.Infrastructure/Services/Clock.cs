using ECMA.Domain.Interfaces;

namespace ECMA.Infrastructure.Services;

public sealed class Clock : TimeProvider, IClock
{
    private long _overrideTicks;
    public DateTime UtcNow => GetUtcNow().UtcDateTime;
    public override DateTimeOffset GetUtcNow()
    {
        var ticks = Interlocked.Read(ref _overrideTicks);
        return ticks == 0 ? DateTimeOffset.UtcNow : new DateTimeOffset(ticks, TimeSpan.Zero);
    }
    public void Set(DateTimeOffset instant) => Interlocked.Exchange(ref _overrideTicks, instant.UtcTicks);
    public void Reset() => Interlocked.Exchange(ref _overrideTicks, 0);
}
