namespace FourDotnet.BoogaBooster.DigitalTwin.Domain;

/// <summary>
/// The rider-experience maths of <c>docs/06-rider-experience.md</c> as pure, stateless
/// functions (design D4): how intense a gondola's felt G-force is, how a passenger's
/// happiness and nausea move in one fixed tick, and the max-G episode penalty. Kept
/// apart from <see cref="Passenger"/> and <see cref="Gondola"/> so every rule can be
/// tested directly against the doc.
/// </summary>
/// <remarks>
/// Every function is a deterministic function of its arguments — no randomness, no
/// clock — and allocation-free, so it is safe on the 120 Hz tick path.
/// </remarks>
public static class RiderExperienceModel
{
    private const double FullIntensity = 100d;

    /// <summary>
    /// The magnitude of the horizontal felt G-force, <c>√(lateral² + forward²)</c>
    /// (§6.2) — the same two channels a gondola emits every tick.
    /// </summary>
    public static double FeltG(double lateralG, double forwardG) =>
        Math.Sqrt((lateralG * lateralG) + (forwardG * forwardG));

    /// <summary>
    /// The experienced intensity of a felt G-force magnitude:
    /// <c>clamp(100 · |G| / MaxGForce, 0, 100)</c> (§6.2). A non-finite magnitude — which
    /// the physics never produces — reads as no intensity rather than poisoning a mood.
    /// </summary>
    public static double ExperiencedIntensity(double feltG)
    {
        if (double.IsNaN(feltG))
        {
            return 0d;
        }

        return Math.Clamp(FullIntensity * feltG / RideParameters.MaxGForce, 0d, FullIntensity);
    }

    /// <summary><c>true</c> when a felt G-force magnitude is at or above <see cref="RideParameters.MaxGForce"/> (§6.5).</summary>
    public static bool IsAtMaxG(double feltG) => feltG >= RideParameters.MaxGForce;

    /// <summary>
    /// Happiness after one step of <paramref name="dtSeconds"/> at
    /// <paramref name="intensity"/> (§6.3): a Gaussian reward
    /// <c>R_h · exp(−½ (Δ/σ)²) · dt</c> with <c>Δ = |I − P|</c>, saturating at 100.
    /// </summary>
    public static Rating HappinessAfter(Rating happiness, Rating preferredIntensity, double intensity, double dtSeconds)
    {
        var mismatch = (intensity - preferredIntensity.Value) / RideParameters.HappinessGainWidth;
        var reward = RideParameters.HappinessGainPeakRate * Math.Exp(-0.5d * mismatch * mismatch);

        return happiness.Add(reward * dtSeconds);
    }

    /// <summary>
    /// Nausea after one step of <paramref name="dtSeconds"/> at
    /// <paramref name="intensity"/> (§6.4). While the intensity exceeds the preference by
    /// at least <see cref="RideParameters.NauseaIntensityExcessThreshold"/>, nausea follows
    /// <c>dN/dt = r₀ + k·N</c>, integrated with its exact solution
    /// <c>N' = N·e^(k·dt) + (r₀/k)(e^(k·dt) − 1)</c>; otherwise it is unchanged.
    /// Saturates at 100.
    /// </summary>
    public static Rating NauseaAfter(Rating nausea, Rating preferredIntensity, double intensity, double dtSeconds)
    {
        if (intensity - preferredIntensity.Value < RideParameters.NauseaIntensityExcessThreshold)
        {
            return nausea;
        }

        var growth = Math.Exp(RideParameters.NauseaGrowthRate * dtSeconds);
        var next = (nausea.Value * growth)
            + (RideParameters.NauseaBaseRate / RideParameters.NauseaGrowthRate * (growth - 1d));

        return Rating.Saturated(next);
    }

    /// <summary>Nausea after one sustained max-G episode (§6.5): plus <see cref="RideParameters.MaxGNauseaPenalty"/>, saturating at 100.</summary>
    public static Rating NauseaAfterMaxGEpisode(Rating nausea) => nausea.Add(RideParameters.MaxGNauseaPenalty);
}
