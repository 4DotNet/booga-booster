import { TestBed } from '@angular/core/testing';
import { providePrimeNG } from 'primeng/config';

import { NO_RIDER_EXPERIENCE, RiderExperience } from '../../models/ride.models';
import { ANNOUNCE_INTERVAL_MS, RiderExperiencePanel } from './rider-experience-panel';

const POPULATED: RiderExperience = {
  riderCount: 6,
  averageHappiness: 81.6,
  averagePreferredIntensity: 64.0,
  averageNausea: 12.5,
};

function render(
  queueHappiness: number | null,
  riderExperience: RiderExperience,
  queueAvailable = true,
) {
  TestBed.configureTestingModule({ providers: [providePrimeNG()] });
  const fixture = TestBed.createComponent(RiderExperiencePanel);
  fixture.componentRef.setInput('queueHappiness', queueHappiness);
  fixture.componentRef.setInput('queueAvailable', queueAvailable);
  fixture.componentRef.setInput('riderExperience', riderExperience);
  fixture.detectChanges();
  return fixture;
}

function bars(root: HTMLElement): HTMLElement[] {
  return Array.from(root.querySelectorAll<HTMLElement>('[role="progressbar"]'));
}

function readings(root: HTMLElement): string[] {
  return Array.from(root.querySelectorAll('.reading')).map((el) => el.textContent?.trim() ?? '');
}

describe('RiderExperiencePanel', () => {
  afterEach(() => vi.useRealTimers());

  it('shows four labelled bars in order', () => {
    const root = render(72.4, POPULATED).nativeElement as HTMLElement;

    const labels = Array.from(root.querySelectorAll('.label')).map((el) => el.textContent?.trim());
    expect(labels).toEqual([
      'Queue happiness',
      'Rider happiness',
      'Rider intensity',
      'Rider nausea',
    ]);
    expect(bars(root)).toHaveLength(4);
  });

  it('rounds values to whole-number percentages', () => {
    const root = render(72.4, POPULATED).nativeElement as HTMLElement;

    expect(readings(root)).toEqual(['72 %', '82 %', '64 %', '13 %']);
    expect(bars(root).map((bar) => bar.getAttribute('aria-valuenow'))).toEqual([
      '72',
      '82',
      '64',
      '13',
    ]);
  });

  it('gives each bar its label as name and a value in percent', () => {
    const root = render(72.4, POPULATED).nativeElement as HTMLElement;
    const nausea = bars(root)[3];

    const nameId = nausea.getAttribute('aria-labelledby') ?? '';
    expect(root.querySelector(`#${nameId}`)?.textContent?.trim()).toBe('Rider nausea');
    expect(nausea.getAttribute('aria-valuetext')).toBe('13 percent');
  });

  it('shows "No riders" instead of 0 % when the ride is empty', () => {
    const root = render(72.4, NO_RIDER_EXPERIENCE).nativeElement as HTMLElement;

    expect(readings(root)).toEqual(['72 %', 'No riders', 'No riders', 'No riders']);
    expect(root.textContent).not.toContain('0 %');
  });

  it('shows "No guests waiting" instead of 0 % when the queue is empty', () => {
    const root = render(null, POPULATED).nativeElement as HTMLElement;

    expect(readings(root)[0]).toBe('No guests waiting');
    expect(bars(root)[0].getAttribute('aria-valuetext')).toBe('No guests waiting');
  });

  it('shows "Queue data unavailable" when the queue is not loaded, never "No guests waiting"', () => {
    const root = render(null, POPULATED, false).nativeElement as HTMLElement;

    expect(readings(root)[0]).toBe('Queue data unavailable');
    expect(bars(root)[0].getAttribute('aria-valuetext')).toBe('Queue data unavailable');
    expect(root.textContent).not.toContain('No guests waiting');
  });

  it('follows new telemetry without a reload', () => {
    const fixture = render(72.4, POPULATED);
    fixture.componentRef.setInput('riderExperience', { ...POPULATED, averageNausea: 40.2 });
    fixture.detectChanges();

    expect(readings(fixture.nativeElement as HTMLElement)[3]).toBe('40 %');
  });

  it('throttles the live-region announcement', async () => {
    vi.useFakeTimers();
    const fixture = render(72.4, POPULATED);
    const status = () =>
      (fixture.nativeElement as HTMLElement).querySelector('[role="status"]')?.textContent;
    await fixture.whenStable();
    fixture.detectChanges();
    expect(status()).toContain('Rider nausea 13 percent');

    fixture.componentRef.setInput('riderExperience', { ...POPULATED, averageNausea: 40.2 });
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(status()).toContain('Rider nausea 13 percent');

    await vi.advanceTimersByTimeAsync(ANNOUNCE_INTERVAL_MS);
    fixture.detectChanges();
    expect(status()).toContain('Rider nausea 40 percent');
  });

  it('leaves no pending timer once destroyed inside the throttle window', async () => {
    vi.useFakeTimers();
    const fixture = render(72.4, POPULATED);
    await fixture.whenStable();
    fixture.componentRef.setInput('riderExperience', { ...POPULATED, averageNausea: 40.2 });
    fixture.detectChanges();
    await fixture.whenStable();
    expect(vi.getTimerCount()).toBeGreaterThan(0);

    fixture.destroy();

    expect(vi.getTimerCount()).toBe(0);
  });
});
