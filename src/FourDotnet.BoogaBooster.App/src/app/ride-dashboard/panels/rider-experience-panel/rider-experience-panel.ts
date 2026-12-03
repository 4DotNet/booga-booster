import { ChangeDetectionStrategy, Component, computed, input, linkedSignal } from '@angular/core';
import { ProgressBar } from 'primeng/progressbar';

import { NoAriaLevel } from './no-aria-level';

/** Upper bound of every bar's scale. */
const SCALE_MAX = 100;

/**
 * Smallest change (in whole points) of any bar, since the last announcement,
 * that is worth re-announcing. Telemetry arrives at 30 Hz; without this a
 * screen reader would be flooded.
 */
export const ANNOUNCE_THRESHOLD = 5;

interface BarView {
  readonly key: string;
  readonly label: string;
  readonly labelId: string;
  /** Whole-number value in [0, 100], or `null` when there is no data. */
  readonly value: number | null;
  /** Screen-reader value text, e.g. "13 out of 100"; `null` when there is no data. */
  readonly valueText: string | null;
}

/** What the live region last announced: the values it was built from, and its text. */
interface Announcement {
  readonly values: readonly (number | null)[];
  readonly text: string;
}

/** Rounds to a whole number and clamps into the 0–100 scale; `null` stays `null`. */
export function toBarValue(value: number | null | undefined): number | null {
  if (value === null || value === undefined || Number.isNaN(value)) {
    return null;
  }
  return Math.min(SCALE_MAX, Math.max(0, Math.round(value)));
}

/**
 * Whether the live region should speak again: any bar moved by at least
 * {@link ANNOUNCE_THRESHOLD} points since the last announcement, or flipped
 * between "no data" and a value.
 */
export function shouldAnnounce(
  last: readonly (number | null)[],
  next: readonly (number | null)[],
): boolean {
  return next.some((value, i) => {
    const before = last[i] ?? null;
    if (value === null || before === null) {
      return value !== before;
    }
    return Math.abs(value - before) >= ANNOUNCE_THRESHOLD;
  });
}

/**
 * Rider Experience panel: four labelled PrimeNG progress bars on a 0–100
 * scale — queue happiness, and the riders' happiness, preferred intensity and
 * nausea. Purely presentational: the averages arrive as inputs, and a `null`
 * input (empty queue / empty ride) swaps its bar for a "No data" message
 * rather than drawing a misleading zero. Each bar is a `progressbar` named by
 * its visible label (`aria-labelledby`) with a "N out of 100" value text.
 * The bars are not live; a visually hidden polite summary is the live region
 * and only changes on a meaningful move (see {@link shouldAnnounce}).
 */
@Component({
  selector: 'bb-rider-experience-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ProgressBar, NoAriaLevel],
  template: `
    <section class="rider-experience" aria-labelledby="rider-experience-heading">
      <h2 id="rider-experience-heading">Rider experience</h2>
      <p class="sr-only announcement" aria-live="polite" aria-atomic="true">
        {{ announcement().text }}
      </p>
      <ul class="bars">
        @for (bar of bars(); track bar.key) {
          <li class="bar" [attr.data-kind]="bar.key">
            <span class="label" [id]="bar.labelId">{{ bar.label }}</span>
            @if (bar.value !== null) {
              <span class="value">{{ bar.value }}<span class="scale"> / 100</span></span>
              <p-progressbar
                class="meter"
                [value]="bar.value"
                [showValue]="false"
                [attr.aria-labelledby]="bar.labelId"
                [attr.aria-valuetext]="bar.valueText"
                bbNoAriaLevel
              />
            } @else {
              <span class="value no-data">No data</span>
            }
          </li>
        }
      </ul>
    </section>
  `,
  styles: `
    .sr-only {
      position: absolute;
      width: 1px;
      height: 1px;
      padding: 0;
      margin: -1px;
      overflow: hidden;
      clip: rect(0, 0, 0, 0);
      white-space: nowrap;
      border: 0;
    }
    .rider-experience {
      display: grid;
      gap: 0.5rem;
    }
    h2 {
      margin: 0;
      font-size: 1rem;
    }
    .bars {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: 0.75rem;
    }
    .bar {
      display: grid;
      grid-template-columns: 1fr auto;
      align-items: baseline;
      gap: 0.25rem 0.5rem;
    }
    .label {
      color: var(--bb-text);
      font-size: 0.875rem;
    }
    .value {
      color: var(--bb-text);
      font-variant-numeric: tabular-nums;
      font-weight: 700;
    }
    .scale {
      color: var(--bb-muted);
      font-weight: 400;
      font-size: 0.75rem;
    }
    .no-data {
      color: var(--bb-muted);
      font-weight: 400;
      font-style: italic;
    }
    .meter {
      grid-column: 1 / -1;
      --p-progressbar-height: 0.6rem;
      --p-progressbar-background: var(--bb-surface-2);
      --p-progressbar-value-background: var(--bb-accent);
    }
    .bar[data-kind='nausea'] .meter {
      --p-progressbar-value-background: var(--bb-alert);
    }
  `,
})
export class RiderExperiencePanel {
  /** Average current happiness of everyone in the queue (0–100), or `null`. */
  readonly queueHappiness = input<number | null>(null);

  /** Average happiness of everyone on the ride (0–100), or `null`. */
  readonly riderHappiness = input<number | null>(null);

  /** Average preferred ride intensity of everyone on the ride (0–100), or `null`. */
  readonly riderIntensity = input<number | null>(null);

  /** Average nausea of everyone on the ride (0–100), or `null`. */
  readonly riderNausea = input<number | null>(null);

  protected readonly bars = computed<readonly BarView[]>(() => [
    this.bar('queue-happiness', 'Queue happiness', this.queueHappiness()),
    this.bar('rider-happiness', 'Rider happiness', this.riderHappiness()),
    this.bar('intensity', 'Rider intensity', this.riderIntensity()),
    this.bar('nausea', 'Rider nausea', this.riderNausea()),
  ]);

  /**
   * The live-region text. Re-derived from the bars only when
   * {@link shouldAnnounce} says a value moved enough; otherwise the previous
   * announcement is kept, so the DOM text (and the screen reader) stays quiet.
   */
  protected readonly announcement = linkedSignal<readonly BarView[], Announcement>({
    source: this.bars,
    computation: (bars, previous) => {
      const values = bars.map((bar) => bar.value);
      if (previous && !shouldAnnounce(previous.value.values, values)) {
        return previous.value;
      }
      const text = bars.map((bar) => `${bar.label}: ${bar.valueText ?? 'no data'}.`).join(' ');
      return { values, text };
    },
  });

  private bar(key: string, label: string, raw: number | null): BarView {
    const value = toBarValue(raw);
    return {
      key,
      label,
      labelId: `rider-experience-${key}-label`,
      value,
      valueText: value === null ? null : `${value} out of ${SCALE_MAX}`,
    };
  }
}
