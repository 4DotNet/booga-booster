namespace FourDotnet.BoogaBooster.DigitalTwin.Domain;

/// <summary>
/// The single home for the twin's physical constants and tuning values — geometry,
/// masses, motor curves, losses, and safety limits. Keeping them together makes the
/// simulation safe to tune, and mirrors the derivations in <c>docs/</c>. All values
/// are SI unless the name says otherwise.
/// </summary>
public static class RideParameters
{
    // --- Passengers (spec: a person weighs between 30 and 150 kg) ---
    public const double MinPassengerKg = 30d;
    public const double MaxPassengerKg = 150d;
    public const double DefaultPassengerKg = 75d;

    // --- Geometry (metres) ---
    public const double MillArmLength = 6d;
    public const double HubArmLength = 2d;
    public const double SeatLateralOffset = 0.5d;

    // --- Masses (kg) ---
    public const double EmptyGondolaKg = 150d;
    public const double HubStructureKg = 400d;
    public const double MillArmKg = 800d;
    public const double HubArmKg = 120d;

    // --- Gondola centre-of-mass model (metres, about the pivot) ---
    /// <summary>Pivot→CoM distance of an empty gondola (its back sits behind the pivot).</summary>
    public const double EmptyPivotToComMeters = 0.35d;

    /// <summary>How far behind the pivot a seated passenger's mass sits.</summary>
    public const double PassengerBackOffsetMeters = 0.6d;

    /// <summary>How far to the side of the pivot a seated passenger's mass sits.</summary>
    public const double PassengerLateralOffsetMeters = 0.45d;

    /// <summary>Yaw inertia of an empty gondola about its pivot (kg·m²).</summary>
    public const double EmptyGondolaPivotInertia = 220d;

    /// <summary>Pivot bearing damping (N·m·s/rad) — the "sticky vs free pivot" knob.</summary>
    public const double GondolaPivotDamping = 900d;

    // --- Simulation cadence ---
    /// <summary>The fixed physics timestep (1/120 s) — non-negotiable for determinism.</summary>
    public static readonly TimeSpan TimeStep = TimeSpan.FromSeconds(1d / 120d);

    /// <summary>How often a telemetry snapshot is published.</summary>
    public static readonly TimeSpan TelemetryInterval = TimeSpan.FromSeconds(1d / 30d);

    // --- Mill motor & losses ---
    // The loss coefficients are sized against the mill's very large rotating inertia
    // (~1.65e5 kg·m² empty, ~3e5 loaded) so a de-powered mill coasts to rest in a
    // believable time. The increase is biased toward Coulomb/viscous friction — the
    // terms that dominate the low-speed tail — because aerodynamic drag (∝ ω²) is
    // already the largest loss at cruise, so raising it much would drop the terminal
    // speed and felt G. See docs/03 §3.3 and openspec change increase-spin-drag.
    public const double MillStallTorque = 60_000d;
    public const double MillMaxPowerWatts = 90_000d;
    public const double MillCoulombFriction = 10_000d;
    public const double MillViscousFriction = 3_500d;
    public const double MillAeroDrag = 6_000d;
    public const double MillMaxAngularVelocity = 2.5d;

    /// <summary>
    /// Braking torque added to the mill's Coulomb drag while the engine brake is
    /// engaged (N·m). A near-constant opposing torque, sized well above
    /// <see cref="MillStallTorque"/> against the mill's large inertia so a spinning
    /// mill (up to <see cref="MillMaxAngularVelocity"/>) is brought to a complete
    /// rest within a couple of seconds — a real brake, not just cutting power.
    /// </summary>
    public const double MillBrakeTorque = 200_000d;

    // --- Hub motor & losses ---
    // Raised alongside the mill (smaller factor) so the hubs also settle promptly and
    // no hub keeps creeping after the mill has effectively stopped.
    public const double HubStallTorque = 8_000d;
    public const double HubMaxPowerWatts = 15_000d;
    public const double HubCoulombFriction = 400d;
    public const double HubViscousFriction = 500d;
    public const double HubAeroDrag = 200d;
    public const double HubMaxAngularVelocity = 5d;

    /// <summary>
    /// Braking torque added to each hub's Coulomb drag while the engine brake is
    /// engaged (N·m). Sized above <see cref="HubStallTorque"/> for the hub inertia
    /// so a spinning hub (up to <see cref="HubMaxAngularVelocity"/>) settles to a
    /// complete rest within a couple of seconds, in step with the braking mill.
    /// </summary>
    public const double HubBrakeTorque = 20_000d;

    /// <summary>Angular-speed floor in the motor curve — avoids divide-by-zero at standstill.</summary>
    public const double OmegaEpsilon = 1e-3d;

    // --- Physics constants ---
    public const double Gravity = 9.81d;

    // --- Safety limits ---
    /// <summary>Maximum felt load before over-G protection intervenes.</summary>
    public const double MaxGForce = 4.5d;

    /// <summary>Maximum mill CoM offset before the load is considered unbalanced.</summary>
    public const double MaxImbalanceMillimeters = 250d;

    /// <summary>
    /// Maximum combined passenger weight the ride may carry (kg). Beyond this the
    /// ride is overloaded and unsafe to start; the load must never exceed this.
    /// </summary>
    public const double MaxPassengerLoadKg = 3200d;

    // --- Natural passenger behaviour ---
    /// <summary>Earliest a seated passenger pulls their restraint down.</summary>
    public static readonly TimeSpan MinRestraintCloseDelay = TimeSpan.FromSeconds(5);

    /// <summary>Latest a seated passenger pulls their restraint down.</summary>
    public static readonly TimeSpan MaxRestraintCloseDelay = TimeSpan.FromSeconds(10);

    // --- Ride layout ---
    public const int HubCount = 4;
    public const int GondolasPerHub = 4;
    public const int SeatsPerGondola = 2;

    // --- Rider experience / guest mood (docs/06, appendix "Rider experience") ---
    // Mood scores and ride intensity share one 0-100 scale.

    /// <summary>The lowest mood score and ride intensity (docs/06 §6).</summary>
    public const double MinMoodScore = 0d;

    /// <summary>The highest mood score and ride intensity (docs/06 §6).</summary>
    public const double MaxMoodScore = 100d;

    /// <summary>The 1 g of gravity a rider feels on top of the horizontal specific force (docs/06 §6.3).</summary>
    public const double RestingFeltG = 1d;

    /// <summary>Happiness a seat-only boarded passenger starts with — the arrival-range midpoint (docs/06 §6.1).</summary>
    public const double NeutralHappiness = 75d;

    /// <summary>Preferred ride intensity of a seat-only boarded passenger (docs/06 §6.1).</summary>
    public const int NeutralPreferredIntensity = 75;

    /// <summary>Nausea of a seat-only boarded passenger (docs/06 §6.1).</summary>
    public const double NeutralNausea = 0d;

    /// <summary>Peak happiness gain (points per second) at a perfect intensity match (docs/06 §6.4, <c>R_h</c>).</summary>
    public const double HappinessGainRate = 1d;

    /// <summary>Intensity gap in percentage points at which the happiness gain reaches zero (docs/06 §6.4, <c>B</c>).</summary>
    public const double HappinessBand = 15d;

    /// <summary>Intensity excess in percentage points at which nausea starts to grow (docs/06 §6.5).</summary>
    public const double NauseaGap = 30d;

    /// <summary>The time over which offset nausea doubles, in seconds (docs/06 §6.5).</summary>
    public const double NauseaDoublingSeconds = 10d;

    /// <summary>Exponential nausea growth rate <c>k = ln 2 / 10 s</c>, per second (docs/06 §6.5).</summary>
    public static readonly double NauseaGrowthRate = Math.Log(2d) / NauseaDoublingSeconds;

    /// <summary>Offset that lets nausea grow away from zero (docs/06 §6.5, <c>N₀</c>).</summary>
    public const double NauseaOffset = 1d;

    /// <summary>How long felt G must stay at or above <see cref="MaxGForce"/> before the shock fires, in seconds (docs/06 §6.6).</summary>
    public const double OverGDwellSeconds = 1d;

    /// <summary>Nausea points added once per sustained over-G episode (docs/06 §6.6).</summary>
    public const double OverGShock = 25d;
}
