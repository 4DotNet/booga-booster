import {
  LAP_BAR_LOWERED_RAD,
  LAP_BAR_RAISED_RAD,
  LAP_BAR_TRAVEL_S,
  lapBarTargetAngle,
  stepLapBar,
} from './lap-bar';

describe('lapBarTargetAngle', () => {
  it('maps lowered/raised onto the hinge angles', () => {
    expect(lapBarTargetAngle(true)).toBe(LAP_BAR_LOWERED_RAD);
    expect(lapBarTargetAngle(false)).toBe(LAP_BAR_RAISED_RAD);
    expect(LAP_BAR_RAISED_RAD).toBeCloseTo((-75 * Math.PI) / 180, 10);
  });
});

describe('stepLapBar', () => {
  const frame = 1 / 60;

  it('swings up over a visible transition instead of jumping', () => {
    let angle = LAP_BAR_LOWERED_RAD;
    const path: number[] = [];
    for (let i = 0; i < 10; i++) {
      angle = stepLapBar(angle, LAP_BAR_RAISED_RAD, frame, false);
      path.push(angle);
    }
    // Moving, monotonic, and nowhere near done after 10 frames of a 1.2 s travel.
    expect(path[0]).toBeLessThan(LAP_BAR_LOWERED_RAD);
    expect(path[0]).toBeGreaterThan(LAP_BAR_RAISED_RAD);
    for (let i = 1; i < path.length; i++) {
      expect(path[i]).toBeLessThan(path[i - 1]);
    }
    expect(angle).toBeGreaterThan(LAP_BAR_RAISED_RAD);
  });

  it('arrives after the full travel time and then stays put', () => {
    let angle = LAP_BAR_RAISED_RAD;
    const frames = Math.ceil(LAP_BAR_TRAVEL_S / frame) + 1;
    for (let i = 0; i < frames; i++) {
      angle = stepLapBar(angle, LAP_BAR_LOWERED_RAD, frame, false);
    }
    expect(angle).toBe(LAP_BAR_LOWERED_RAD);
    expect(stepLapBar(angle, LAP_BAR_LOWERED_RAD, frame, false)).toBe(LAP_BAR_LOWERED_RAD);
  });

  it('snaps straight to the target under reduced motion', () => {
    expect(stepLapBar(LAP_BAR_LOWERED_RAD, LAP_BAR_RAISED_RAD, frame, true)).toBe(
      LAP_BAR_RAISED_RAD,
    );
  });

  it('never moves backwards for a negative or zero frame time', () => {
    expect(stepLapBar(-0.5, LAP_BAR_RAISED_RAD, 0, false)).toBe(-0.5);
    expect(stepLapBar(-0.5, LAP_BAR_RAISED_RAD, -1, false)).toBe(-0.5);
  });

  it('resolves non-finite input to the target', () => {
    expect(stepLapBar(NaN, LAP_BAR_RAISED_RAD, frame, false)).toBe(LAP_BAR_RAISED_RAD);
    expect(stepLapBar(0, LAP_BAR_RAISED_RAD, NaN, false)).toBe(LAP_BAR_RAISED_RAD);
  });
});
