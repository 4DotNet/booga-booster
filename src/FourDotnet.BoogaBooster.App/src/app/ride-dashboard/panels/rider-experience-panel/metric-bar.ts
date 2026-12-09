import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ProgressBar } from 'primeng/progressbar';

import { NoAriaLevel } from './no-aria-level';

/** Rounds a 0-100 metric to a whole-number percentage, clamped into range. */
export function toPercent(value: number): number {
  return Math.min(100, Math.max(0, Math.round(value)));
}

/** The text form of a metric: "<n> percent", or the empty text when there is no value. */
export function formatValueText(value: number | null, emptyText: string): string {
  return value === null ? emptyText : `${toPercent(value)} percent`;
}

/**
 * One labelled 0-100 progress bar. A `null` value renders the explicit empty
 * text instead of "0 %". The bar's accessible name is its label and its value
 * is announced as "<n> percent" (or the empty text); the number is also shown
 * as text, so colour is never the only carrier of the value.
 */
@Component({
  selector: 'bb-metric-bar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ProgressBar, NoAriaLevel],
  host: { class: 'metric' },
  template: `
    <span class="label" [id]="labelId()">{{ label() }}</span>
    <p-progressbar
      [value]="percent() ?? 0"
      [showValue]="false"
      [attr.aria-labelledby]="labelId()"
      [attr.aria-valuetext]="valueText()"
      [dt]="tokens"
      bbNoAriaLevel
    />
    <span class="reading" [class.empty]="percent() === null">{{ reading() }}</span>
  `,
  styles: `
    :host {
      display: grid;
      grid-template-columns: 1fr auto;
      grid-template-areas:
        'label reading'
        'bar bar';
      align-items: baseline;
      gap: 0.25rem 0.5rem;
    }
    .label {
      grid-area: label;
      font-size: 0.85rem;
    }
    p-progressbar {
      grid-area: bar;
    }
    .reading {
      grid-area: reading;
      font-variant-numeric: tabular-nums;
      font-weight: 700;
      font-size: 0.85rem;
    }
    .reading.empty {
      font-weight: 400;
      color: var(--bb-muted);
    }
  `,
})
export class MetricBar {
  readonly label = input.required<string>();
  /** The 0-100 value, or `null` when there is nothing to measure. */
  readonly value = input.required<number | null>();
  /** Shown instead of a percentage when `value` is `null`. */
  readonly emptyText = input.required<string>();

  protected readonly tokens = {
    background: 'var(--bb-surface-2)',
    height: '0.6rem',
    value: { background: 'var(--bb-accent)' },
  };

  protected readonly percent = computed(() => {
    const value = this.value();
    return value === null ? null : toPercent(value);
  });
  protected readonly labelId = computed(
    () => `bb-metric-${this.label().toLowerCase().replace(/\W+/g, '-')}`,
  );
  protected readonly reading = computed(() => {
    const percent = this.percent();
    return percent === null ? this.emptyText() : `${percent} %`;
  });
  protected readonly valueText = computed(() => formatValueText(this.value(), this.emptyText()));
}
