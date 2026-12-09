import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ProgressBar } from 'primeng/progressbar';

import { NoAriaLevel } from './no-aria-level';

@Component({
  imports: [ProgressBar, NoAriaLevel],
  template: `<p-progressbar [value]="value()" bbNoAriaLevel />`,
})
class Host {
  readonly value = signal(10);
}

describe('NoAriaLevel', () => {
  it('keeps aria-level absent after the value changes', async () => {
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    await fixture.whenStable();
    const bar = (fixture.nativeElement as HTMLElement).querySelector('p-progressbar');
    expect(bar?.hasAttribute('aria-level')).toBe(false);

    fixture.componentInstance.value.set(55);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(bar?.getAttribute('aria-valuenow')).toBe('55');
    expect(bar?.hasAttribute('aria-level')).toBe(false);
  });
});
