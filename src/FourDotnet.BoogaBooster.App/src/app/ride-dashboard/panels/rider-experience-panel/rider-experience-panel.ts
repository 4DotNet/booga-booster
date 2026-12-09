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
import { MetricBar, formatValueText } from './metric-bar';

/** Minimum gap between two screen-reader announcements, in milliseconds. */
export const ANNOUNCE_INTERVAL_MS = 5000;

interface Metric {
  readonly label: string;
  readonly value: number | null;
  readonly emptyText: string;
}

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
      @for (metric of metrics(); track metric.label) {
        <bb-metric-bar
          [label]="metric.label"
          [value]="metric.value"
          [emptyText]="metric.emptyText"
        />
      }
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
  /** Whether the queue status is loaded; `false` while loading or after a failed load. */
  readonly queueAvailable = input.required<boolean>();
  readonly riderExperience = input.required<RiderExperience>();

  private readonly destroyRef = inject(DestroyRef);
  private readonly announcementSignal = signal('');
  private timer: ReturnType<typeof setTimeout> | null = null;
  private latest = '';

  /** The throttled text read out by the live region. */
  protected readonly announcement = this.announcementSignal.asReadonly();

  protected readonly metrics = computed<readonly Metric[]>(() => {
    const rider = this.riderExperience();
    const available = this.queueAvailable();
    return [
      {
        label: 'Queue happiness',
        value: available ? this.queueHappiness() : null,
        emptyText: available ? 'No guests waiting' : 'Queue data unavailable',
      },
      { label: 'Rider happiness', value: rider.averageHappiness, emptyText: 'No riders' },
      { label: 'Rider intensity', value: rider.averagePreferredIntensity, emptyText: 'No riders' },
      { label: 'Rider nausea', value: rider.averageNausea, emptyText: 'No riders' },
    ];
  });

  private readonly summary = computed(
    () =>
      this.metrics()
        .map((metric) => `${metric.label} ${formatValueText(metric.value, metric.emptyText)}`)
        .join('. ') + '.',
  );

  constructor() {
    effect(() => {
      const text = this.summary();
      untracked(() => this.announce(text));
    });
    this.destroyRef.onDestroy(() => {
      if (this.timer !== null) {
        clearTimeout(this.timer);
      }
    });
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
