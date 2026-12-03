import { TestBed } from '@angular/core/testing';
import axe from 'axe-core';

import { RiderExperiencePanel } from './rider-experience-panel';

/** Dashboard design tokens (see `ride-dashboard.scss`) the panel paints with. */
const TOKENS = {
  surface: '#1a2130',
  track: '#232c3d',
  text: '#e6eaf2',
  muted: '#9aa6bd',
  accent: '#4aa3ff',
  alert: '#fca24a',
};

/** WCAG relative luminance of a `#rrggbb` colour. */
function luminance(hex: string): number {
  const [r, g, b] = [1, 3, 5].map((i) => {
    const channel = parseInt(hex.slice(i, i + 2), 16) / 255;
    return channel <= 0.03928 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4;
  });
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

/** WCAG contrast ratio between two `#rrggbb` colours. */
function contrast(a: string, b: string): number {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (hi + 0.05) / (lo + 0.05);
}

async function audit(values: (number | null)[]): Promise<axe.Result[]> {
  const fixture = TestBed.createComponent(RiderExperiencePanel);
  const [queue, happiness, intensity, nausea] = values;
  fixture.componentRef.setInput('queueHappiness', queue);
  fixture.componentRef.setInput('riderHappiness', happiness);
  fixture.componentRef.setInput('riderIntensity', intensity);
  fixture.componentRef.setInput('riderNausea', nausea);
  await fixture.whenStable();

  const results = await axe.run(fixture.nativeElement as HTMLElement, {
    resultTypes: ['violations'],
    // Contrast needs real layout/colour, unavailable in jsdom; checked on the tokens below.
    rules: { 'color-contrast': { enabled: false } },
  });
  return results.violations;
}

describe('RiderExperiencePanel accessibility', () => {
  it('has no AXE violations with data', async () => {
    expect(await audit([72.4, 81.6, 64.2, 12.5])).toEqual([]);
  });

  it('has no AXE violations without data', async () => {
    expect(await audit([null, null, null, null])).toEqual([]);
  });

  it('has no AXE violations with a mix of data and no data', async () => {
    expect(await audit([null, 40, 0, 100])).toEqual([]);
  });

  it('meets WCAG AA contrast for text (4.5:1) and bar fills (3:1) on the dashboard tokens', () => {
    for (const text of [TOKENS.text, TOKENS.muted]) {
      expect(contrast(text, TOKENS.surface)).toBeGreaterThanOrEqual(4.5);
    }
    for (const fill of [TOKENS.accent, TOKENS.alert]) {
      expect(contrast(fill, TOKENS.track)).toBeGreaterThanOrEqual(3);
      expect(contrast(fill, TOKENS.surface)).toBeGreaterThanOrEqual(3);
    }
  });
});
