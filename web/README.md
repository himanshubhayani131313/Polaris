# CAR web

Angular 20 client for Corrective Action Requests. It is a browser over the API in `src/Car.Api`. It does not decide whether a status change is legal. The product overview and how to start both processes are in the [repository README](../README.md).

| Tool | Version |
|---|---|
| Angular | 20.3 (`@angular/cli` 20.3.43) |
| TypeScript | ~5.9 |
| RxJS | ~7.8 |
| Zone.js | ~0.15 |
| Tests | Jasmine ~5.9, Karma ~6.4, Chrome headless |
| Styles | SCSS, one global stylesheet |

There are no NgModules. Components are standalone. State on a page is a signal. HTTP stays in injectable services.

## How the UI is shaped

```
src/main.ts                 bootstraps App with appConfig
src/app/app.config.ts       router, HttpClient, interceptor, auth initializer
src/app/app.routes.ts       routes and the auth guard
src/app/app.ts              shell: header, person switcher, router outlet
src/app/core/               auth, CAR HTTP client, interceptor, error text
src/app/pages/              login, dashboard, list, form, detail
src/app/data/               labels, plants, severities, the demo person list
src/styles.scss             layout, density, the two-column detail
```

`provideAppInitializer` calls `AuthService.load()` before the first navigation. If `sessionStorage` has no token, load does not call `/auth/me`. The guard then sends the user to `/login`.

## Coding pattern

**One HTTP client.** `CarApi` is the only place that knows `/api/v1` URLs and the JSON field names. Pages inject it. They do not call `HttpClient` themselves.

**One interceptor.** `apiInterceptor` sets `X-Requested-With: CAR`, `Cache-Control: no-cache`, and `Authorization: Bearer` from `sessionStorage` key `car.token`. The API rejects state-changing calls that omit the CAR header, and it rejects `/api` calls with no token.

**Auth is a signal.** `AuthService.user` is the signed-in person. `signIn` stores `accessToken` and then loads `/auth/me`. `logout` removes the token before `POST /auth/logout`. The header person switcher signs in as another demo user. Assignment dropdowns do not use that list. They call `GET /api/v1/users` and filter by role.

**The server owns the workflow.** The detail page shows a button only when that action is in `allowedTransitions`. Save and transition still send the current `rowVersion`. A 409 tells the user to reload. The page does not merge two edits.

**Buttons are not the control.** The owner dropdown lists `Car.Owner`. The approver dropdown lists `Car.Approver`. Hiding a person is for the demo. `CarWorkflow` still checks the caller.

**Errors are sentences.** `apiError` reads Problem Details `detail` or `title` and the page shows that string. A failed login shows the message from the API.

**Templates use the built-in control flow** (`@if`, `@for`). Forms use `FormsModule` and `ngModel`. Routing uses `RouterLink` and functional `CanActivateFn`. New CAR is a dialog on `/cars?new=1`. `/cars/new` redirects there so an old link still works. After a draft is saved, the `new` query is cleared.

**Labels live in one file.** Status names, plants, sources, and severities are in `src/app/data/demo-data.ts`. The screen does not invent a second spelling of `RootCauseAnalysis`.

**Styles are global and dense.** `styles.scss` is the only stylesheet. The detail layout is a grid (`detail-main` / `detail-side`) that becomes one column under 900px. Status is a word, not colour alone. The login page prints the shared password and every demo email so a walkthrough does not depend on a separate cheat sheet.

## Routes

| Path | Component | Guard |
|---|---|---|
| `/login` | `LoginPage` | public |
| `/dashboard` | `DashboardPage` | signed in |
| `/cars` | `CarListPage` | signed in |
| `/cars/new` | redirect to `/cars?new=1` | — |
| `/cars/:id` | `CarDetailPage` | signed in |
| `/` | redirect to `/dashboard` | — |

The list reads `search`, `sort`, and `page` from the query string and sends them to `GET /api/v1/cars`. Search matches CAR number, title, and part number on the server. Page size follows the API default of 20.

The detail page is two columns:

| Main | Side |
|---|---|
| Breadcrumb, seven-stage rail, title and badges | Recorded containment, cause, plan, and verification — or "Nothing recorded yet." |
| Facts (plant, line, part, people, due date) | Files |
| Description | Notifications — or "None yet." |
| The form for the current step | Comment, then history |

## Talks to the API

`proxy.conf.json` forwards `/api`, `/auth`, `/health`, and `/openapi` to `http://localhost:5252`. The browser stays on the dev-server origin, so cookies are not involved and CORS is not required for this path.

| UI action | HTTP |
|---|---|
| Sign in | `POST /auth/login` |
| Restore a session | `GET /auth/me` |
| Dashboard counts | `GET /api/v1/cars/summary` |
| List and filters | `GET /api/v1/cars` |
| Open a CAR | `GET /api/v1/cars/{id}` |
| Create | `POST /api/v1/cars` with `Idempotency-Key` |
| Save fields | `PUT /api/v1/cars/{id}` |
| Move status | `POST /api/v1/cars/{id}/transitions` |
| Comment | `POST /api/v1/cars/{id}/comments` |
| Reassign | `POST /api/v1/cars/{id}/owner` |
| People for dropdowns | `GET /api/v1/users` |
| Upload / download / remove | `/api/v1/cars/{id}/attachments` |
| Notification list | `GET /api/v1/cars/{id}/notifications` |

The shared demo password is in `src/app/core/demo-password.ts` (`CarDemo-2026!`). The login form defaults to `himanshubhayani1313@gmail.com` and shows the password in clear text so a demo audience can see it. The person buttons call `signIn(email)` with that same password.

## Tests

Specs sit next to the page they cover.

| File | What it locks |
|---|---|
| `pages/login.spec.ts` | The three named emails, the shared password, default email, form sign-in, one-click sign-in, and a failed login message |
| `pages/car-list.spec.ts` | Search, sort, and page from the query string, and the owner filter limited to `Car.Owner` |
| `pages/car-form.spec.ts` | The create dialog's required fields and who appears as owner and approver |
| `pages/car-detail.spec.ts` | Owner and approver menus stay separate, a blank comment is not posted, a trimmed comment is posted, and reassign stops when the CAR is Closed |
| `core/api.interceptor.spec.ts` | Bearer token when signed in, no Authorization header when signed out, and the CAR header |

Specs inject a fake `CarApi` and `AuthService`, so they do not need the API process. The list and detail specs replace the template so they assert the component logic. The login and form specs render the real template.

```powershell
npx ng test --watch=false --browsers=ChromeHeadless
```

`npm test` starts Karma in watch mode.

## Run

Start the API first (`dotnet run --project src/Car.Api --launch-profile http`), then:

```powershell
cd web
npm install
npm start
```

| | |
|---|---|
| Dev server | http://localhost:4200 |
| Production build | `npm run build` → `dist/` |
| Alternate port | `npx ng serve --port 4202` |

Email links use `Notifications:PublicBaseUrl` on the API. The committed value is `http://localhost:4202`. If the UI is on a different port, change that setting so a link in a notification opens the same origin.

Component prefix is `app`. The CLI schematic uses SCSS. Schematics skip generating a spec file; the specs in this folder were written for the screens we demo.
