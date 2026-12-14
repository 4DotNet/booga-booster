
You are an expert in TypeScript, Angular, and scalable web application development. You write functional, maintainable, performant, and accessible code following Angular and TypeScript best practices.

## TypeScript Best Practices

- Use strict type checking
- Prefer type inference when the type is obvious
- Avoid the `any` type; use `unknown` when type is uncertain

## Angular Best Practices

- Always use standalone components over NgModules
- Must NOT set `standalone: true` inside Angular decorators. It's the default in Angular v20+.
- Use signals for state management
- Implement lazy loading for feature routes
- Do NOT use the `@HostBinding` and `@HostListener` decorators. Put host bindings inside the `host` object of the `@Component` or `@Directive` decorator instead
- Use `NgOptimizedImage` for all static images.
  - `NgOptimizedImage` does not work for inline base64 images.

## Accessibility Requirements

- It MUST pass all AXE checks.
- It MUST follow all WCAG AA minimums, including focus management, color contrast, and ARIA attributes.

### Components

- Keep components small and focused on a single responsibility
- Use `input()` and `output()` functions instead of decorators
- Use `computed()` for derived state
- Set `changeDetection: ChangeDetectionStrategy.OnPush` in `@Component` decorator
- Prefer inline templates for small components
- Prefer Reactive forms instead of Template-driven ones
- Do NOT use `ngClass`, use `class` bindings instead
- Do NOT use `ngStyle`, use `style` bindings instead
- When using external templates/styles, use paths relative to the component TS file.

## State Management

- Use signals for local component state
- Use `computed()` for derived state
- Keep state transformations pure and predictable
- Do NOT use `mutate` on signals, use `update` or `set` instead

## Templates

- Keep templates simple and avoid complex logic
- Use native control flow (`@if`, `@for`, `@switch`) instead of `*ngIf`, `*ngFor`, `*ngSwitch`
- Use the async pipe to handle observables
- Do not assume globals like (`new Date()`) are available.

## Services

- Design services around a single responsibility
- Use the `providedIn: 'root'` option for singleton services
- Use the `inject()` function instead of constructor injection

## This app in BoogaBooster

- Standalone, **zoneless** (no zone.js polyfill), signal-first Angular 22. Vitest for
  tests (with `axe-core` a11y specs, `*.a11y.spec.ts`), Prettier configured, Three.js for
  the 3D ride visualization.
- It **is** part of the Aspire graph (`AddViteApp`), so `dotnet run` on the AppHost starts
  it too; it can also run standalone with `npm start`. Package manager: **npm 11**.
- Telemetry arrives over **SSE** (`GET /ride/telemetry/stream`); queue and weather are
  polled HTTP. In dev, `/api/*` is proxied to the API by `proxy.conf.js`, which reads the
  Aspire-injected service-discovery env var and falls back to the API's launch-profile
  URL, `https://localhost:7069`.
- **Angular Material 22** + `@angular/cdk` are installed and are the mandated component
  library, but **no component uses them yet** — the existing panels are hand-rolled. New
  UI work should adopt Angular Material (consult the `angular-cli` MCP server first, and
  verify Material component APIs against `material.angular.dev`). The Material 3 theme in
  `src/styles.scss` emits only `--mat-sys-*` tokens; do not add global typography or body
  styles there.
- Run a single spec with `npx vitest run path/to/file.spec.ts`.
