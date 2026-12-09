import { provideHttpClient, withFetch } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { routes } from '../app.routes';
import { QUEUE_SOURCE } from '../queue/data/queue-source';
import { createQueueStatus, FakeQueueSource } from '../queue/testing/fake-queue-source';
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

  it('places the Rider Experience panel directly after the Gondolas panel', () => {
    const fixture = TestBed.createComponent(RideDashboard);
    http.expectOne(TELEMETRY_URL).flush({
      state: 'Idle',
      availableTransitions: [],
    } satisfies RideTelemetryDto);
    fixture.detectChanges();

    const rail = (fixture.nativeElement as HTMLElement).querySelector('.rail-right');
    const panels = Array.from(rail?.querySelectorAll(':scope > .panel') ?? []);
    const index = panels.findIndex((panel) => panel.querySelector('bb-gondola-panel'));

    expect(index).toBeGreaterThanOrEqual(0);
    expect(panels[index + 1].querySelector('bb-rider-experience-panel')).not.toBeNull();
    expect(panels[index + 1].textContent).toContain('Rider Experience');
  });

  it('feeds the panel queue happiness and rider experience', () => {
    queueSource.setStatus('ready');
    queueSource.setQueue(createQueueStatus({ averageHappiness: 72.4 }));
    source.setTelemetry(
      createTelemetry({
        riderExperience: {
          riderCount: 4,
          averageHappiness: 81.6,
          averagePreferredIntensity: 64,
          averageNausea: 12.5,
        },
      }),
    );
    const fixture = TestBed.createComponent(RideDashboard);
    http.expectOne(TELEMETRY_URL).flush({
      state: 'Idle',
      availableTransitions: [],
    } satisfies RideTelemetryDto);
    fixture.detectChanges();

    const panel = (fixture.nativeElement as HTMLElement).querySelector('bb-rider-experience-panel');
    const readings = Array.from(panel?.querySelectorAll('.reading') ?? []).map((el) =>
      el.textContent?.trim(),
    );
    expect(readings).toEqual(['72 %', '82 %', '64 %', '13 %']);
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
});
