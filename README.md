# CAR — Corrective Action Request

A local quality system for a manufacturing plant. A quality engineer raises a nonconformance, the assigned owner contains it and removes the cause, and an approver verifies the fix before the request can close. The server enforces the workflow. Every change is stored in an audit history the application cannot edit.

This repository is the hackathon build for that product. Demo data is synthetic (**Acme Rockets**). Plants, parts, and the `@acme.test` people are not real Polaris records. Three named demo logins were added so a live walkthrough can sign in as a real person.

| Read next | What it covers |
|---|---|
| [src/Car.Api/README.md](src/Car.Api/README.md) | API layers, request pipeline, security, data, notifications |
| [web/README.md](web/README.md) | Angular structure, screens, and how the UI stays behind the API |
| [docs/CAR-DESIGN.md](docs/CAR-DESIGN.md) | Accepted product design. If code and this spec disagree, the spec wins until a decision is recorded |
| [design/](design/) | Flowchart, every route, every table |
| [polaris-usecase-docs/docs](polaris-usecase-docs/docs) | Vision, requirements, architecture rules, and evaluation criteria. Those files are the source. This build does not edit them |

---

## 1. Technology

| Layer | Choice | Version |
|---|---|---|
| API | ASP.NET Core controllers | .NET 10 (`net10.0`) |
| Language | C# | Nullable reference types on, implicit usings on |
| ORM | Entity Framework Core, SQL Server provider | **10.0.11**, pinned. EF Core 11 targets .NET 11 and does not install on this app |
| Database | SQL Server | Database `CarDb`. Each machine supplies its own server and login |
| Auth | JWT bearer, HS256 | `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15 |
| Passwords | ASP.NET Core `PasswordHasher` | `Microsoft.Extensions.Identity.Core` 10.0.11 |
| Contract | OpenAPI from the API, Swagger UI | `Microsoft.AspNetCore.OpenApi` 10.0.15, `Swashbuckle.AspNetCore.SwaggerUI` 11.0.1 |
| Errors | RFC 9457 Problem Details | 400, 401, 403, 404, 409, 429. No stack trace to the browser |
| Health | ASP.NET health checks | `/health` liveness, `/health/ready` database |
| Email | Azure Communication Services when configured | `Azure.Communication.Email` 1.1.0, `Azure.Identity` 1.17.1. Otherwise a logging sender |
| UI | Angular standalone components, signals | **20.3** (`@angular/cli` 20.3.43) |
| UI language | TypeScript | ~5.9, strict via the Angular tsconfig |
| UI tests | Jasmine + Karma | Chrome headless |
| API tests | xUnit | Domain suite and API suite |
| Time | `TimeProvider` | Due dates and reminders do not call `DateTime.Now` |

The solution file is `Car.slnx`.

```
src/Car.Domain            workflow, file rules, entities. No ASP.NET. No EF
src/Car.Application       use-case contracts, DTOs, notification payload shape
src/Car.Infrastructure    EF Core, SQL Server, file store, email/Teams, seed
src/Car.Api               HTTP, JWT, OpenAPI, health, outbox dispatcher
web/                      Angular 20
tests/Car.Domain.Tests    workflow and attachment rules
tests/Car.Api.Tests       controllers, JWT, lockout, email body
data/car-seed.csv         20 synthetic CAR snapshots
```

---

## 2. Architecture

Dependency direction is one way. Domain knows nothing about HTTP or SQL. Application knows the domain and defines the ports. Infrastructure implements those ports. The API is the composition root.

```mermaid
flowchart LR
  Web["Angular web"] -->|HTTPS JSON + Bearer JWT| Api["Car.Api"]
  Api --> App["Car.Application"]
  Api --> Infra["Car.Infrastructure"]
  App --> Domain["Car.Domain"]
  Infra --> App
  Infra --> Sql["SQL Server CarDb"]
  Infra --> Files["Local attachment folder"]
  Infra --> Mail["ACS email or log"]
```

| Project | May reference | Must not reference |
|---|---|---|
| `Car.Domain` | Nothing in this solution | ASP.NET Core, EF Core, Angular |
| `Car.Application` | `Car.Domain` | EF Core, controllers, SQL |
| `Car.Infrastructure` | `Car.Application` (and therefore Domain) | Controllers |
| `Car.Api` | Application and Infrastructure | Business rules copied into a controller |

The aggregate is `CorrectiveActionRequest` (table `Cars`). It is not named `Car`, because that name collides with the `Car.*` namespaces.

A request crosses the layers like this:

1. `ApiRoleGate` requires a signed-in user with a CAR role on every `/api` route.
2. The controller reads the JWT claims and builds an `Actor`. It does not trust a user id in the JSON body.
3. `ICarService` loads the CAR, calls `CarWorkflow`, and saves.
4. History and notification outbox rows are written in the **same transaction** as the CAR change.
5. `CarRequestException` becomes Problem Details. An unknown CAR is 404. A stale `rowVersion` is 409.

---

## 3. Coding standards

These are the rules the code follows. A new endpoint or screen should match them.

**Domain in the centre.** Status changes, required fields, and file checks live in `CarWorkflow` and `AttachmentRules`. The API calls them. The Angular screen does not keep a second copy of the rules. It renders `allowedTransitions` from the detail response.

**Fail closed.** A missing or invalid token is 401. A signed-in user with no CAR role is 403 on `/api`. An illegal transition, a missing required field, and a comment on a Closed or Cancelled CAR are rejected. Nothing is silently overwritten.

**Thin controllers.** `CarsController` depends on `ICarService` only. It maps query and body to an application DTO, passes `CancellationToken`, and turns `CarRequestException` into `Problem(...)`. Persistence stays in Infrastructure.

**Contracts are records.** Requests and responses in `CarDtos.cs` are sealed records. JSON is camelCase. The UI types in `car.api.ts` match those names. There is no second hand-written API model on the server.

**One error type for expected failures.** `CarRequestException` carries the HTTP status and a sentence the user can read. Unexpected exceptions fall through to the framework exception handler.

**Nullable reference types are on** in every project. Public methods that need a reason return `TransitionDecision` instead of throwing for a normal refusal.

**Types are sealed.** Services, controllers, entities, and records are `sealed`. Services use primary constructors. Dependencies are registered in `AddCarInfrastructure`, not `new`-ed inside a controller.

**Clock is injected.** `TimeProvider` is registered as `TimeProvider.System`. Tests can move the clock. Production code does not read `DateTime.Now` for due dates or reminders.

**Audit and notifications are part of the write.** A CAR change that cannot write history is rolled back. A failed email is retried from the outbox. It does not roll back the CAR.

**Concurrency is explicit.** `Cars.RowVersion` is a SQL `rowversion`. Updates send the current value. The loser gets 409 and the text "This CAR changed. Reload."

**Numbers are allocated, not guessed.** `CAR-YYYY-NNNN` comes from the SQL sequence `CarNumberSequence`, which starts at 21 so it does not collide with the seed file. The code does not do `MAX + 1`.

**Files are untrusted.** Extension and magic bytes are both checked. The stored name is `{carId}/{attachmentId}`. The user's file name is display text only. Bytes live outside the web root.

**The UI is a client.** Angular calls the API through one service, `CarApi`. The functional interceptor adds `Authorization: Bearer` and `X-Requested-With: CAR`. Role checks on the screen hide buttons. The server still decides.

**Tests name the rule.** A test is named for the behaviour it protects (`Comment_turns_a_closed_car_into_a_400`), and it uses a fake service or the in-memory database. Tests do not send real mail and do not need the live API process.

---

## 4. Roles and workflow

| Role | Persona | What they can do |
|---|---|---|
| `Car.Initiator` | Quality engineer | Create a draft, edit that draft, open it, and comment. The list shows only CARs they created |
| `Car.Owner` | Engineer or supervisor assigned to **this** CAR | Create and edit like an initiator, but the list, dashboard, and detail show only CARs assigned to them. Containment, root cause, and corrective action stay on those CARs |
| `Car.Approver` | Quality manager | The list shows CARs where they are the approver, plus any CAR assigned to them as owner. Close, reject, cancel, and reassign stay on those CARs |
| Signed in, no role | — | 403 on `/api` |

An initiator sees only CARs they created. An owner sees only CARs assigned to them. An approver sees CARs where they are the approver, plus any CAR assigned to them as owner. `CarWorkflow.CanView` is that check, and a hidden CAR is 404. A user may hold more than one role. Users cannot grant roles to themselves.

Owner and approver **pickers** in the UI show only people who hold that role. The server still allows an approver to be stored as an owner (`HasOwnerRights` is Owner or Approver), which keeps older rows valid.

```
Draft → Open → Containment → RootCauseAnalysis → CorrectiveAction → Verification → Closed
                                                       ↑                    │
                                                       └──── reject ────────┘
Any status except Closed or Cancelled → Cancelled (approver, comment required)
```

| Step | Who | Required |
|---|---|---|
| Draft → Open | The initiator who created it | Title, description, source, severity, plant, owner, approver, due date today or later |
| Open → Containment | Assigned owner | — |
| Containment → Root cause | Assigned owner | Containment action |
| Root cause → Corrective action | Assigned owner | Root cause |
| Corrective action → Verification | Assigned owner | Corrective action plan |
| Verification → Closed | Any approver | Verification notes |
| Verification → Corrective action (reject) | Any approver | Comment |
| Cancel | Any approver | Comment |
| Comment | Any CAR role | Text. Refused when Closed or Cancelled. Stored as history action `Comment`. No row-version bump |

Closed and Cancelled are final. The approver can reassign the owner on any CAR that is not final. Only the creator can edit a draft. Only the assigned owner can record containment, root cause, and the corrective plan, and only in that step. Overdue means the due date is before today and the status is not Closed or Cancelled.

`CarWorkflow.Evaluate` returns a reason string. The API puts that reason in Problem Details. The detail page shows it.

---

## 5. Authentication

One sign-in method: **local email and password**. Google, personal Microsoft accounts, and Entra ID are out of scope for this room.

| Concern | How |
|---|---|
| Password storage | `PasswordHasher` (salted adaptive hash). The plain password is never stored |
| Session | Signed JWT, issuer `car-api`, audience `car-web`, HS256, 8 hours. `notBefore` is UTC now. Clock skew is 1 minute |
| Claims | `sub`, email, name, and one role claim per role. `MapInboundClaims` is on, so `GET /auth/me` reads `ClaimTypes.NameIdentifier` |
| Where the caller comes from | The validated token. Never a user id in the body |
| Routes | `POST /auth/login`, `POST /auth/logout`, `GET /auth/me`. These sit **outside** `/api` |
| Browser | `sessionStorage` key `car.token`. Logout deletes the token and calls logout. The server keeps no server-side session |
| Lockout | 5 failed attempts lock that email for 5 minutes (429) |
| CSRF header | State-changing calls other than login must send `X-Requested-With`. The interceptor adds it. The token is not a cookie, so another site cannot attach it |
| Anonymous | Fallback policy requires an authenticated user. `/health`, `/health/ready`, OpenAPI, and login are the exceptions |
| Cache | API responses send `Cache-Control: no-store`. The interceptor sends `Cache-Control: no-cache` |

The demo password and the JWT signing key are in `src/Car.Api/appsettings.json`, so a teammate can clone the repo and run it. Startup inserts any demo user that is missing. It does not delete users or roles that are already there, and it does not change an existing password.

Shared demo password: `CarDemo-2026!`

| Email | Name | Role |
|---|---|---|
| himanshu@acme.test | Himanshu | Car.Initiator |
| ram@acme.test | Ram | Car.Owner |
| jana@acme.test | Jana | Car.Approver |
| initiator-a@acme.test, initiator-b@acme.test | Initiator A / B | Car.Initiator |
| owner-a@acme.test, owner-b@acme.test, owner-c@acme.test | Owner A / B / C | Car.Owner |
| approver-a@acme.test, approver-b@acme.test | Approver A / B | Car.Approver |
| norole@acme.test | No role | none — expect 403 on `/api` |

The login page prints this list and also offers a one-click person picker. Both paths call the same login API.

---

## 6. Data

| Table | Purpose |
|---|---|
| `Users`, `UserRoles` | Application users and the three roles |
| `Cars` | The request. `RowVersion` is a SQL rowversion |
| `CarHistory` | Append-only audit. Trigger `TR_CarHistory_BlockChange` blocks `UPDATE` and `DELETE` |
| `CarAttachments` | Metadata. The bytes are not in SQL |
| `NotificationOutbox` | Email and Teams work, with a unique `DedupKey` |
| `CarNumberSequence` | SQL Server sequence, starts at **21** |

Timestamps are UTC `datetimeoffset`. The due date is a `date`. Indexes cover status, due date, owner, and plant.

On startup in **Development**, `Database:ApplyMigrationsOnStartup` is true. The API applies pending EF migrations, then inserts any missing demo user and imports seed CARs whose numbers are not already present. A later start does not reset users or CARs. Seed import writes history action `SeedImport` and does not queue notifications. `appsettings.json` leaves the flag false so a non-Development host does not migrate by surprise.

Each developer copies `src/Car.Api/appsettings.Local.example.json` to `appsettings.Local.json` (gitignored) and puts that machine's SQL Server name and credentials there. The file is loaded after the other JSON files. If it is missing, the API uses the localhost Windows-auth connection in `appsettings.json`.

Design-time EF (`dotnet ef`) uses `CarDbContextFactory`, which reads the same three JSON files.

---

## 7. Attachments

| Rule | Value |
|---|---|
| Max size | 25 MB |
| Max count | 20 files per CAR |
| Types | JPG, JPEG, PNG, HEIC, PDF, DOCX, XLSX, PPTX, TXT, CSV. Not DOC, XLS, or PPT |
| Content check | Extension and magic bytes. An `.exe` renamed to `.pdf` is rejected. Text that starts with `MZ` or `PK` is rejected |
| Store | `%LOCALAPPDATA%\Car\attachments`, or `Attachments:RootPath` |
| Download | API only, after a CAR role. `Content-Disposition: attachment` and `X-Content-Type-Options: nosniff` |
| Remove | Soft delete. The row is hidden. The file stays |
| Closed / Cancelled | Read-only |

Upload is the initiator of that CAR, the assigned owner, or any approver, and only when that person can view the CAR. Download follows the same view rule.

---

## 8. Notifications

The business action and the outbox insert commit together. `OutboxDispatcher` polls every 5 seconds, takes up to 20 rows, and allows 5 attempts with back-off. A provider failure records `LastError` and retries. It does not undo the CAR.

| Event | Email | Teams |
|---|---|---|
| Opened | Owner, approver | Yes |
| Owner reassigned | New owner | No |
| Sent to verification | Approver | No |
| Rejected | Owner | No |
| Closed | Initiator, owner | Yes |
| Cancelled | Initiator, owner | Yes |
| Due soon | Owner, once, when the due date is today + 3 | No |
| Overdue | Owner daily. High and Critical also the approver | One daily digest |

The HTML body contains CAR number, title, severity, status, due date, what changed, and a link built from `Notifications:PublicBaseUrl`. It does not contain the description, root cause, comments, or file bytes.

`Notifications:RedirectAllEmailTo` is `car-demo@acme.test`, so every recipient is replaced before send. The dedup key still uses the original address, so the owner and the approver stay two rows. Teams uses `LoggingTeamsNotifier`.

If `Notifications:AcsEndpoint` and `Notifications:SenderAddress` are both set, `AcsEmailSender` sends through Azure Communication Services with `DefaultAzureCredential`. Otherwise `LoggingEmailSender` records the message and does not hand it to a mailbox. Slack is not used. SMTP is not wired.

An approver can queue reminders immediately with `POST /api/v1/admin/reminders/run`.

---

## 9. API surface

All feature routes are under `/api/v1` and require a CAR role.

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/v1/cars` | Filter by status, severity, plant, owner, overdue. `search` matches number, title, and part number. Sort. Page size default 20, max 50 |
| GET | `/api/v1/cars/summary` | Counts by status, counts by severity, overdue count |
| GET | `/api/v1/cars/{id}` | Detail, history, allowed transitions |
| POST | `/api/v1/cars` | Create a draft. Optional `Idempotency-Key` |
| PUT | `/api/v1/cars/{id}` | Edit fields allowed in the current status |
| POST | `/api/v1/cars/{id}/transitions` | Move status |
| POST | `/api/v1/cars/{id}/comments` | Add a comment |
| POST | `/api/v1/cars/{id}/owner` | Approver reassigns the owner |
| GET | `/api/v1/users` | Id, name, email, roles |
| POST | `/api/v1/cars/{id}/attachments` | Upload. Form field name `file` |
| GET | `/api/v1/cars/{id}/attachments/{attachmentId}` | Download |
| DELETE | `/api/v1/cars/{id}/attachments/{attachmentId}` | Soft delete |
| GET | `/api/v1/cars/{id}/notifications` | Outbox rows for that CAR |
| POST | `/api/v1/admin/reminders/run` | Approver only |

Swagger UI is at `http://localhost:5252/swagger`. It loads `/openapi/v1.json` and adds `X-Requested-With: CAR` on Try it out. In Development the API does not redirect HTTP to HTTPS, so the Angular proxy can stay on HTTP.

---

## 10. User interface

Angular talks only to the API. `web/proxy.conf.json` proxies `/api`, `/auth`, `/health`, and `/openapi` to `http://localhost:5252`, so the browser calls are same-origin.

| Route | Screen |
|---|---|
| `/login` | Credentials, email/password form, and one-click person picker |
| `/dashboard` | Counts by status and severity, overdue |
| `/cars` | Filterable list. `?new=1` opens the create dialog. `/cars/new` redirects there |
| `/cars/:id` | Two-column detail: workflow, facts, and the step form on the left; record, files, notifications, comment, and history on the right |

Below 900px the detail stacks and the stage rail becomes one column. Status is text as well as colour. Inputs have labels.

`npm start` serves the UI on **http://localhost:4200**. If that port is already taken, run `npx ng serve --port 4202` and set `Notifications:PublicBaseUrl` to the same origin so email links match the browser. The committed setting is `http://localhost:4202`.

---

## 11. Tests

| Suite | Command | Last run in this workspace |
|---|---|---|
| Domain | `dotnet test tests/Car.Domain.Tests` | 14 passed |
| API | `dotnet test tests/Car.Api.Tests` | 18 passed |
| Angular | `npx ng test --watch=false --browsers=ChromeHeadless` from `web` | 17 passed |

Domain tests cover the happy path, who may not close or open, a past due date, cancel, a closed CAR, the 25 MB boundary, a real JPEG, and an executable renamed to `.pdf`.

API tests cover login, a wrong password, lockout, logout, `/auth/me`, JWT issue, list search, create, a missing CAR, a comment on a closed CAR, and the email body.

Angular tests cover the login page, the list query, the create form, detail comments and reassign, and the bearer-token interceptor.

`dotnet test Car.slnx` rebuilds the API. Stop the running `Car.Api` process first, or the copy into `src/Car.Api/bin` fails because the DLL is locked. There is no CI pipeline in this hackathon.

---

## 12. How to run

Prerequisites: .NET SDK that can build `net10.0`, Node.js, SQL Server, and the `dotnet-ef` local tool in `dotnet-tools.json`.

```powershell
cd "D:\HCL Hackathon"
copy src\Car.Api\appsettings.Local.example.json src\Car.Api\appsettings.Local.json
dotnet run --project src/Car.Api --launch-profile http
```

Edit `appsettings.Local.json` with that machine's server, database, and login. Leave it out to use localhost Windows authentication.

Second terminal:

```powershell
cd "D:\HCL Hackathon\web"
npm install
npm start
```

| Surface | URL |
|---|---|
| UI | http://localhost:4200 |
| API | http://localhost:5252 |
| Liveness | http://localhost:5252/health |
| Readiness | http://localhost:5252/health/ready |
| OpenAPI | http://localhost:5252/openapi/v1.json |
| Swagger | http://localhost:5252/swagger |
| HTTPS profile | https://localhost:7135 |

CORS policy `local-ui` allows `http://localhost:4200` and `http://127.0.0.1:4200` for a browser that calls the API directly. The dev server proxy does not need CORS.

A manual migration, if startup migration is off:

```powershell
dotnet ef database update --project src/Car.Infrastructure --startup-project src/Car.Api
```

---

## 13. Decisions

| Topic | Decision | Why |
|---|---|---|
| Sign-in | Local email and password, JWT bearer | Works without a Google or Microsoft app registration. Meets "one sign-in method" and "no Entra" |
| Secrets for the demo | Password and signing key in `appsettings.json` | A cloned repo runs and seeds users without extra setup. SQL credentials stay in gitignored `appsettings.Local.json` |
| Database | SQL Server `CarDb` | Required stack. SQLite was the other allowed option |
| EF Core | 10.0.11 | Matches .NET 10 |
| Startup migration | On in Development only | Same idea as a local API that migrates when the developer starts it, and stays quiet otherwise |
| CAR numbers | SQL sequence from 21 | Safe if two creates happen together. Does not collide with the seed file |
| Files | Private folder behind `IAttachmentStore` | No Blob account in the room. Blob can replace the store |
| Email and Teams | Outbox, ACS when configured, otherwise log | The save must succeed when the provider is down. No Slack |
| UI | Angular 20 | Fixed by the brief. Screens call the API |
| History | Same transaction, plus a SQL trigger | The CAR and its audit row commit together, and the app cannot edit history |

---

## 14. Out of scope

Hosted Azure deployment, CI/CD, Application Insights, Entra ID, supplier portal, NCR/ERP/MES integration, CSV or audit-pack export, full 8D / 5-Why / Fishbone, attachment preview, malware scanning, personal Teams chats, notification preferences, effectiveness checks after closure, and any score that ranks a person. CAR does not rank people.

What is intentionally not live until credentials are supplied: delivered email and a real Teams post. The outbox, the HTML body, the redirect, and the ACS sender are in the code. With no ACS endpoint, the dispatcher logs the message and marks it sent so it does not retry forever.
