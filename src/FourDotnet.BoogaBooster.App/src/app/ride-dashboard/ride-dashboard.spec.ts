import { provideHttpClient, withFetch } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { routes } from '../app.routes';
import { QUEUE_SOURCE } from '../queue/data/queue-source';
import { FakeQueueSource, createQueueStatus } from '../queue/testing/fake-queue-source';
import { WEATHER_SOURCE } from '../weather/data/weather-source';
import { FakeWeatherSource } from '../weather/testing/fake-weather-source';
import { RIDE_TELEMETRY_SOURCE } from './data/ride-telemetry-source';
import { RideTelemetryDto } from './models/ride.models';
import { RideDashboard } from './ride-dashboard';
import {
  createGondolas,
  createTelemetry,
  FakeRideTelemetrySource,
} from './testing/fake-ride-telemetry-source';

const TELEMETRY_URL = '/api/ride/telemetry';

describe('RideDashboard', () => {
  let source: FakeRideTelemetrySource;
  let queueSource: FakeQueueSource;
  let http: HttpTestingController;

  beforeEach(() => {
    source = new FakeRideTelemetrySource();
    queueSource = new FakeQueueSource();
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(withFetch()),
        provideHttpClientTesting(),
        { provide: RIDE_TELEMETRY_SOURCE, useValue: source },
        { provide: WEATHER_SOURCE, useValue: new FakeWeatherSource() },
        { provide: QUEUE_SOURCE, useValue: queueSource },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  it('renders the dashboard on the default route', async () => {
    const harness = await RouterTestingHarness.create();
    const component = await harness.navigateByUrl('/', RideDashboard);
    http
      .expectOne(TELEMETRY_URL)
      .flush({ state: 'Idle', availableTransitions: ['Loading'] } satisfies RideTelemetryDto);

    expect(component).toBeInstanceOf(RideDashboard);
    expect(harness.routeNativeElement?.querySelector('bb-ride-visualization')).not.toBeNull();
  });

  it('redirects an unknown route to the dashboard', async () => {
    const harness = await RouterTestingHarness.create();
    const component = await harness.navigateByUrl('/does-not-exist', RideDashboard);
    http
      .expectOne(TELEMETRY_URL)
      .flush({ state: 'Idle', availableTransitions: ['Loading'] } satisfies RideTelemetryDto);

    expect(component).toBeInstanceOf(RideDashboard);
  });

  it('summary reflects lifecycle state, occupancy and security', () => {
    source.setTelemetry(createTelemetry({ gondolas: createGondolas(10) }));
    const fixture = TestBed.createComponent(RideDashboard);
    http.expectOne(TELEMETRY_URL).flush({
      state: 'Started',
      availableTransitions: ['Stopping', 'EmergencyStop'],
    } satisfies RideTelemetryDto);
    fixture.detectChanges();
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';

    expect(text).toContain('Started');
    expect(text).toContain('20');
    expect(text).toContain('Secured');
  });

  describe('rider experience panel', () => {
    function render(): HTMLElement {
      const fixture = TestBed.createComponent(RideDashboard);
      http.expectOne(TELEMETRY_URL).flush({
        state: 'Started',
        availableTransitions: [],
      } satisfies RideTelemetryDto);
      fixture.detectChanges();
      return fixture.nativeElement as HTMLElement;
    }

    it('sits in its own panel directly after the gondola panel', () => {
      const root = render();
      const gondolaPanel = root.querySelector('bb-gondola-panel')?.closest('.panel');
      const next = gondolaPanel?.nextElementSibling;

      expect(next?.classList.contains('panel')).toBe(true);
      expect(next?.querySelector('bb-rider-experience-panel')).not.toBeNull();
      expect(next?.parentElement?.getAttribute('aria-label')).toBe('Telemetry');
    });

    it('binds queue happiness and the ride averages', () => {
      queueSource.setQueue(createQueueStatus({ averageHappiness: 72.4 }));
      source.setTelemetry(
        createTelemetry({
          riderExperience: {
            riderCount: 2,
            averageHappiness: 81.6,
            averagePreferredRideIntensity: 64.2,
            averageNausea: 12.5,
          },
        }),
      );
      const root = render();
      const nowOf = (label: string) =>
        Array.from(root.querySelectorAll('bb-rider-experience-panel .bar'))
          .find((bar) => bar.textContent?.includes(label))
          ?.querySelector('[role="progressbar"]')
          ?.getAttribute('aria-valuenow');

      expect(nowOf('Queue happiness')).toBe('72');
      expect(nowOf('Rider happiness')).toBe('82');
      expect(nowOf('Rider intensity')).toBe('64');
      expect(nowOf('Rider nausea')).toBe('13');
    });

    it('shows no data for an empty queue and an empty ride', () => {
      queueSource.setQueue(createQueueStatus({ peopleWaiting: 0, averageHappiness: null }));
      const root = render();

      expect(root.querySelectorAll('bb-rider-experience-panel [role="progressbar"]')).toHaveLength(
        0,
      );
      expect(root.querySelectorAll('bb-rider-experience-panel .no-data')).toHaveLength(4);
    });
  });
});
