namespace LlmObservability.Sdk.Export;

/// <summary>
/// Lets a repeated warning through at most once per interval, so a long outage doesn't flood the app's logs.
/// Thread-safe; the first call always passes.
/// </summary>
internal sealed class LogThrottle(TimeProvider timeProvider, TimeSpan interval)
{
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(30);

    private long _lastTimestamp;

    public bool ShouldLog()
    {
        var now = timeProvider.GetTimestamp();
        var last = Interlocked.Read(ref _lastTimestamp);
        return (last == 0 || timeProvider.GetElapsedTime(last, now) >= interval)
            && Interlocked.CompareExchange(ref _lastTimestamp, now, last) == last;
    }
}
