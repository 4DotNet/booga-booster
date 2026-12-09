import { Directive, ElementRef, afterEveryRender, inject } from '@angular/core';

/**
 * Works around PrimeNG ProgressBar's `[attr.aria-level]` host binding, which sets
 * `aria-level="<n>%"` on a `role="progressbar"` element where it is neither allowed nor
 * valid (AXE `aria-allowed-attr` / `aria-valid-attr-value`). The host binding cannot be
 * overridden from a template, so this directive strips the attribute after every render.
 * The value stays available through `aria-valuenow` and `aria-valuetext`.
 *
 * Remove this directive once the issue is fixed upstream in PrimeNG.
 */
@Directive({ selector: 'p-progressbar[bbNoAriaLevel]' })
export class NoAriaLevel {
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  constructor() {
    afterEveryRender({ write: () => this.element.removeAttribute('aria-level') });
  }
}
