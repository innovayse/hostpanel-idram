namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Support;

/// <summary>A clock a test moves by hand.</summary>
internal sealed class FakeTimeProvider : TimeProvider
{
    /// <summary>The current fake time.</summary>
    private DateTimeOffset _now = new(2026, 11, 4, 12, 0, 0, TimeSpan.Zero);

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }

    /// <summary>Moves the clock forward.</summary>
    /// <param name="by">How far to move it.</param>
    public void Advance(TimeSpan by)
    {
        _now += by;
    }
}
