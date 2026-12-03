import { Group, Object3D } from 'three';

import { findRig, gondolaId } from './rig-lookup';

/** Builds the designed model's pivot hierarchy (names only), optionally leaving some out. */
function buildModel(skip: readonly string[] = []): Object3D {
  const named = (name: string): Object3D => {
    const node = new Group();
    node.name = name;
    return node;
  };
  const root = named('RIDE_CTRL');
  const main = named('MainPivot');
  root.add(main);
  for (let h = 1; h <= 4; h++) {
    const hub = named(`HubPivot_${h}`);
    main.add(hub);
    for (let g = 1; g <= 4; g++) {
      const pivot = named(`GondolaPivot_${h}_${g}`);
      const shell = named(`Gondola_${h}_${g}`);
      const lapBar = named(`LapBarPivot_${h}_${g}`);
      hub.add(pivot);
      pivot.add(shell);
      shell.add(lapBar);
    }
  }
  for (const name of skip) {
    root.getObjectByName(name)?.removeFromParent();
  }
  return root;
}

describe('findRig', () => {
  it('maps 1-based hub/gondola numbers onto telemetry gondola ids', () => {
    expect(gondolaId(1, 1)).toBe(1);
    expect(gondolaId(1, 4)).toBe(4);
    expect(gondolaId(2, 1)).toBe(5);
    expect(gondolaId(4, 4)).toBe(16);
  });

  it('finds every pivot family of the designed model', () => {
    const rig = findRig(buildModel());

    expect(rig.mainPivot?.name).toBe('MainPivot');
    expect([...rig.hubPivots.keys()].sort((a, b) => a - b)).toEqual([1, 2, 3, 4]);
    expect(rig.gondolaPivots.size).toBe(16);
    expect(rig.lapBarPivots.size).toBe(16);
  });

  it('keys gondola and lap-bar pivots by gondola id', () => {
    const rig = findRig(buildModel());

    expect(rig.gondolaPivots.get(7)?.name).toBe('GondolaPivot_2_3');
    expect(rig.lapBarPivots.get(7)?.name).toBe('LapBarPivot_2_3');
    expect(rig.lapBarPivots.get(16)?.name).toBe('LapBarPivot_4_4');
  });

  it('skips names that are missing instead of throwing', () => {
    const rig = findRig(buildModel(['MainPivot']));

    expect(rig.mainPivot).toBeNull();
    expect(rig.hubPivots.size).toBe(0);
    expect(rig.gondolaPivots.size).toBe(0);
    expect(rig.lapBarPivots.size).toBe(0);
  });

  it('skips a single missing lap bar and keeps the rest', () => {
    const rig = findRig(buildModel(['LapBarPivot_3_2']));

    expect(rig.lapBarPivots.size).toBe(15);
    expect(rig.lapBarPivots.has(gondolaId(3, 2))).toBe(false);
    expect(rig.gondolaPivots.size).toBe(16);
  });

  it('returns an empty rig for an unrelated scene', () => {
    const rig = findRig(new Object3D());

    expect(rig.mainPivot).toBeNull();
    expect(rig.hubPivots.size + rig.gondolaPivots.size + rig.lapBarPivots.size).toBe(0);
  });
});
