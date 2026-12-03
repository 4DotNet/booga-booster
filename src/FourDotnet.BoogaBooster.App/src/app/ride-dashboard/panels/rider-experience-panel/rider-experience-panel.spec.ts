import { ComponentFixture, TestBed } from '@angular/core/testing';

import { RiderExperiencePanel, toBarValue } from './rider-experience-panel';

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

    const fill = barFor('Queue happiness')?.querySelector<HTMLElement>('.p-progressbar-value');
    expect(fill?.style.width).toBe('72%');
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

  it('wraps the rows in a polite live region', async () => {
    await fixture.whenStable();
    const region = el.querySelector('section');

    expect(region?.getAttribute('aria-live')).toBe('polite');
    expect(region?.getAttribute('aria-labelledby')).toBe('rider-experience-heading');
  });
});
