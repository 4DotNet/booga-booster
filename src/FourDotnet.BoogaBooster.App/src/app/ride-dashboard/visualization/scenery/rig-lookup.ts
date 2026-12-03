import type { Object3D } from 'three';

import { GONDOLAS_PER_HUB } from '../../models/ride.models';

/**
 * The driven parts of the ride model, found by name in the loaded scene graph.
 *
 * The names come from `designs/3d/ride-design.blend` and are 1-based:
 * `MainPivot`, `HubPivot_<hub>`, `GondolaPivot_<hub>_<gondola>` and
 * `LapBarPivot_<hub>_<gondola>`. Gondola and lap-bar pivots are keyed by the
 * telemetry's gondola id, `(hub − 1) · 4 + gondola`.
 */
export interface RideRig {
  readonly mainPivot: Object3D | null;
  /** Hub pivots keyed by 1-based hub number. */
  readonly hubPivots: ReadonlyMap<number, Object3D>;
  /** Gondola pivots keyed by gondola id (1–16). */
  readonly gondolaPivots: ReadonlyMap<number, Object3D>;
  /** Lap-bar hinge pivots keyed by gondola id (1–16). */
  readonly lapBarPivots: ReadonlyMap<number, Object3D>;
}

const HUB_PIVOT = /^HubPivot_(\d+)$/;
const GONDOLA_PIVOT = /^GondolaPivot_(\d+)_(\d+)$/;
const LAP_BAR_PIVOT = /^LapBarPivot_(\d+)_(\d+)$/;

/** The telemetry gondola id for a 1-based hub number and 1-based gondola-on-hub number. */
export function gondolaId(hub: number, gondola: number): number {
  return (hub - 1) * GONDOLAS_PER_HUB + gondola;
}

/**
 * Walks `root` and collects the rig's pivots by name. A name that is missing
 * from the model is simply absent from the result: the caller animates
 * whatever was found, so a renamed or partial model never throws.
 */
export function findRig(root: Object3D): RideRig {
  let mainPivot: Object3D | null = null;
  const hubPivots = new Map<number, Object3D>();
  const gondolaPivots = new Map<number, Object3D>();
  const lapBarPivots = new Map<number, Object3D>();

  root.traverse((node) => {
    const name = node.name;
    if (name === 'MainPivot') {
      mainPivot ??= node;
      return;
    }
    const hub = HUB_PIVOT.exec(name);
    if (hub) {
      hubPivots.set(Number(hub[1]), node);
      return;
    }
    const gondola = GONDOLA_PIVOT.exec(name);
    if (gondola) {
      gondolaPivots.set(gondolaId(Number(gondola[1]), Number(gondola[2])), node);
      return;
    }
    const lapBar = LAP_BAR_PIVOT.exec(name);
    if (lapBar) {
      lapBarPivots.set(gondolaId(Number(lapBar[1]), Number(lapBar[2])), node);
    }
  });

  return { mainPivot, hubPivots, gondolaPivots, lapBarPivots };
}
