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
import { DrivenRig, driveRig, finiteOrZero, poseRig } from './scenery/rig-driver';
import { findRig } from './scenery/rig-lookup';
import { loadRideModel } from './scenery/ride-model';

/** Largest simulation step applied per frame, in seconds (guards tab-switch jumps). */
const MAX_STEP_S = 0.05;

/** Default camera: in front of and above the ride, so the arch tops and the backdrop are in view. */
const CAMERA_POSITION = new THREE.Vector3(7, 8.5, 21);
const CAMERA_TARGET = new THREE.Vector3(0, 3, -1);

export { podFreeAngle } from './scenery/rig-driver';

/** Converts revolutions per minute to radians per second. */
export function rpmToRadPerSec(rpm: number): number {
  return (rpm / 60) * Math.PI * 2;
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
    const room = new RoomEnvironment();
    const environment = pmrem.fromScene(room, 0.04).texture;
    room.dispose();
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
        poseRig(rig, {
          mainA,
          hubA,
          comboA,
          braked: this.gondolaBrakeEngaged(),
          lapBarLowered: (index) => this.isLapBarLowered(index),
          dtSeconds: dt,
          reducedMotion,
        });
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
      scene.traverse((node) => {
        if (node instanceof THREE.DirectionalLight) {
          node.dispose();
        }
      });
      this.disposeObject(scene);
      environment.dispose();
      renderer.dispose();
      renderer.domElement.remove();
      this.renderer = undefined;
    });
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
            // The glTF loader decodes into ImageBitmaps (≈ 64 MB for the backdrop);
            // release them now rather than whenever the GC gets to them.
            const data: unknown = value.source.data;
            if (typeof ImageBitmap !== 'undefined' && data instanceof ImageBitmap) {
              data.close();
            }
          }
        }
        material.dispose();
      }
    });
  }
}
