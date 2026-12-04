# CAR — Corrective Action Request

A local quality system for Polaris manufacturing. A quality engineer raises a nonconformance, an assigned owner contains it and removes the cause, and an approver verifies the fix before the request can close. Every change is kept in an audit history the application cannot edit.

The design we implement from is `docs/CAR-DESIGN.md`. The Polaris source rules live in `polaris-usecase-docs`. This file is how to run the app. Demo data is synthetic (**Acme Rockets** only). No real Polaris plant, part, person, or email is used.

## 1. Technology stack

| Layer | Choice | Version / note |
|---|---|---|
| API | ASP.NET Core, controllers | .NET 10 (`net10.0`) |
| Language | C# | Nullable reference types on |
| ORM | Entity Framework Core SQL Server | **10.0.11**, pinned. EF Core 11 targets .NET 11 and does not install on this app |
| Database | SQL Server on this laptop | Database name `CarDb`, Windows authentication |
| UI | Angular, standalone components | **20.3** |
| Tests | xUnit | `tests/Car.Domain.Tests` today; API tests are added beside them |
| Contract | OpenAPI generated from the API | `GET /openapi/v1.json` |
| Errors | RFC 9457 ProblemDetails | 400, 401, 403, 404, 409. No stack traces to the browser |
| Time | `TimeProvider` | Due dates and reminders do not call `DateTime.Now` directly |
| Secrets | `src/Car.Api/appsettings.json` | Demo password and JWT signing key are committed so every teammate has them |

The solution file is `Car.slnx`.

```
src/Car.Domain            workflow, file rules, entities. No ASP.NET and no EF
src/Car.Application       use-case contracts and DTOs
src/Car.Infrastructure    EF Core, SQL Server, file store, email/Teams stand-ins, seed
src/Car.Api               HTTP, JWT sign-in, OpenAPI, health
web/                      Angular 20
tests/Car.Domain.Tests    workflow and file-rule tests
data/car-seed.csv         the 20 synthetic snapshots
```

Migrations are applied by hand. The API does not migrate the database on startup.

```powershell
dotnet ef database update --project src/Car.Infrastructure --startup-project src/Car.Api
```

## 2. Design principles

1. **The workflow is the product.** `CarWorkflow` is the only place that decides which status can follow another, who may press it, and which field is required. The API calls it. The Angular screen does not copy the rules. It shows the `allowedTransitions` list the API returns.
2. **Domain in the centre.** Workflow and file checks are plain C#. They do not reference ASP.NET Core or EF Core, so they run in milliseconds in unit tests.
3. **Fail closed.** A signed-in user with no CAR role gets 403 on every `/api/*` route. An unknown transition is rejected. A missing required field is rejected. Nothing is silently overwritten.
4. **Evidence by default.** Create, field change, transition, and attachment add/remove write a `CarHistory` row in the **same database transaction** as the change. A SQL trigger blocks `UPDATE` and `DELETE` on `CarHistory`.
5. **One owner, one due date.** A CAR cannot be opened until it has an owner, an approver who holds `Car.Approver`, and a due date of today or later.
6. **Notifications never block the user.** Outbox rows are written in the same transaction as the business change. A failed email is retried later. It does not roll back the save.
7. **Synthetic data only.** Plants, parts, and people are Acme Rockets. Addresses are `@acme.test`.
8. **Local only.** The app runs on this developer machine. There is no hosted deployment.

## 3. Roles and the happy path

| Role | Who they are | What they can do |
|---|---|---|
| `Car.Initiator` | Quality engineer | Create a draft, edit that draft, open it, and view every CAR |
| `Car.Owner` | Engineer or supervisor assigned to **this** CAR | Everything an initiator can do, plus containment, root cause, and corrective action **on CARs assigned to them** |
| `Car.Approver` | Quality manager | Everything an owner can do, plus close, reject, cancel, and reassign the owner |
| Signed-in, no role | — | 403 on `/api/*` |

A user can hold more than one role. Users cannot grant roles to themselves. The eight demo users are inserted by a protected seed when the API starts, and only if the users table is empty.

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

Closed and Cancelled are final. The approver can reassign the owner on any CAR that is not final.

Overdue means the due date is before today and the status is not Closed or Cancelled.

## 4. Authentication

One sign-in method is implemented: **local email and password**. Google and personal Microsoft accounts were not used, because they need an app registration this room does not have. Active Directory / Entra user sign-in is out of scope.

| Concern | How it is done |
|---|---|
| Password storage | ASP.NET Core `PasswordHasher` (salted adaptive hash). The plain password is never stored |
| Session | Signed JWT, HS256, 8 hour expiry. The browser sends `Authorization: Bearer` on each call |
| Where the user comes from | Claims in the validated token (`sub`, name, email, roles). Never from a user id in the JSON body |
| Sign-in routes | `POST /auth/login` returns the token, `POST /auth/logout` is local, `GET /auth/me`. These are **outside** `/api/*` |
| Lockout | 5 failed attempts lock that email for 5 minutes |
| CSRF | State-changing calls other than login must send header `X-Requested-With`. The Angular interceptor adds it. The token is not a cookie, so another site cannot attach it |
| Anonymous API | Fallback policy requires an authenticated user. `/health`, `/health/ready`, and OpenAPI are the explicit anonymous exceptions |
| No role | `ApiRoleGate` returns 403 for any `/api/*` request whose token has none of the three CAR roles |
| API clients | A missing or invalid token returns **401**, not an HTML redirect |

The demo password and the JWT signing key are in `src/Car.Api/appsettings.json`. On startup the API inserts any missing demo user into that machine's `CarDb` and hashes `Seed:DemoPassword` (`CarDemo-2026!`). An email that is already there is left unchanged. Login signs the token with `Jwt:SigningKey`, and every later request checks that same key. `notBefore` is the current UTC time and the token expires 8 hours later. Validation allows the clocks to differ by up to 1 minute.

Demo accounts:

| Email | Role |
|---|---|
| himanshubhayani1313@gmail.com | Car.Initiator |
| skraamkumar@gmail.com | Car.Owner |
| janarthananmanick93@gmail.com | Car.Approver |
| initiator-a@acme.test, initiator-b@acme.test | Car.Initiator |
| owner-a@acme.test, owner-b@acme.test, owner-c@acme.test | Car.Owner |
| approver-a@acme.test, approver-b@acme.test | Car.Approver |
| norole@acme.test | none |

## 5. Authorization on a CAR

Role is not enough. The server also checks the resource:

- Only the **creator** can edit a draft and open it.
- Only the **assigned owner** can record containment, root cause, and the corrective action, and only while the CAR is in that step (`CarWorkflow.CanEdit`).
- Only an **approver** can close, reject, cancel, or reassign.
- Attachment download is allowed for any CAR role. Upload is the initiator, the assigned owner, or an approver, and only while the CAR is not Closed or Cancelled. Remove is the uploader or an approver, with the same status rule.

`CarWorkflow.Evaluate` returns a reason string the API turns into ProblemDetails. The UI shows that reason.

## 6. Data

| Table | Purpose |
|---|---|
| `Users`, `UserRoles` | Application users and the three roles |
| `Cars` | The request. `RowVersion` is a SQL rowversion |
| `CarHistory` | Append-only audit |
| `CarAttachments` | File metadata. The bytes are not in SQL |
| `NotificationOutbox` | Email and Teams work, with a unique `DedupKey` |
| `CarNumberSequence` | SQL Server sequence, starts at **21** |

CAR numbers are `CAR-YYYY-NNNN`. The sequence allocates the next number. The code does not do `MAX + 1`. The 20 seed rows use `0001`–`0020`, so the first CAR created in the UI is `CAR-2026-0021`.

Two people saving the same CAR: the second `UPDATE` fails the rowversion check and the API returns **409** with "This CAR changed. Reload." Nothing is merged silently.

Timestamps are stored as UTC `datetimeoffset`. The due date is a `date`.

Indexes cover status, due date, owner, and plant, which are the list and dashboard filters.

## 7. Audit

Every create, field change, transition, comment, and attachment add or remove writes:

- who (user id)
- when (UTC)
- action
- from status and to status, when it is a move
- field, old value, and new value, when a field changed
- comment, when reject or cancel

History is inserted in the same transaction as the CAR change. If the history insert fails, the CAR change is rolled back. The trigger `TR_CarHistory_BlockChange` is `INSTEAD OF UPDATE, DELETE` and throws. The application has no update or delete method for history. The detail page shows the timeline newest first.

The seed import writes one history row per CAR with action `SeedImport`. It does not invent a fake step-by-step history.

## 8. Attachments

| Rule | Value |
|---|---|
| Max size | 25 MB, checked by the server |
| Max count | 20 files per CAR |
| Types | JPG, PNG, HEIC, PDF, DOCX, XLSX, PPTX, TXT, CSV |
| Content check | Extension **and** magic bytes. An `.exe` renamed to `.pdf` is rejected. Text files that start with `MZ` or `PK` are rejected |
| Store | `%LOCALAPPDATA%\Car\attachments`, outside the web root. Stored name is `{carId}/{attachmentId}`. The user's file name is display text only |
| Download | Through the API only, after sign-in and a CAR role. `Content-Disposition: attachment` and `X-Content-Type-Options: nosniff`. No public link and no SAS link |
| Remove | Soft delete. The row is hidden and the file stays for audit |
| Closed / Cancelled | Attachments are read-only |

`AttachmentRules` in the domain is the single check. The endpoint calls it. Tests call it with a 25 MB boundary and a renamed executable.

## 9. Notifications

The business action and the outbox insert commit together. A background dispatcher sends due rows, sets `SentAt`, or records `LastError` and retries with back-off. Each logical notification has one `DedupKey` (`event + CAR + recipient`, plus the date for reminders). A provider retry can still deliver twice if the provider accepted the message and the acknowledgement was lost. The app does not claim exactly-once delivery.

| Event | Email | Teams channel |
|---|---|---|
| Opened | Owner, approver | Yes |
| Owner reassigned | New owner | No |
| Sent to verification | Approver | No |
| Rejected | Owner | No |
| Closed | Initiator, owner | Yes |
| Cancelled | Initiator, owner | Yes |
| Due soon | Owner, once, 3 days before the due date | No |
| Overdue | Owner daily. High/Critical also the approver | One daily digest |

The message body contains only CAR number, title, severity, status, due date, what changed, and a localhost link. It never contains the description, root cause, comments, or file bytes.

Until Azure Communication Services and a Teams bot are provided, `IEmailSender` and `ITeamsNotifier` are logging stand-ins. They do not contact a real mailbox. If `Notifications:RedirectAllEmailTo` is set, every recipient is replaced with that test mailbox. Seed import does not queue notifications. Reminders run only while this API process is running.

## 10. API shape

All feature routes are under `/api/v1` and require a CAR role. JSON is camelCase. Creating a CAR accepts an `Idempotency-Key` header. Updates and transitions send the current `rowVersion`.

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/v1/cars` | Filter by status, severity, plant, owner, overdue. Sort. Page, max 50 |
| GET | `/api/v1/cars/{id}` | Detail, history, allowed transitions |
| GET | `/api/v1/cars/summary` | Counts by status, counts by severity, overdue count |
| POST | `/api/v1/cars` | Create a draft |
| PUT | `/api/v1/cars/{id}` | Edit fields allowed in the current status |
| POST | `/api/v1/cars/{id}/transitions` | Move status |
| POST | `/api/v1/cars/{id}/owner` | Approver reassigns the owner |
| GET | `/api/v1/users` | Id, name, email, roles. Used to pick an owner and an approver |
| POST | `/api/v1/cars/{id}/attachments` | Upload |
| GET | `/api/v1/cars/{id}/attachments/{attachmentId}` | Download |
| DELETE | `/api/v1/cars/{id}/attachments/{attachmentId}` | Soft delete |

C# contracts are in `src/Car.Application/Cars/CarDtos.cs`. The UI does not invent a second shape.

## 11. User interface

Angular talks only to the API. During development the dev server proxies `/api`, `/auth`, `/health`, and `/openapi` to `http://localhost:5252`. The browser keeps the JWT in session storage and sends it as `Authorization: Bearer`.

Pages: sign-in, dashboard, CAR list, new CAR, CAR detail (fields, the next allowed step, attachments, history).

Accessibility target is WCAG 2.2 AA for the flows we demo: every input has a label, the keyboard can reach every action, and status is text rather than colour alone. The layout is aimed at the current desktop Edge and Chrome, and at a tablet on the shop floor.

## 12. Testing

Tests are written from the requirement table, not by copying the implementation.

| Suite | What it must catch |
|---|---|
| `CarWorkflow` unit tests | Every allowed happy-path step, owner cannot close, initiator cannot move an open CAR, past due date cannot open, cancel needs an approver and a comment, a closed CAR cannot move |
| `AttachmentRules` unit tests | Over 25 MB rejected, JPEG accepted, `.exe` renamed to `.pdf` rejected |
| Endpoint security | Any anonymous `/api/*` route returns 401. `norole@acme.test` returns 403 |
| Workflow integration | Wrong role, missing field, illegal jump, 409 on a stale row version |
| Notification tests | Fake sender only. Duplicate dedup key is refused. Payload has no long text. A throwing sender does not roll back the CAR. Redirect mailbox is used when configured |
| Reminder | `TimeProvider` is moved forward. The test does not wait a day |

`dotnet test` is run on this machine before the demo. There is no CI pipeline in this hackathon. Tests must not contain ACS or Teams credentials and must not send real mail.

Current domain suite: **14 tests, all passing.**

## 13. How to run

Prerequisites already on this machine: .NET SDK (projects target `net10.0`), Node.js, SQL Server 2025, the `dotnet-ef` local tool in `dotnet-tools.json`.

```powershell
cd "D:\HCL Hackathon"
copy src\Car.Api\appsettings.Local.example.json src\Car.Api\appsettings.Local.json
dotnet run --project src/Car.Api --launch-profile http
```

Edit `appsettings.Local.json` with that machine's SQL Server name, database, and login. The file is not committed. If it is missing, the API uses the localhost Windows-auth connection in `appsettings.json`.

In Development, `Database:ApplyMigrationsOnStartup` is true, so starting the API applies any pending EF migration and then inserts missing demo users. A later startup does not reset users or CARs.

Second terminal:

```powershell
cd "D:\HCL Hackathon\web"
npm start
```

| Surface | URL |
|---|---|
| UI | http://localhost:4200 |
| API | http://localhost:5252 |
| Liveness | http://localhost:5252/health |
| Readiness (database reachable) | http://localhost:5252/health/ready |
| OpenAPI | http://localhost:5252/openapi/v1.json |

The `http` profile is what the Angular proxy uses, so sign-in works on localhost without a browser certificate prompt. In Development the API does not redirect that HTTP call to HTTPS, so the browser stays on port 4200. The `https` profile still listens on `https://localhost:7135`. A page on `http://localhost:4200` may call that port; the API allows that origin, including the login preflight.

First startup inserts the eight users. A later startup does not reset them and does not reset CARs.

Import of the 20 seed rows is repeatable: existing CAR numbers are left as they are, no notification is queued, and one `SeedImport` history row is written per new row.

## 14. Decisions

| Topic | Decision | Why |
|---|---|---|
| Sign-in | Local email and password | Works today without a Google or Microsoft app registration. Still meets "one sign-in method" and "no Entra" |
| Database | Local SQL Server `CarDb` | Required stack, already installed. SQLite was the other allowed option |
| EF Core | 10.0.11 | Matches .NET 10. The latest EF package is 11 and refuses `net10.0` |
| CAR numbers | SQL sequence from 21 | Safe under two simultaneous creates. Does not collide with the seed file |
| Files | Private folder under LocalAppData | No Azure Blob account in the room. The store is behind `IAttachmentStore`, so Blob can replace it |
| Email and Teams | Outbox plus logging senders | The user's save must succeed even when the provider is down. No message is sent to a real person. Slack is not a substitute |
| UI | Angular 20 | Fixed by the brief. Screens call the API. They do not reimplement the state machine |
| History | Same transaction, plus a SQL trigger | A CAR change and its audit row cannot commit separately, and the app cannot edit history |

## 15. How the team works

Five people build on this shared foundation. They do not fork the workflow or the database schema.

| Person | Module |
|---|---|
| 1 | CAR API: create, update, transition, reassign, list, summary, history, 409 |
| 2 | Angular dashboard, list, create form, detail, role-based buttons |
| 3 | Attachment upload, content checks, download, soft delete |
| 4 | Notification rules, outbox, dispatcher, reminder job, test-mailbox redirect |
| 5 | CSV seed import and the API, security, file, and notification tests |

File ownership and acceptance checks are in `docs/TEAM-SPLIT.md`.

## 16. Out of scope today

Hosted Azure deployment, CI/CD, Entra ID, supplier portal, NCR/ERP/MES integration, full 8D / 5-Why / Fishbone, attachment preview, malware scanning, personal Teams chats, notification preferences, effectiveness checks after closure, and any individual performance score. CAR does not rank people.
