import { TestBed } from '@angular/core/testing';
import axe from 'axe-core';
import { providePrimeNG } from 'primeng/config';

import { NO_RIDER_EXPERIENCE, RiderExperience } from '../../models/ride.models';
import { RiderExperiencePanel } from './rider-experience-panel';

const POPULATED: RiderExperience = {
  riderCount: 6,
  averageHappiness: 81.6,
  averagePreferredIntensity: 64,
  averageNausea: 12.5,
};

async function audit(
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
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const results = await axe.run(root, {
    resultTypes: ['violations'],
    // Contrast needs real layout/colour, unavailable in jsdom.
    rules: { 'color-contrast': { enabled: false } },
  });
  return { root, violations: results.violations };
}

describe('RiderExperiencePanel accessibility', () => {
  it('has no AXE violations when populated', async () => {
    const { root, violations } = await audit(72.4, POPULATED);

    expect(violations).toEqual([]);
    const texts = Array.from(root.querySelectorAll('[role="progressbar"]')).map((bar) =>
      bar.getAttribute('aria-valuetext'),
    );
    expect(texts).toEqual(['72 percent', '82 percent', '64 percent', '13 percent']);
  });

  it('has no AXE violations when the queue data is unavailable', async () => {
    const { root, violations } = await audit(null, POPULATED, false);

    expect(violations).toEqual([]);
    expect(root.querySelector('[role="progressbar"]')?.getAttribute('aria-valuetext')).toBe(
      'Queue data unavailable',
    );
  });

  it('has no AXE violations when empty', async () => {
    const { root, violations } = await audit(null, NO_RIDER_EXPERIENCE);

    expect(violations).toEqual([]);
    const texts = Array.from(root.querySelectorAll('[role="progressbar"]')).map((bar) =>
      bar.getAttribute('aria-valuetext'),
    );
    expect(texts).toEqual(['No guests waiting', 'No riders', 'No riders', 'No riders']);
  });
});
