// <copyright file="MagicEffect.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Diagnostics;
using System.Threading;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// A magic effect, usually given by an applied skill or consumed item.
/// </summary>
public class MagicEffect : AsyncDisposable
{
    // OpenMU-YANG: Segment timers at int.MaxValue ms (~24.85 days) to support 30-day+ buffs.
    private static readonly TimeSpan MaxTimerDelay = TimeSpan.FromMilliseconds(int.MaxValue);

    private readonly Timer _finishTimer;
    private readonly Lock _timerSync = new();
    private readonly TimeSpan _maxTimerDelay;
    private long _finishAtTimestamp;

    /// <summary>
    /// Initializes a new instance of the <see cref="MagicEffect"/> class.
    /// </summary>
    /// <param name="powerUp">The power up.</param>
    /// <param name="definition">The definition.</param>
    /// <param name="duration">The duration.</param>
    public MagicEffect(IElement powerUp, MagicEffectDefinition definition, TimeSpan duration)
        : this(
            duration,
            definition,
            definition.PowerUpDefinitions
                .Select(def => new ElementWithTarget(powerUp, def.TargetAttribute ?? throw new InvalidOperationException($"MagicEffectDefinition {definition.GetId()} has no target attribute.")))
                .ToArray())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MagicEffect"/> class.
    /// </summary>
    /// <param name="duration">The duration.</param>
    /// <param name="definition">The definition.</param>
    /// <param name="powerUps">The power ups.</param>
    public MagicEffect(TimeSpan duration, MagicEffectDefinition definition, params ElementWithTarget[] powerUps)
        : this(duration, definition, MaxTimerDelay, powerUps)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MagicEffect"/> class with a configurable maximum timer segment delay.
    /// </summary>
    /// <param name="duration">The duration.</param>
    /// <param name="definition">The definition.</param>
    /// <param name="maxTimerDelay">The maximum delay passed to the underlying <see cref="Timer"/> per arm.</param>
    /// <param name="powerUps">The power ups.</param>
    internal MagicEffect(TimeSpan duration, MagicEffectDefinition definition, TimeSpan maxTimerDelay, params ElementWithTarget[] powerUps)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxTimerDelay, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxTimerDelay, MaxTimerDelay);

        this.PowerUpElements = powerUps;
        this.Definition = definition;
        this.Duration = duration;
        this._maxTimerDelay = maxTimerDelay;
        this._finishAtTimestamp = GetTimestampAfter(duration);
        this._finishTimer = new Timer(this.OnTimerTimeout, null, GetTimerDelayMilliseconds(duration, maxTimerDelay), Timeout.Infinite);
    }

    /// <summary>
    /// Occurs when the effect has been timed out.
    /// </summary>
    public event AsyncEventHandler<MagicEffect>? EffectTimeOut;

    /// <summary>
    /// Gets the identifier of the effect.
    /// </summary>
    public short Id => this.Definition.Number;

    /// <summary>
    /// Gets or sets the duration of the effect.
    /// </summary>
    public TimeSpan Duration { get; set; }

    /// <summary>
    /// Gets the time remaining before the effect times out.
    /// </summary>
    public TimeSpan TimeLeft
    {
        get
        {
            var remainingTicks = Interlocked.Read(ref this._finishAtTimestamp) - Stopwatch.GetTimestamp();
            return remainingTicks > 0
                ? TimeSpan.FromSeconds((double)remainingTicks / Stopwatch.Frequency)
                : TimeSpan.Zero;
        }
    }

    /// <summary>
    /// Gets the value.
    /// </summary>
    public float Value
    {
        get
        {
            if (!this.PowerUpElements.Any())
            {
                return 0;
            }

            return this.PowerUpElements.First().Element.Value;
        }
    }

    /// <summary>
    /// Gets or sets the power up elements.
    /// </summary>
    public IEnumerable<ElementWithTarget> PowerUpElements { get; set; }

    /// <summary>
    /// Gets the definition.
    /// </summary>
    public MagicEffectDefinition Definition { get; }

    /// <summary>
    /// Resets the timer.
    /// </summary>
    public void ResetTimer()
    {
        lock (this._timerSync)
        {
            if (this.IsDisposed || this.IsDisposing)
            {
                throw new ObjectDisposedException(nameof(MagicEffect));
            }

            this.ChangeTimer(this.Duration);
        }
    }

    /// <summary>
    /// Decreases the timer by a given amount of <paramref name="seconds"/>.
    /// </summary>
    /// <param name="seconds">The seconds to decrease the timer for.</param>
    public void DecreaseTimer(int seconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seconds);

        lock (this._timerSync)
        {
            if (this.IsDisposed || this.IsDisposing)
            {
                throw new ObjectDisposedException(nameof(MagicEffect));
            }

            var remainingTicks = Interlocked.Read(ref this._finishAtTimestamp) - Stopwatch.GetTimestamp();
            var remainingTime = remainingTicks > 0
                ? TimeSpan.FromSeconds((double)remainingTicks / Stopwatch.Frequency)
                : TimeSpan.Zero;
            var shortenedTime = remainingTime - TimeSpan.FromSeconds(seconds);
            this.ChangeTimer(shortenedTime > TimeSpan.Zero ? shortenedTime : TimeSpan.Zero);
        }
    }

    /// <inheritdoc/>
    protected override async ValueTask DisposeAsyncCore()
    {
        await this._finishTimer.DisposeAsync().ConfigureAwait(false);
        await this.OnEffectTimeOutAsync().ConfigureAwait(false);
        this.EffectTimeOut = null;

        await base.DisposeAsyncCore().ConfigureAwait(false);
    }

    private static long GetTimestampAfter(TimeSpan duration)
    {
        var now = Stopwatch.GetTimestamp();
        if (duration <= TimeSpan.Zero)
        {
            return now;
        }

        var ticks = duration.TotalSeconds * Stopwatch.Frequency;
        var maxDelta = (double)(long.MaxValue - now);
        return now + (long)Math.Min(ticks, maxDelta);
    }

    private static int GetTimerDelayMilliseconds(TimeSpan remaining, TimeSpan maxTimerDelay)
    {
        if (remaining <= TimeSpan.Zero)
        {
            return 0;
        }

        if (remaining >= maxTimerDelay)
        {
            return (int)Math.Floor(maxTimerDelay.TotalMilliseconds);
        }

        return (int)Math.Ceiling(remaining.TotalMilliseconds);
    }

    private TimeSpan GetRemainingTime()
    {
        var remainingTicks = Interlocked.Read(ref this._finishAtTimestamp) - Stopwatch.GetTimestamp();
        return remainingTicks > 0
            ? TimeSpan.FromSeconds((double)remainingTicks / Stopwatch.Frequency)
            : TimeSpan.Zero;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "VSTHRD100:Avoid async void methods", Justification = "Catching all Exceptions.")]
    private async void OnTimerTimeout(object? state)
    {
        try
        {
            lock (this._timerSync)
            {
                if (this.IsDisposed || this.IsDisposing)
                {
                    return;
                }

                var remaining = this.GetRemainingTime();
                if (remaining > TimeSpan.Zero)
                {
                    // Re-arm the next segment for durations exceeding int.MaxValue ms (~24.85 days).
                    this._finishTimer.Change(GetTimerDelayMilliseconds(remaining, this._maxTimerDelay), Timeout.Infinite);
                    return;
                }
            }

            await this.DisposeAsync().ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // Timer disposed concurrently during teardown.
        }
        catch (Exception ex)
        {
            Debug.Fail(ex.Message, ex.StackTrace);
        }
    }

    private async ValueTask OnEffectTimeOutAsync()
    {
        try
        {
            if (this.EffectTimeOut is { } eventHandler)
            {
                await eventHandler(this).ConfigureAwait(false);
            }

            if (!this.IsDisposed && !this.IsDisposing)
            {
                await this.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            Debug.Fail(ex.Message, ex.StackTrace);
        }
    }

    private void ChangeTimer(TimeSpan duration)
    {
        Interlocked.Exchange(ref this._finishAtTimestamp, GetTimestampAfter(duration));
        this._finishTimer.Change(GetTimerDelayMilliseconds(duration, this._maxTimerDelay), Timeout.Infinite);
    }

    /// <summary>
    /// Holds the element containing the boost value with its target attribute.
    /// </summary>
    public class ElementWithTarget
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ElementWithTarget"/> class.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="target">The target attribute.</param>
        public ElementWithTarget(IElement element, AttributeDefinition target)
        {
            this.Element = element;
            this.Target = target;
        }

        /// <summary>
        /// Gets the element containing the boost value.
        /// </summary>
        public IElement Element { get; }

        /// <summary>
        /// Gets the target attribute.
        /// </summary>
        public AttributeDefinition Target { get; }
    }
}