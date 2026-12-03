import { ComponentFixture, TestBed } from '@angular/core/testing';

import { RiderExperiencePanel, shouldAnnounce, toBarValue } from './rider-experience-panel';

describe('toBarValue', () => {
  it('rounds to a whole number', () => {
    expect(toBarValue(72.4)).toBe(72);
    expect(toBarValue(12.5)).toBe(13);
  });

  it('clamps into 0–100', () => {
    expect(toBarValue(-4)).toBe(0);
    expect(toBarValue(130)).toBe(100);
  });

  it('keeps null (and NaN) as no data', () => {
    expect(toBarValue(null)).toBeNull();
    expect(toBarValue(Number.NaN)).toBeNull();
  });
});

describe('RiderExperiencePanel', () => {
  let fixture: ComponentFixture<RiderExperiencePanel>;
  let el: HTMLElement;

  const bars = () => Array.from(el.querySelectorAll<HTMLElement>('.bar'));
  const barFor = (label: string) => bars().find((b) => b.textContent?.includes(label));

  async function render(values: {
    queueHappiness: number | null;
    riderHappiness: number | null;
    riderIntensity: number | null;
    riderNausea: number | null;
  }): Promise<void> {
    fixture.componentRef.setInput('queueHappiness', values.queueHappiness);
    fixture.componentRef.setInput('riderHappiness', values.riderHappiness);
    fixture.componentRef.setInput('riderIntensity', values.riderIntensity);
    fixture.componentRef.setInput('riderNausea', values.riderNausea);
    await fixture.whenStable();
  }

  beforeEach(() => {
    fixture = TestBed.createComponent(RiderExperiencePanel);
    el = fixture.nativeElement as HTMLElement;
  });

  it('shows four labelled bars filled to the rounded averages', async () => {
    await render({
      queueHappiness: 72.4,
      riderHappiness: 81.6,
      riderIntensity: 64.2,
      riderNausea: 12.5,
    });

    expect(bars().map((b) => b.querySelector('.label')?.textContent)).toEqual([
      'Queue happiness',
      'Rider happiness',
      'Rider intensity',
      'Rider nausea',
    ]);
    const nowOf = (label: string) =>
      barFor(label)?.querySelector('[role="progressbar"]')?.getAttribute('aria-valuenow');
    expect(nowOf('Queue happiness')).toBe('72');
    expect(nowOf('Rider happiness')).toBe('82');
    expect(nowOf('Rider intensity')).toBe('64');
    expect(nowOf('Rider nausea')).toBe('13');
    expect(barFor('Rider nausea')?.querySelector('.value')?.textContent).toContain('13');
  });

  it('names each bar from its visible label with an "N out of 100" value text', async () => {
    await render({
      queueHappiness: 50,
      riderHappiness: 50,
      riderIntensity: 50,
      riderNausea: 12.5,
    });

    const bar = barFor('Rider nausea')?.querySelector('[role="progressbar"]');
    const labelledBy = bar?.getAttribute('aria-labelledby') ?? '';
    expect(el.querySelector(`#${labelledBy}`)?.textContent).toBe('Rider nausea');
    expect(bar?.getAttribute('aria-valuetext')).toBe('13 out of 100');
  });

  it('draws the fill to the value', async () => {
    await render({ queueHappiness: 72.4, riderHappiness: 0, riderIntensity: 0, riderNausea: 0 });

    const bar = barFor('Queue happiness')?.querySelector('[role="progressbar"]');
    expect(bar?.getAttribute('aria-valuenow')).toBe('72');
    expect(bar?.getAttribute('aria-valuemax')).toBe('100');
  });

  it('never leaves an aria-level on the progressbars, on first render or after a change', async () => {
    const levels = () =>
      Array.from(el.querySelectorAll('[role="progressbar"]')).map((b) =>
        b.hasAttribute('aria-level'),
      );

    await render({ queueHappiness: 10, riderHappiness: 20, riderIntensity: 30, riderNausea: 40 });
    expect(levels()).toEqual([false, false, false, false]);

    await render({ queueHappiness: 55, riderHappiness: 66, riderIntensity: 77, riderNausea: 88 });
    expect(levels()).toEqual([false, false, false, false]);
  });

  it('replaces a bar with "No data" when its value is null, but keeps zero as a bar', async () => {
    await render({
      queueHappiness: null,
      riderHappiness: null,
      riderIntensity: null,
      riderNausea: 0,
    });

    expect(el.querySelectorAll('[role="progressbar"]')).toHaveLength(1);
    expect(barFor('Queue happiness')?.textContent).toContain('No data');
    expect(barFor('Rider nausea')?.querySelector('[role="progressbar"]')).not.toBeNull();
  });

  describe('live region', () => {
    const region = () => el.querySelector('[aria-live]');
    const all = (v: number | null) => ({
      queueHappiness: v,
      riderHappiness: v,
      riderIntensity: v,
      riderNausea: v,
    });

    it('is a single polite, visually hidden summary; the bars are not live', async () => {
      await render(all(50));

      expect(el.querySelectorAll('[aria-live]')).toHaveLength(1);
      expect(region()?.getAttribute('aria-live')).toBe('polite');
      expect(region()?.classList.contains('sr-only')).toBe(true);
      expect(el.querySelector('section')?.hasAttribute('aria-live')).toBe(false);
      expect(region()?.textContent).toContain('Rider nausea: 50 out of 100.');
    });

    it('stays unchanged for small moves and speaks again at 5 points', async () => {
      await render(all(50));
      const first = region()?.textContent;

      await render(all(52));
      await render(all(54));
      expect(region()?.textContent).toBe(first);
      // The bars themselves still follow the data.
      expect(barFor('Rider nausea')?.querySelector('[role="progressbar"]')?.getAttribute('aria-valuenow')).toBe('54');

      await render(all(55));
      expect(region()?.textContent).toContain('Rider nausea: 55 out of 100.');
      expect(region()?.textContent).not.toBe(first);
    });

    it('measures the threshold from the last announcement, not the last frame', async () => {
      await render(all(50));
      await render(all(53));
      await render(all(56)); // 6 from the announced 50
      expect(region()?.textContent).toContain('56 out of 100');
    });

    it('speaks on a no-data <-> value transition, even for a tiny change', async () => {
      await render(all(50));
      await render({ ...all(50), riderNausea: null });
      expect(region()?.textContent).toContain('Rider nausea: no data.');

      await render(all(50));
      expect(region()?.textContent).toContain('Rider nausea: 50 out of 100.');
    });
  });
});

describe('shouldAnnounce', () => {
  it('is false for no change and for sub-threshold change', () => {
    expect(shouldAnnounce([50, null], [50, null])).toBe(false);
    expect(shouldAnnounce([50, 10], [54, 6])).toBe(false);
  });

  it('is true at the threshold in either direction', () => {
    expect(shouldAnnounce([50], [55])).toBe(true);
    expect(shouldAnnounce([50], [45])).toBe(true);
  });

  it('is true when a value appears or disappears', () => {
    expect(shouldAnnounce([null], [0])).toBe(true);
    expect(shouldAnnounce([0], [null])).toBe(true);
  });
});
