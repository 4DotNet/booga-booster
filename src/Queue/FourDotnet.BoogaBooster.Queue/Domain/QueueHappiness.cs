namespace FourDotnet.BoogaBooster.Queue.Domain;

/// <summary>
/// How waiting erodes a guest's happiness (guest-mood spec). Happiness holds at its
/// initial value for a grace period after the guest joins the queue; beyond it, it
/// decays exponentially with the extra waiting time:
/// <c>H = H₀ · e^(−(waited − grace) / τ)</c>.
/// </summary>
/// <remarks>
/// A pure function evaluated on read (design D2) rather than state ticked by a
/// background service: the stored guest never changes, so there is nothing to lock
/// against boarding and no scheduling jitter in the result — the reading is exact for
/// any instant, and trivially testable against a fake clock.
/// </remarks>
public static class QueueHappiness
{
    /// <summary>
    /// The guest's happiness after waiting <paramref name="waited"/>, given the
    /// happiness they joined with.
    /// </summary>
    /// <param name="initial">The happiness the guest joined the queue with.</param>
    /// <param name="waited">
    /// How long the guest has waited. A non-positive wait (the guest joined "now", or
    /// the clock was observed slightly out of order) leaves happiness unchanged.
    /// </param>
    /// <param name="gracePeriod">How long happiness holds before it starts to decay.</param>
    /// <param name="decayTimeConstant">
    /// The time constant <c>τ</c>: one <c>τ</c> past the grace period, happiness has
    /// fallen to <c>1/e</c> of its initial value.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="gracePeriod"/> is negative, or
    /// <paramref name="decayTimeConstant"/> is not positive.
    /// </exception>
    public static Rating Current(Rating initial, TimeSpan waited, TimeSpan gracePeriod, TimeSpan decayTimeConstant)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(gracePeriod, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(decayTimeConstant, TimeSpan.Zero);

        var extra = waited - gracePeriod;
        if (extra <= TimeSpan.Zero)
        {
            return initial;
        }

        // e^(−x) is in (0, 1] for x ≥ 0, so the result stays within [0, initial] and
        // is always a valid rating.
        var decay = Math.Exp(-extra.TotalSeconds / decayTimeConstant.TotalSeconds);
        return new Rating(initial.Value * decay);
    }
}
