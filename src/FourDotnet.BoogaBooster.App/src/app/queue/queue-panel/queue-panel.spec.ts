import { TestBed } from '@angular/core/testing';

import { QUEUE_SOURCE } from '../data/queue-source';
import { FakeQueueSource, createQueueStatus } from '../testing/fake-queue-source';
import { QueuePanel } from './queue-panel';

describe('QueuePanel', () => {
  let source: FakeQueueSource;

  function render(): HTMLElement {
    TestBed.configureTestingModule({
      providers: [{ provide: QUEUE_SOURCE, useValue: source }],
    });
    const fixture = TestBed.createComponent(QueuePanel);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  /** The value shown in the `<dd>` paired with the `<dt>` labelled `label`. */
  function metric(el: HTMLElement, label: string): string | undefined {
    const term = Array.from(el.querySelectorAll('dt')).find(
      (dt) => dt.textContent?.trim() === label,
    );
    return term?.nextElementSibling?.textContent?.trim();
  }

  beforeEach(() => {
    source = new FakeQueueSource();
  });

  it('shows a loading message before the first load', () => {
    const el = render();

    expect(el.textContent).toContain('Loading queue');
  });

  it('shows an unavailable message on error', () => {
    source.setStatus('error');

    const el = render();

    expect(el.textContent).toContain('Queue unavailable');
    expect(el.textContent).not.toContain('Single riders');
  });

  it('renders the group and people counts once ready', () => {
    source.setStatus('ready');
    source.setQueue(
      createQueueStatus({ groupCount: 12, peopleWaiting: 34, singleRidersWaiting: 5 }),
    );

    const el = render();

    // Each figure must sit in the <dd> paired with its own label, not merely
    // appear somewhere in the panel (the summary repeats the numbers).
    expect(metric(el, 'Groups queued')).toBe('12');
    expect(metric(el, 'People in groups')).toBe('34');
    expect(metric(el, 'Single riders')).toBe('5');
    expect(el.textContent).toContain('5 single riders waiting');
  });

  it('pluralizes a single group, person and single rider correctly', () => {
    source.setStatus('ready');
    source.setQueue(createQueueStatus({ groupCount: 1, peopleWaiting: 1, singleRidersWaiting: 1 }));

    const text = render().textContent ?? '';

    expect(text).toContain('1 group queued');
    expect(text).not.toContain('1 groups queued');
    expect(text).toContain('1 person waiting');
    expect(text).not.toContain('1 people waiting');
    expect(text).toContain('1 single rider');
    expect(text).not.toContain('1 single riders');
  });
});
