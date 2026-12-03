import { Group } from 'three';

import { RIDE_MODEL_URL, loadRideModel } from './ride-model';

describe('loadRideModel', () => {
  afterEach(() => vi.restoreAllMocks());

  it('loads the ride model from its default URL', async () => {
    const scene = new Group();
    const load = vi.fn().mockResolvedValue(scene);

    await expect(loadRideModel(load)).resolves.toBe(scene);
    expect(load).toHaveBeenCalledWith(RIDE_MODEL_URL);
  });

  it('resolves to null instead of throwing when the model cannot be fetched or parsed', async () => {
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    const load = vi.fn().mockRejectedValue(new Error('404'));

    await expect(loadRideModel(load, 'missing.glb')).resolves.toBeNull();
    expect(warn).toHaveBeenCalledOnce();
  });

  it('treats a loader that throws synchronously the same way', async () => {
    vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    const load = () => {
      throw new SyntaxError('bad glTF');
    };

    await expect(loadRideModel(load)).resolves.toBeNull();
  });
});
