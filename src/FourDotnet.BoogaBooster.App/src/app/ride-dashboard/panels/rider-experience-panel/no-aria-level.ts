import { Directive, ElementRef, afterEveryRender, inject } from '@angular/core';

/**
 * WORKAROUND for primeng 22.0.0-rc.1 — delete once PrimeNG 22 GA no longer
 * emits the attribute (re-check axe `aria-valid-attr-value` without it).
 *
 * PrimeNG's progressbar host stamps `aria-level="72%"`, which is not a valid
 * ARIA value and means nothing on a progressbar. A host binding cannot beat
 * the component's own, so this directive strips the attribute after every
 * render instead.
 */
@Directive({ selector: 'p-progressbar[bbNoAriaLevel]' })
export class NoAriaLevel {
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  constructor() {
    afterEveryRender(() => this.element.removeAttribute('aria-level'));
  }
}
