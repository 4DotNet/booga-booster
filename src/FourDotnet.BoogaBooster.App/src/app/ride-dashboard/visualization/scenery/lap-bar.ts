/**
 * Lap-bar hinge angle (radians, about the hinge's local X axis) when the bar is
 * lowered onto the riders' laps. The model is exported with the bar lowered.
 */
export const LAP_BAR_LOWERED_RAD = 0;

/** Lap-bar hinge angle (radians) when the bar is swung up and forward, out of the riders' way. */
export const LAP_BAR_RAISED_RAD = (-75 * Math.PI) / 180;

/** Seconds a lap bar takes to travel all the way between raised and lowered. */
export const LAP_BAR_TRAVEL_S = 1.2;

const LAP_BAR_RATE_RAD_PER_S =
  Math.abs(LAP_BAR_RAISED_RAD - LAP_BAR_LOWERED_RAD) / LAP_BAR_TRAVEL_S;

/** The hinge angle a lap bar heads for. */
export function lapBarTargetAngle(lowered: boolean): number {
  return lowered ? LAP_BAR_LOWERED_RAD : LAP_BAR_RAISED_RAD;
}

/**
 * Moves a lap bar's hinge angle toward `target` by at most one frame's travel,
 * so the bar swings smoothly instead of jumping. Under reduced motion it goes
 * straight to the target. A non-finite input never escapes into the scene graph:
 * it resolves to the target.
 */
export function stepLapBar(
  current: number,
  target: number,
  dtSeconds: number,
  reducedMotion: boolean,
): number {
  if (reducedMotion || !Number.isFinite(current) || !Number.isFinite(dtSeconds)) {
    return target;
  }
  const maxStep = LAP_BAR_RATE_RAD_PER_S * Math.max(dtSeconds, 0);
  const remaining = target - current;
  return Math.abs(remaining) <= maxStep ? target : current + Math.sign(remaining) * maxStep;
}
