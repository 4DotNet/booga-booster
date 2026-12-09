import { Directive, ElementRef, afterEveryRender, inject } from '@angular/core';

/**
 * PrimeNG's ProgressBar host sets `aria-level="<n>%"`, which is not a valid
 * attribute for `role="progressbar"` (AXE `aria-allowed-attr` / `aria-valid-attr-value`).
 * The host binding cannot be overridden from a template, so this directive strips
 * the attribute after every render. The value stays available through
 * `aria-valuenow` and `aria-valuetext`.
 */
@Directive({ selector: 'p-progressbar[bbNoAriaLevel]' })
export class NoAriaLevel {
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  constructor() {
    afterEveryRender(() => this.element.removeAttribute('aria-level'));
  }
}
