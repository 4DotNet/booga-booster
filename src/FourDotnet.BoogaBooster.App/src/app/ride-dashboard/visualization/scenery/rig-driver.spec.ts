import { Group, Object3D, Quaternion, Vector3 } from 'three';

import { LAP_BAR_LOWERED_RAD, LAP_BAR_RAISED_RAD, LAP_BAR_TRAVEL_S } from './lap-bar';
import { DrivenRig, RigFrame, driveRig, podFreeAngle, poseRig } from './rig-driver';
import { findRig } from './rig-lookup';

const Y = new Vector3(0, 1, 0);
const X = new Vector3(1, 0, 0);
const turn = (axis: Vector3, angle: number) => new Quaternion().setFromAxisAngle(axis, angle);

/** The designed model's pivots; hubs 2–4 rest at 90/180/270° about Y, as exported. */
function buildModel(): Object3D {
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
    hub.quaternion.copy(turn(Y, ((h - 1) * Math.PI) / 2));
    main.add(hub);
    for (let g = 1; g <= 4; g++) {
      const pivot = named(`GondolaPivot_${h}_${g}`);
      const shell = named(`Gondola_${h}_${g}`);
      hub.add(pivot);
      pivot.add(shell);
      shell.add(named(`LapBarPivot_${h}_${g}`));
    }
  }
  return root;
}

function frame(overrides: Partial<RigFrame> = {}): RigFrame {
  return {
    mainA: 0,
    hubA: 0,
    comboA: 0,
    braked: false,
    lapBarLowered: () => false,
    dtSeconds: 1 / 60,
    reducedMotion: false,
    ...overrides,
  };
}

function expectQuat(actual: Quaternion, expected: Quaternion): void {
  // q and −q are the same rotation.
  expect(Math.abs(actual.dot(expected))).toBeCloseTo(1, 6);
}

describe('rig driver', () => {
  let model: Object3D;
  let rig: DrivenRig;
  const node = (name: string) => model.getObjectByName(name)!;

  beforeEach(() => {
    model = buildModel();
    rig = driveRig(findRig(model), () => false);
  });

  it('turns the mill about Y by its accumulated angle', () => {
    poseRig(rig, frame({ mainA: 0.8 }));

    expectQuat(node('MainPivot').quaternion, turn(Y, 0.8));
  });

  it('turns each hub about its own Y axis, on top of its exported rest angle', () => {
    poseRig(rig, frame({ hubA: 0.5 }));

    expectQuat(node('HubPivot_1').quaternion, turn(Y, 0.5));
    expectQuat(node('HubPivot_2').quaternion, turn(Y, Math.PI / 2 + 0.5));
    expectQuat(node('HubPivot_3').quaternion, turn(Y, Math.PI + 0.5));
  });

  it('leaves every pivot at rest when nothing turns', () => {
    poseRig(rig, frame());

    expectQuat(node('MainPivot').quaternion, new Quaternion());
    expectQuat(node('HubPivot_4').quaternion, turn(Y, (3 * Math.PI) / 2));
  });

  it('swings free gondolas along their phase-shifted trajectory', () => {
    poseRig(rig, frame({ comboA: 1.2 }));

    // Gondola 1 has phase 0 and gondola 2 phase 0.7; both started from prevFree = 0.
    expectQuat(node('GondolaPivot_1_1').quaternion, turn(Y, podFreeAngle(1.2, 0)));
    expectQuat(node('GondolaPivot_1_2').quaternion, turn(Y, podFreeAngle(1.2, 0.7)));
  });

  it('holds each gondola where it is while the brake is engaged', () => {
    poseRig(rig, frame({ comboA: 0.4 }));
    const held = node('GondolaPivot_2_3').quaternion.clone();

    poseRig(rig, frame({ comboA: 1.0, braked: true }));
    poseRig(rig, frame({ comboA: 2.5, braked: true }));

    expectQuat(node('GondolaPivot_2_3').quaternion, held);
  });

  it('resumes from the held angle without a jump when the brake is released', () => {
    poseRig(rig, frame({ comboA: 0.4 }));
    poseRig(rig, frame({ comboA: 2.5, braked: true }));
    const held = node('GondolaPivot_2_3').quaternion.clone();

    poseRig(rig, frame({ comboA: 2.5 }));
    expectQuat(node('GondolaPivot_2_3').quaternion, held);

    poseRig(rig, frame({ comboA: 2.51 }));
    expect(Math.abs(node('GondolaPivot_2_3').quaternion.dot(held))).toBeGreaterThan(0.999);
  });

  it('starts lap bars where telemetry puts them, without swinging into place', () => {
    rig = driveRig(findRig(model), (index) => index === 0);
    poseRig(rig, frame({ lapBarLowered: (index) => index === 0 }));

    expectQuat(node('LapBarPivot_1_1').quaternion, turn(X, LAP_BAR_LOWERED_RAD));
    expectQuat(node('LapBarPivot_1_2').quaternion, turn(X, LAP_BAR_RAISED_RAD));
  });

  it('swings a lap bar down about its hinge over the travel time', () => {
    const lowered = () => true;
    poseRig(rig, frame({ lapBarLowered: lowered }));
    const partway = rig.lapBars[0].angle;
    expect(partway).toBeGreaterThan(LAP_BAR_RAISED_RAD);
    expect(partway).toBeLessThan(LAP_BAR_LOWERED_RAD);

    for (let t = 0; t < LAP_BAR_TRAVEL_S; t += 1 / 60) {
      poseRig(rig, frame({ lapBarLowered: lowered }));
    }
    expectQuat(rig.lapBars[0].obj.quaternion, turn(X, LAP_BAR_LOWERED_RAD));
  });

  it('keeps the bar of a gondola missing from the state raised', () => {
    rig = driveRig(findRig(model), () => true);
    const state = [true, true];
    poseRig(rig, frame({ lapBarLowered: (i) => state[i] === true, reducedMotion: true }));

    expectQuat(node('LapBarPivot_1_1').quaternion, turn(X, LAP_BAR_LOWERED_RAD));
    expectQuat(node('LapBarPivot_4_4').quaternion, turn(X, LAP_BAR_RAISED_RAD));
  });
});
