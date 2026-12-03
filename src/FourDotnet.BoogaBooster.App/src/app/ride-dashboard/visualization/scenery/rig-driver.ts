import { Object3D, Quaternion, Vector3 } from 'three';

import { lapBarTargetAngle, stepLapBar } from './lap-bar';
import { RideRig } from './rig-lookup';

/** Phase offset between neighbouring gondolas' free swing, in radians. */
export const GONDOLA_PHASE_STEP = 0.7;

const AXIS_X = new Vector3(1, 0, 0);
const AXIS_Y = new Vector3(0, 1, 0);

/**
 * Coerces a non-finite number (`NaN`/`±Infinity`) to `0`. A corrupt frame must
 * never inject a non-finite value into the scene graph: three.js matrices built
 * from `NaN` blank every descendant transform.
 */
export function finiteOrZero(value: number): number {
  return Number.isFinite(value) ? value : 0;
}

/**
 * Free-running pod angle (radians) for the accumulated combined rotation and a
 * pod's phase offset: a counter-rotation against the combined spin plus a
 * phase-shifted swing. This is the trajectory a pod follows while its brake is
 * released. The driver applies only this angle's per-frame change, and skips it
 * while the brake is engaged, so a braked pod holds its current rotation
 * instead of snapping back to the hub-arm alignment.
 */
export function podFreeAngle(comboA: number, phase: number): number {
  return -comboA + Math.sin(comboA + phase);
}

/** A model pivot driven by angle, relative to the orientation it was exported in. */
export interface DrivenPivot {
  readonly obj: Object3D;
  readonly rest: Quaternion;
}

export interface GondolaNode extends DrivenPivot {
  readonly phase: number;
  /** Accumulated pod angle about the pivot's Y axis, relative to its rest orientation. */
  angle: number;
  /**
   * The pod's free-trajectory angle sampled on the previous frame. Drives the
   * per-frame delta applied while the brake is released, and is refreshed every
   * frame (braked or not) so releasing the brake resumes from the held position
   * without a jump.
   */
  prevFree: number;
}

export interface LapBarNode extends DrivenPivot {
  /** Gondola index (gondola id − 1). */
  readonly index: number;
  angle: number;
}

/** The driven pivots of the loaded model, ready for the render loop. */
export interface DrivenRig {
  readonly mainPivot: DrivenPivot | null;
  readonly hubPivots: readonly DrivenPivot[];
  readonly gondolas: readonly GondolaNode[];
  readonly lapBars: readonly LapBarNode[];
}

/** One frame's worth of inputs for {@link poseRig}. */
export interface RigFrame {
  /** Accumulated mill angle (radians). */
  readonly mainA: number;
  /** Accumulated hub angle (radians). */
  readonly hubA: number;
  /** Accumulated combined mill + hub angle (radians), driving the pods' free swing. */
  readonly comboA: number;
  readonly braked: boolean;
  /** Whether the lap bar of the gondola at `index` (id − 1) should be down. */
  readonly lapBarLowered: (index: number) => boolean;
  readonly dtSeconds: number;
  readonly reducedMotion: boolean;
}

const scratch = new Quaternion();

/** Sets `pivot` to its rest orientation turned by `angle` about its local `axis`. */
export function pose(pivot: DrivenPivot, axis: Vector3, angle: number): void {
  pivot.obj.quaternion.copy(pivot.rest).multiply(scratch.setFromAxisAngle(axis, angle));
}

function driven(obj: Object3D): DrivenPivot {
  return { obj, rest: obj.quaternion.clone() };
}

/**
 * Captures the rest orientation of every pivot found in the model. `lowered`
 * gives each lap bar's starting position, so bars appear where telemetry
 * already puts them instead of swinging into place when the model arrives.
 */
export function driveRig(rig: RideRig, lowered: (index: number) => boolean): DrivenRig {
  return {
    mainPivot: rig.mainPivot ? driven(rig.mainPivot) : null,
    hubPivots: [...rig.hubPivots.values()].map(driven),
    gondolas: [...rig.gondolaPivots].map(([id, obj]) => ({
      ...driven(obj),
      phase: (id - 1) * GONDOLA_PHASE_STEP,
      angle: 0,
      prevFree: 0,
    })),
    lapBars: [...rig.lapBarPivots].map(([id, obj]) => ({
      ...driven(obj),
      index: id - 1,
      angle: lapBarTargetAngle(lowered(id - 1)),
    })),
  };
}

/**
 * Applies one frame of telemetry-driven motion: the mill and hubs turn about
 * their local Y axis, the gondolas follow their free swing unless braked, and
 * each lap bar steps toward its target about its hinge's local X axis.
 */
export function poseRig(rig: DrivenRig, frame: RigFrame): void {
  if (rig.mainPivot) {
    pose(rig.mainPivot, AXIS_Y, frame.mainA);
  }
  for (const hub of rig.hubPivots) {
    pose(hub, AXIS_Y, frame.hubA);
  }

  for (const gondola of rig.gondolas) {
    const freeAngle = podFreeAngle(frame.comboA, gondola.phase);
    const delta = freeAngle - gondola.prevFree;
    gondola.prevFree = freeAngle;
    if (!frame.braked) {
      gondola.angle = finiteOrZero(gondola.angle + delta);
    }
    pose(gondola, AXIS_Y, gondola.angle);
  }

  for (const bar of rig.lapBars) {
    const target = lapBarTargetAngle(frame.lapBarLowered(bar.index));
    bar.angle = stepLapBar(bar.angle, target, frame.dtSeconds, frame.reducedMotion);
    pose(bar, AXIS_X, bar.angle);
  }
}
