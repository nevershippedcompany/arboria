# Genealogie.Web

The .NET host of the Angular client. The host only serves the client and its runtime configuration
(`/config.json`); the application itself lives in `ClientApp/` (Angular 22, zoneless, standalone components).

## State management: NgRx SignalStore

The Angular application manages its state with **NgRx SignalStore** (`@ngrx/signals`).

- **State lives in stores, not in components.** Anything shared between pages, persisted, or loaded from the
  API belongs to a store created with `signalStore(...)`. A component only keeps what is local to its view,
  such as the values of its own form.
- **One store per feature**, next to the feature it serves (for example `src/app/auth/auth.store.ts`), and
  `providedIn: 'root'` when the state outlives a page.
- **Components read signals and call methods.** They never patch a store's state; only the store's own
  methods do, with `patchState`.
- **API calls go through the store.** A store method triggers the call with `rxMethod` and handles both
  outcomes with `tapResponse` from `@ngrx/operators`. HTTP details stay in an API service (`*-api.ts`) that
  the store injects.
- **Derived values are `withComputed`**; initialisation from storage or elsewhere is `withHooks`.
- **Stores are tested through their public signals and methods**, with hand-written fakes for their
  dependencies (see `src/app/auth/auth.store.spec.ts`), not with mocks of NgRx itself.
- `@ngrx/*` versions follow Angular's major version: upgrade them together.

## Forms: Signal Forms

Forms use **Signal Forms** (`@angular/forms/signals`), not reactive or template-driven forms.

- The model is a `signal`, turned into a field tree with `form(model, schema, { submission: { action } })`.
- Validation rules are declared in the schema (`required`, `email`, `maxLength`, `pattern`, …), never checked
  by hand in the component.
- Bind the `<form>` with `[formRoot]` and each input with `[formField]`. `submit` marks every field as touched
  and runs the `action` only when the form is valid.
- The `action` hands the value to a store method; it holds no business logic and no HTTP call.
- Show a field's error with its signals: `field().touched() && field().invalid()`.

## Styling: Tailwind CSS

The application is styled with **Tailwind CSS** (v4, through PostCSS). There is no SCSS and components have no
stylesheet of their own.

- Style with utility classes in the templates; a component's host element is styled through `host: { class }`.
- Use the semantic colours defined in `src/tailwind.css` (`bg-page`, `bg-surface`, `text-ink`, `text-muted`,
  `border-line`, `bg-accent`, `text-on-accent`, `text-danger`, `text-good`, `text-watch`, `bg-pond`, `bg-essential`,
  `bg-discretionary`, `bg-saved`…), never raw palette colours. They switch to dark mode on their own with
  `prefers-color-scheme`, so no `dark:` variant is needed for them.
- Text is set in Lexend (`font-sans`), titles and large figures in Bricolage Grotesque (`font-display`, given to
  `h1`–`h3`). Both are served with the application from `@fontsource-variable` packages, never from a font CDN.
- A combination repeated across components (`panel`, `input`, `button`, `button-link`, `pill`) is declared once in
  the `components` layer of `src/tailwind.css` with `@apply`. Everything else stays as utilities in the template.

## Other rules

- Addresses are in English, paths and query parameters alike (`/shared-tree?person=…`), while the texts of the pages are in
  French. An address already given to people or assistants keeps a redirect when it changes.
- Components use Angular 22's default `OnPush` change detection: expose state as signals (from a store or
  `computed`) so views refresh on their own. Do not add `ChangeDetectionStrategy.Eager`.
- Business failures from the API arrive as problem details with a `code`; turn them into French messages in
  `src/app/core/error-messages.ts`, never by parsing the text.
- Icons come from `lucide` (the framework-free package: `lucide-angular` lags behind Angular's versions), drawn with
  `<app-icon [icon]="…" />` from `src/app/core/icon.ts`.
- Tests run with Vitest: `npm test -- --watch=false` from `ClientApp/`.
