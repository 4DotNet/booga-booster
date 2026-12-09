import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';

import { RiderExperience } from '../../models/ride.models';
import { MetricBar, toPercent } from './metric-bar';

/** Minimum gap between two screen-reader announcements, in milliseconds. */
export const ANNOUNCE_INTERVAL_MS = 5000;

/**
 * Presentational panel: how happy the queue is and how the riders on board
 * feel. Four labelled bars (queue happiness, rider happiness, rider intensity,
 * rider nausea). A visually hidden polite live region summarises the values
 * and is throttled, because telemetry arrives many times per second.
 */
@Component({
  selector: 'bb-rider-experience-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MetricBar],
  template: `
    <section class="experience" aria-labelledby="experience-heading">
      <h2 id="experience-heading">Rider Experience</h2>
      <bb-metric-bar
        label="Queue happiness"
        emptyText="No guests waiting"
        [value]="queueHappiness()"
      />
      <bb-metric-bar
        label="Rider happiness"
        emptyText="No riders"
        [value]="riderExperience().averageHappiness"
      />
      <bb-metric-bar
        label="Rider intensity"
        emptyText="No riders"
        [value]="riderExperience().averagePreferredIntensity"
      />
      <bb-metric-bar
        label="Rider nausea"
        emptyText="No riders"
        [value]="riderExperience().averageNausea"
      />
      <p class="sr-only" role="status" aria-live="polite">{{ announcement() }}</p>
    </section>
  `,
  styles: `
    .experience {
      display: grid;
      gap: 0.75rem;
    }
    h2 {
      margin: 0;
      font-size: 1rem;
    }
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
  `,
})
export class RiderExperiencePanel {
  /** Average happiness of the queue (0-100); `null` when nobody is waiting. */
  readonly queueHappiness = input.required<number | null>();
  readonly riderExperience = input.required<RiderExperience>();

  private readonly destroyRef = inject(DestroyRef);
  private readonly announcementSignal = signal('');
  private timer: ReturnType<typeof setTimeout> | null = null;
  private latest = '';

  /** The throttled text read out by the live region. */
  protected readonly announcement = this.announcementSignal.asReadonly();

  private readonly summary = computed(() => {
    const rider = this.riderExperience();
    const queue = describe('Queue happiness', this.queueHappiness(), 'no guests waiting');
    const riders = [
      describe('Rider happiness', rider.averageHappiness, 'no riders'),
      describe('Rider intensity', rider.averagePreferredIntensity, 'no riders'),
      describe('Rider nausea', rider.averageNausea, 'no riders'),
    ];
    return [queue, ...riders].join('. ') + '.';
  });

  constructor() {
    effect(() => {
      const text = this.summary();
      untracked(() => this.announce(text));
    });
    this.destroyRef.onDestroy(() => this.timer !== null && clearTimeout(this.timer));
  }

  /** Announces at once if idle, otherwise keeps only the latest text for the next window. */
  private announce(text: string): void {
    this.latest = text;
    if (this.timer !== null) {
      return;
    }
    this.announcementSignal.set(text);
    this.timer = setTimeout(() => {
      this.timer = null;
      if (this.latest !== this.announcementSignal()) {
        this.announce(this.latest);
      }
    }, ANNOUNCE_INTERVAL_MS);
  }
}

function describe(label: string, value: number | null, empty: string): string {
  return `${label} ${value === null ? empty : `${toPercent(value)} percent`}`;
}
