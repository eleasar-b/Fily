namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>A clock that moves only when a test moves it.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow()
    {
        return _utcNow;
    }

    /// <summary>Moves the clock forward.</summary>
    /// <param name="timeSpan">How far.</param>
    public void Advance(TimeSpan timeSpan)
    {
        _utcNow += timeSpan;
    }
}
