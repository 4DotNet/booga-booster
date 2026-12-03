import type { Object3D } from 'three';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';

/**
 * The designed ride as a web model, exported from `designs/3d/ride-design.blend`
 * by `designs/3d/export_web_model.py`. Relative, so it resolves against the
 * app's base href.
 */
export const RIDE_MODEL_URL = '3dmodels/booga-booster.glb';

/** Fetches and parses a model, resolving to its root scene node. */
export type ModelLoader = (url: string) => Promise<Object3D>;

/** The production loader: three.js's glTF loader. */
export const gltfModelLoader: ModelLoader = (url) =>
  new GLTFLoader().loadAsync(url).then((gltf) => gltf.scene);

/**
 * Loads the ride model. The visualization is decorative, so a model that
 * cannot be fetched or parsed must never surface as an error to the operator:
 * the failure is logged and the promise resolves to `null`, leaving the scene
 * empty.
 */
export async function loadRideModel(
  load: ModelLoader = gltfModelLoader,
  url: string = RIDE_MODEL_URL,
): Promise<Object3D | null> {
  try {
    return await load(url);
  } catch (error) {
    console.warn(`[ride-visualization] the ride model ${url} could not be loaded`, error);
    return null;
  }
}
