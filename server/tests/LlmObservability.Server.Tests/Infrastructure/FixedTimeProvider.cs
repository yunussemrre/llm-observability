namespace LlmObservability.Server.Tests.Infrastructure;

/// <summary>A clock the test controls: set <see cref="Now"/> to simulate time passing.</summary>
public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
