import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  inject,
  input,
  viewChild,
} from '@angular/core';
import * as THREE from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { RoomEnvironment } from 'three/examples/jsm/environments/RoomEnvironment.js';

import { MotorDirection } from '../models/ride.models';
import { lapBarTargetAngle, stepLapBar } from './scenery/lap-bar';
import { RideRig, findRig } from './scenery/rig-lookup';
import { loadRideModel } from './scenery/ride-model';

/** Largest simulation step applied per frame, in seconds (guards tab-switch jumps). */
const MAX_STEP_S = 0.05;

/** Phase offset between neighbouring gondolas' free swing, in radians. */
const GONDOLA_PHASE_STEP = 0.7;

/** Default camera: in front of and above the ride, so the arch tops and the backdrop are in view. */
const CAMERA_POSITION = new THREE.Vector3(7, 8.5, 21);
const CAMERA_TARGET = new THREE.Vector3(0, 3, -1);

const AXIS_X = new THREE.Vector3(1, 0, 0);
const AXIS_Y = new THREE.Vector3(0, 1, 0);

/** Converts revolutions per minute to radians per second. */
export function rpmToRadPerSec(rpm: number): number {
  return (rpm / 60) * Math.PI * 2;
}

/**
 * Coerces a non-finite number (`NaN`/`±Infinity`) to `0`; otherwise returns it
 * unchanged. A missing or corrupt telemetry frame must never inject a
 * non-finite value into the scene graph — that silently blanks the whole
 * rendered rig, since Three.js matrices built from `NaN` propagate to every
 * descendant transform.
 */
function finiteOrZero(value: number): number {
  return Number.isFinite(value) ? value : 0;
}

/**
 * Signed angular velocity (rad/s) from a motor's sensed speed. The telemetry
 * `rpm` is already signed — negative while the body physically turns in reverse
 * — so the rotation direction is carried by the sign of `rpm` alone and the
 * commanded direction must NOT be applied again (doing so would cancel out a
 * reversal). A non-finite `rpm` (e.g. an absent/malformed telemetry frame) is
 * treated as stopped rather than corrupting the loop's accumulated rotation.
 */
export function angularVelocity(rpm: number): number {
  return rpmToRadPerSec(finiteOrZero(rpm));
}

/**
 * Free-running pod angle (radians) for the accumulated combined rotation and a
 * pod's phase offset: a counter-rotation against the combined spin plus a
 * phase-shifted swing. This is the trajectory a pod follows while its brake is
 * released. The render loop applies only this angle's per-frame change, and
 * skips it while the brake is engaged, so a braked pod holds its current
 * rotation instead of snapping back to the hub-arm alignment.
 */
export function podFreeAngle(comboA: number, phase: number): number {
  return -comboA + Math.sin(comboA + phase);
}

/** A model pivot driven by angle, relative to the orientation it was exported in. */
interface DrivenPivot {
  readonly obj: THREE.Object3D;
  readonly rest: THREE.Quaternion;
}

interface GondolaNode extends DrivenPivot {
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

interface LapBarNode extends DrivenPivot {
  /** Index into the `lapBarsLowered` input (gondola id − 1). */
  readonly index: number;
  angle: number;
}

/** The driven pivots of the loaded model, ready for the render loop. */
interface DrivenRig {
  readonly mainPivot: DrivenPivot | null;
  readonly hubPivots: readonly DrivenPivot[];
  readonly gondolas: readonly GondolaNode[];
  readonly lapBars: readonly LapBarNode[];
}

const scratch = new THREE.Quaternion();

/** Sets `pivot` to its rest orientation turned by `angle` about its local `axis`. */
function pose(pivot: DrivenPivot, axis: THREE.Vector3, angle: number): void {
  pivot.obj.quaternion.copy(pivot.rest).multiply(scratch.setFromAxisAngle(axis, angle));
}

function driven(obj: THREE.Object3D): DrivenPivot {
  return { obj, rest: obj.quaternion.clone() };
}

/**
 * Prepares the rig found in the model. `lowered` gives each lap bar's starting
 * position, so bars appear where telemetry already puts them instead of
 * swinging into place when the model arrives.
 */
function driveRig(rig: RideRig, lowered: (index: number) => boolean): DrivenRig {
  const gondolas = [...rig.gondolaPivots].map(([id, obj]) => ({
    ...driven(obj),
    phase: (id - 1) * GONDOLA_PHASE_STEP,
    angle: 0,
    prevFree: 0,
  }));
  const lapBars = [...rig.lapBarPivots].map(([id, obj]) => ({
    ...driven(obj),
    index: id - 1,
    angle: lapBarTargetAngle(lowered(id - 1)),
  }));
  return {
    mainPivot: rig.mainPivot ? driven(rig.mainPivot) : null,
    hubPivots: [...rig.hubPivots.values()].map(driven),
    gondolas,
    lapBars,
  };
}

/**
 * Central visualization: a live 3D render of the designed Turbo-Polyp-style
 * ride — one central mill turning four arched arms, each carrying a hanging hub
 * that spins four gondolas. The model is loaded from the exported web model;
 * the mill and hubs turn at the sensed speed and direction from the operation
 * controls (both can run either way), the gondola brake holds or frees the
 * pods, and each gondola's lap bar follows its riders' restraint state.
 *
 * Everything shown is duplicated in the text panels, so the canvas is decorative
 * (`aria-hidden`). WebGL setup is guarded so the component degrades to an empty,
 * harmless element where WebGL is unavailable (e.g. jsdom under test), and a
 * model that fails to load leaves the lit scene empty without an error.
 */
@Component({
  selector: 'bb-ride-visualization',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { 'aria-hidden': 'true' },
  template: `<div #host class="viz"></div>`,
  styles: `
    :host {
      display: block;
      width: 100%;
      height: 100%;
    }
    .viz {
      width: 100%;
      height: 100%;
    }
    .viz canvas {
      display: block;
      width: 100%;
      height: 100%;
      border-radius: 0.5rem;
    }
  `,
})
export class RideVisualization {
  readonly millSpeedRpm = input.required<number>();
  readonly millDirection = input.required<MotorDirection>();
  readonly hubSpeedRpm = input.required<number>();
  readonly hubDirection = input.required<MotorDirection>();
  readonly gondolaBrakeEngaged = input.required<boolean>();
  /**
   * Per gondola (index = gondola id − 1), whether its lap bar is down. A
   * gondola missing from the list has its bar raised.
   */
  readonly lapBarsLowered = input<readonly boolean[]>([]);

  private readonly hostRef = viewChild.required<ElementRef<HTMLDivElement>>('host');
  private readonly destroyRef = inject(DestroyRef);

  private renderer?: THREE.WebGLRenderer;

  constructor() {
    afterNextRender(() => this.initScene());
  }

  private isLapBarLowered(index: number): boolean {
    return this.lapBarsLowered()[index] === true;
  }

  private initScene(): void {
    const host = this.hostRef().nativeElement;

    let renderer: THREE.WebGLRenderer;
    try {
      renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
    } catch {
      // No WebGL (e.g. jsdom during tests). Leave the element empty and harmless,
      // and don't fetch a model nothing can show.
      return;
    }
    this.renderer = renderer;

    const width = host.clientWidth || 640;
    const height = host.clientHeight || 480;
    const pixelRatio = typeof devicePixelRatio === 'number' ? Math.min(devicePixelRatio, 2) : 1;
    renderer.setPixelRatio(pixelRatio);
    renderer.setSize(width, height, false);
    renderer.toneMapping = THREE.ACESFilmicToneMapping;
    renderer.shadowMap.enabled = true;
    renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    host.appendChild(renderer.domElement);

    // The canvas is created by three.js, not by the Angular template, so the
    // component's emulated-encapsulation styles (`.viz canvas { … }`) never match
    // it. Size it explicitly so it always fills the host and displays correctly on
    // HiDPI screens regardless of the (device-pixel-scaled) drawing-buffer size.
    renderer.domElement.style.display = 'block';
    renderer.domElement.style.width = '100%';
    renderer.domElement.style.height = '100%';

    const scene = new THREE.Scene();
    scene.fog = new THREE.Fog(0x0f1420, 40, 95);

    // The model's chrome and lacquer are physically based: give them something to reflect.
    const pmrem = new THREE.PMREMGenerator(renderer);
    const environment = pmrem.fromScene(new RoomEnvironment(), 0.04).texture;
    pmrem.dispose();
    scene.environment = environment;
    scene.environmentIntensity = 0.6;

    const camera = new THREE.PerspectiveCamera(48, width / height, 0.1, 1000);
    camera.position.copy(CAMERA_POSITION);

    const controls = new OrbitControls(camera, renderer.domElement);
    controls.enableDamping = true;
    controls.target.copy(CAMERA_TARGET);

    this.addLighting(scene);
    this.addGround(scene);

    let rig: DrivenRig | null = null;
    let destroyed = false;
    void loadRideModel().then((model) => {
      if (!model) {
        return;
      }
      if (destroyed) {
        this.disposeObject(model);
        return;
      }
      model.traverse((node) => {
        if ((node as THREE.Mesh).isMesh) {
          node.castShadow = true;
          node.receiveShadow = true;
        }
      });
      rig = driveRig(findRig(model), (index) => this.isLapBarLowered(index));
      scene.add(model);
    });

    const reducedMotion =
      typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches;

    const clock = new THREE.Clock();
    let mainA = 0;
    let hubA = 0;
    let comboA = 0;

    renderer.setAnimationLoop(() => {
      const dt = finiteOrZero(Math.min(clock.getDelta(), MAX_STEP_S));
      if (!reducedMotion) {
        const wm = angularVelocity(this.millSpeedRpm());
        const wh = angularVelocity(this.hubSpeedRpm());
        // `angularVelocity` already guards `rpm`, but the accumulators are
        // re-guarded here too so a bad frame can never leave a rotation
        // non-finite, however it might arise.
        mainA = finiteOrZero(mainA + wm * dt);
        hubA = finiteOrZero(hubA + wh * dt);
        comboA = finiteOrZero(comboA + (wm + wh) * dt);
      }

      if (rig) {
        this.poseRig(rig, mainA, hubA, comboA, dt, reducedMotion);
      }

      controls.update();
      renderer.render(scene, camera);
    });

    // Resizing is deferred to the next animation frame and skipped when the size
    // hasn't changed. Doing this work synchronously inside the observer callback is
    // what provokes the browser's "ResizeObserver loop completed with undelivered
    // notifications" error — which, under the high-rate telemetry re-renders, floods
    // the global error handler and can destabilize the canvas.
    let lastWidth = width;
    let lastHeight = height;
    let resizeHandle = 0;
    const applyResize = (): void => {
      resizeHandle = 0;
      const w = host.clientWidth || width;
      const h = host.clientHeight || height;
      if (w === lastWidth && h === lastHeight) {
        return;
      }
      lastWidth = w;
      lastHeight = h;
      camera.aspect = w / h;
      camera.updateProjectionMatrix();
      renderer.setSize(w, h, false);
    };
    const resize = new ResizeObserver(() => {
      if (resizeHandle === 0) {
        resizeHandle = requestAnimationFrame(applyResize);
      }
    });
    resize.observe(host);

    this.destroyRef.onDestroy(() => {
      destroyed = true;
      if (resizeHandle !== 0) {
        cancelAnimationFrame(resizeHandle);
      }
      resize.disconnect();
      renderer.setAnimationLoop(null);
      controls.dispose();
      this.disposeObject(scene);
      environment.dispose();
      renderer.dispose();
      renderer.domElement.remove();
      this.renderer = undefined;
    });
  }

  /** Applies one frame of telemetry-driven motion to the loaded rig. */
  private poseRig(
    rig: DrivenRig,
    mainA: number,
    hubA: number,
    comboA: number,
    dt: number,
    reducedMotion: boolean,
  ): void {
    if (rig.mainPivot) {
      pose(rig.mainPivot, AXIS_Y, mainA);
    }
    for (const hub of rig.hubPivots) {
      pose(hub, AXIS_Y, hubA);
    }

    const braked = this.gondolaBrakeEngaged();
    for (const gondola of rig.gondolas) {
      // The pods' free trajectory keeps advancing with the combined rotation.
      // Apply only its change since the previous frame, and only while the
      // brake is released — so an engaged brake holds each pod exactly where
      // it is rather than snapping it back to the hub-arm alignment.
      const freeAngle = podFreeAngle(comboA, gondola.phase);
      const delta = freeAngle - gondola.prevFree;
      gondola.prevFree = freeAngle;
      if (!braked) {
        gondola.angle = finiteOrZero(gondola.angle + delta);
      }
      pose(gondola, AXIS_Y, gondola.angle);
    }

    for (const bar of rig.lapBars) {
      const target = lapBarTargetAngle(this.isLapBarLowered(bar.index));
      bar.angle = stepLapBar(bar.angle, target, dt, reducedMotion);
      pose(bar, AXIS_X, bar.angle);
    }
  }

  private addLighting(scene: THREE.Scene): void {
    scene.add(new THREE.HemisphereLight(0xbfd4ff, 0x2a2620, 0.9));
    const sun = new THREE.DirectionalLight(0xffffff, 2.2);
    sun.position.set(14, 24, 16);
    sun.castShadow = true;
    sun.shadow.mapSize.set(2048, 2048);
    sun.shadow.bias = -0.0005;
    Object.assign(sun.shadow.camera, {
      left: -18,
      right: 18,
      top: 18,
      bottom: -18,
      near: 1,
      far: 70,
    });
    scene.add(sun);
  }

  /** A wide ground disc under the model's own floor, so the stage never ends in a void. */
  private addGround(scene: THREE.Scene): void {
    const ground = new THREE.Mesh(
      new THREE.CircleGeometry(50, 72),
      new THREE.MeshStandardMaterial({ color: 0x232c3d, roughness: 1 }),
    );
    ground.rotation.x = -Math.PI / 2;
    ground.position.y = -0.02;
    ground.receiveShadow = true;
    scene.add(ground);
  }

  /** Releases the GPU resources (geometry, materials and their textures) under `root`. */
  private disposeObject(root: THREE.Object3D): void {
    root.traverse((object) => {
      const mesh = object as Partial<THREE.Mesh>;
      mesh.geometry?.dispose();
      const materials = Array.isArray(mesh.material)
        ? mesh.material
        : mesh.material
          ? [mesh.material]
          : [];
      for (const material of materials) {
        for (const value of Object.values(material)) {
          if (value instanceof THREE.Texture) {
            value.dispose();
          }
        }
        material.dispose();
      }
    });
  }
}
