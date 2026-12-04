# CAR — Design specification

| | |
|---|---|
| Product | CAR — Corrective Action Request |
| Status | Accepted. Implementation follows this document. |
| Date | 4 December 2026 |
| Audience | Polaris / HCLTech review, then the build team |
| Requirements | `polaris-usecase-docs/docs` (vision, requirements, architecture, AI guardrails, build plan, evaluation) |
| Data | Synthetic only. Acme Rockets. Addresses end in `@acme.test`. |

This is the spec. If code and this document disagree, the document wins until the team records a change in section 16.

Showcase pack in `design/`:

- `design/01-flowchart.md` — every stage
- `design/02-api.md` — every route
- `design/03-database.md` — every table

---

## 1. Problem and outcome

Polaris plants track corrective actions in spreadsheets, email, and paper. Ownership and due dates get lost. Auditors rebuild the evidence by hand. CARs are closed without proof the fix worked.

CAR is one internal system for a nonconformance from the moment it is found until an approver verifies the fix. The workflow is enforced by the server. Every change is stored as audit history. Leaders see open, overdue, and high-severity items without waiting for a meeting.

A successful demo shows one synthetic CAR, "Weld porosity on frame batch AR-1042", moving from Draft to Closed, with a photo, a rejected bad file, one reject from the approver, the history timeline, and the dashboard. Tests pass on the same machine.

CAR does not rank people. It does not replace the plant's existing NCR system. It is not a supplier portal.

## 2. Scope

### In this build

1. Raise a CAR and assign one owner, one approver, and a due date.
2. Guarded workflow through closure, including reject and cancel.
3. List and dashboard: status, severity, plant, owner, overdue.
4. Attachments: upload, list, download, soft delete, with server-side checks.
5. Audit timeline on the CAR.
6. Notifications through an outbox (email events, Teams channel events, due-soon, overdue). A failed send does not undo the save.
7. Local sign-in and the three application roles.
8. Repeatable import of the 20 rows in `data/car-seed.csv`.
9. Runs on this developer machine. SQL Server database `CarDb`.

### Not in this build

Hosted deployment, CI/CD, Entra ID, supplier access, NCR/ERP/MES, mobile app, offline, 5-Why, Fishbone, full 8D, attachment preview, malware scan, personal Teams chats, notification preferences, effectiveness checks after closure, Power BI, and any AI decision. Those stay on the day-2 list in the build plan.

### Cut order if time runs out

Dashboard charts, then list filters, then the Teams overdue digest, then the due-soon reminder, then Teams posts (keep email). Never cut the audit trail, sign-in, server-side file checks, the test-mailbox redirect, or a working local run. A cut is stated in the demo. A feature shown as working must actually work.

## 3. Users and permissions

| Role | Persona | Allowed |
|---|---|---|
| `Car.Initiator` | Quality engineer | Create a CAR. Edit and open only drafts they created. View only CARs they created. |
| `Car.Owner` | Engineer or supervisor assigned to this CAR | Create and edit like an initiator. View, and record containment, root cause, and corrective action, only on CARs assigned to them. |
| `Car.Approver` | Quality manager | View CARs where they are the approver, and CARs assigned to them as owner. Close, reject, cancel, or reassign those CARs. |
| Signed in, no role | — | 403 on every `/api/*` route. |

A person may hold more than one role. Roles are inserted by the protected user seed. A user cannot grant a role to themselves. Every permission check runs on the server. The screen hides buttons the server would refuse, but hiding a button is not the control.

Attachment rights:

| Action | Who |
|---|---|
| View and download | The initiator who created it, the assigned owner, or the assigned approver |
| Add | Initiator of that CAR, assigned owner, or any approver, and only while the CAR is not Closed or Cancelled |
| Remove | The uploader or any approver, and only while the CAR is not Closed or Cancelled |

Leadership and auditors are not a fourth login. An approver uses the dashboard for oversight. The history timeline is the auditor view. Both are read-only relative to closing the CAR.

## 4. Workflow

The only legal moves are in this table. Any other move is rejected. Closed and Cancelled are final.

```mermaid
stateDiagram-v2
    [*] --> Draft
    Draft --> Open: Initiator opens
    Open --> Containment: Assigned owner
    Containment --> RootCauseAnalysis: Containment text
    RootCauseAnalysis --> CorrectiveAction: Root cause
    CorrectiveAction --> Verification: Corrective plan
    Verification --> Closed: Approver and verification notes
    Verification --> CorrectiveAction: Approver rejects with a comment
    Draft --> Cancelled: Approver and comment
    Open --> Cancelled: Approver and comment
    Containment --> Cancelled: Approver and comment
    RootCauseAnalysis --> Cancelled: Approver and comment
    CorrectiveAction --> Cancelled: Approver and comment
    Verification --> Cancelled: Approver and comment
```

| Id | From | To | Who | Required |
|---|---|---|---|---|
| T1 | Draft | Open | The initiator who created it | Title, description, source, severity, plant, owner, approver with role `Car.Approver`, due date today or later |
| T2 | Open | Containment | Assigned owner | — |
| T3 | Containment | RootCauseAnalysis | Assigned owner | Containment action |
| T4 | RootCauseAnalysis | CorrectiveAction | Assigned owner | Root cause |
| T5 | CorrectiveAction | Verification | Assigned owner | Corrective action plan |
| T6 | Verification | Closed | An approver | Verification notes |
| T7 | Verification | CorrectiveAction | An approver | Comment |
| T8 | Any status except Closed or Cancelled | Cancelled | An approver | Comment |

Rules live in one class, `CarWorkflow`, in the domain project. The API calls `Evaluate` before it saves. The UI does not reimplement the table. `GET /api/v1/cars/{id}` returns `allowedTransitions` for the current user, and the detail page renders one button per value.

Fields can be edited only in the status where they belong.

| Field | When it can be edited | Who |
|---|---|---|
| Title, description, source, severity, plant, line, part number, owner, approver, due date | Draft | Creating initiator |
| Containment action | Containment | Assigned owner |
| Root cause | RootCauseAnalysis | Assigned owner |
| Corrective action plan | CorrectiveAction | Assigned owner |
| Verification notes | Verification | An approver |

An approver may reassign the owner while the CAR is not Closed or Cancelled. That is not a status change. The new owner is told.

Overdue: due date is before today, and status is not Closed or Cancelled. "Today" comes from `TimeProvider`, not from the machine clock inside the rule.

## 5. Screens

One Angular app. Four working pages after sign-in. Same pages for every role. Buttons change with `allowedTransitions` and with `CarWorkflow.CanEdit`.

### 5.1 Sign in

Email and password. Errors say the sign-in failed and do not reveal whether the email exists. After five failures the email is locked for five minutes. Success lands on the dashboard.

### 5.2 Dashboard

Counts by status, counts by severity, and the overdue count. Each count opens the list with that filter already applied. The numbers must match the list. No charts in the first slice. No ranking of people.

### 5.3 CAR list

Columns: number, title, status, severity, plant, owner, due date, overdue.

Filters: status, severity, plant, owner, overdue. Sort: due date, created date. Paging, 20 rows, maximum page size 50.

A primary action "New CAR" is shown to anyone who holds Initiator, Owner, or Approver, because Owner and Approver include initiator rights.

### 5.4 New CAR

| Field | Control | To save a draft | To open |
|---|---|---|---|
| Title | Text, max 200 | Required | Required |
| Description | Text area, max 4,000 | Required | Required |
| Source | Dropdown: Internal Audit, Customer Complaint, Production Nonconformance, Supplier | Required | Required |
| Severity | Dropdown: Low, Medium, High, Critical | Required | Required |
| Plant | Dropdown: Acme Rockets - Plant 1, Acme Rockets - Plant 2 | Required | Required |
| Line | Text | Optional | Optional |
| Part number | Text | Optional | Optional |
| Owner | Dropdown of users who can own a CAR | Optional | Required |
| Approver | Dropdown of users who hold `Car.Approver` | Optional | Required |
| Due date | Date, today or later | Optional | Required |

Two actions: **Save draft** and **Open**. Open is save plus transition T1. Missing fields are named. Nothing is saved when validation fails. The CAR number, initiator, and status are set by the server and shown after save.

### 5.5 CAR detail

Header: number, title, status as text, severity as text, plant, line, part, due date, overdue. Status is never colour alone.

Then the step panel: the text required for the current step, and only the next allowed buttons. Reject and cancel ask for a comment before the call is sent. A 409 response says "This CAR changed. Reload." and does not keep the stale edit.

Attachments panel: file name, size, type, uploaded by, uploaded at, a progress bar on upload, download, and remove when allowed.

History: newest first. Each row shows who, when, what changed, and the comment.

### 5.6 What each role sees on an open CAR they do not own

| Person | Buttons |
|---|---|
| Initiator who is not the owner or an approver | None, after the CAR has left Draft. They can still read and download. |
| Assigned owner | The single next step until Verification. No Close, Reject, or Cancel. |
| Approver | Close and Reject only on Verification. Cancel on any non-final CAR. Reassign owner. If they are also the assigned owner, the owner steps as well. |

## 6. Architecture

One web API and one Angular app. One SQL Server database. The browser never talks to SQL Server.

```mermaid
flowchart LR
    Browser[Angular on localhost:4200]
    Api[ASP.NET Core API]
    Domain[CarWorkflow and AttachmentRules]
    Db[(SQL Server CarDb)]
    Files[Private attachment folder]
    Outbox[Outbox dispatcher]
    Mail[Email sender]
    Teams[Teams notifier]

    Browser -->|HTTPS JSON cookie| Api
    Api --> Domain
    Api --> Db
    Api --> Files
    Api --> Db
    Outbox --> Db
    Outbox --> Mail
    Outbox --> Teams
```

| Project | Responsibility | Must not |
|---|---|---|
| `Car.Domain` | Entities, `CarWorkflow`, `AttachmentRules`, `NotificationRules` | Reference ASP.NET Core or EF Core |
| `Car.Application` | Use-case contracts and DTOs. No EF entities in the JSON | Reference EF or the database |
| `Car.Infrastructure` | EF Core, file store, senders, seed, dispatcher | Decide whether a transition is legal |
| `Car.Api` | HTTP, cookies, ProblemDetails, OpenAPI | Put workflow `if` statements in controllers |
| `web` | Screens | Duplicate the transition table |

The API calls application code. Application code calls interfaces. Infrastructure implements those interfaces: `IAttachmentStore`, `IEmailSender`, `ITeamsNotifier`, `ICarNumberAllocator`, `INotificationRedirect`.

Chosen shape, recorded in section 16: controllers rather than minimal APIs, Angular as a separate app rather than inside the API project, local SQL Server rather than SQLite, local files rather than Blob.

## 7. Domain model

| Type | Fields |
|---|---|
| CorrectiveActionRequest | Id, Number, Title, Description, Source, Severity, Plant, Line, PartNumber, InitiatorId, OwnerId, ApproverId, DueDate, ContainmentAction, RootCause, CorrectiveActionPlan, VerificationNotes, Status, CreatedAt, ClosedAt, RowVersion |
| CarAttachment | Id, CarId, FileName (display only), ContentType, SizeBytes, Sha256, StoredName, UploadedBy, UploadedAt, DeletedBy, DeletedAt |
| CarHistoryEntry | Id, CarId, Timestamp, UserId, Action, FromStatus, ToStatus, Field, OldValue, NewValue, Comment |
| NotificationOutboxEntry | Id, CarId, EventType, Channel, Recipient, PayloadJson, CreatedAt, Attempts, NextAttemptAt, SentAt, LastError, DedupKey |
| AppUser | Id, Email, DisplayName, PasswordHash, Roles |

Number format is `CAR-YYYY-NNNN`. Numbers are never reused. The next value comes from SQL sequence `CarNumberSequence`, which starts at 21 so it does not collide with the seed file. The application does not compute `MAX(number) + 1`.

Limits: title 200, description and step text 4,000, comment 2,000.

Source values: `InternalAudit`, `CustomerComplaint`, `ProductionNonconformance`, `Supplier`.

Severity values: `Low`, `Medium`, `High`, `Critical`.

## 8. API

Base path `/api/v1`. JSON, camelCase. The signed-in user is the cookie principal, never an id in the body. Errors are ProblemDetails. A successful create returns 201. A refused transition returns 400 with the reason from `CarWorkflow`. A missing CAR returns 404. A stale `rowVersion` returns 409 with title "This CAR changed. Reload."

`POST /api/v1/cars` accepts header `Idempotency-Key`. The same key and the same user return the original CAR instead of creating a second one.

### 8.1 Create draft

`POST /api/v1/cars`

```json
{
  "title": "Weld porosity on frame batch AR-1042",
  "description": "Sample welds failed the visual check.",
  "source": "ProductionNonconformance",
  "severity": "High",
  "plant": "Acme Rockets - Plant 1",
  "line": "Fabrication A",
  "partNumber": "AR-1042",
  "ownerId": null,
  "approverId": null,
  "dueDate": null
}
```

The server sets number, initiator, status `Draft`, and `createdAt`.

### 8.2 Update

`PUT /api/v1/cars/{id}`

Body is `UpdateCarRequest` plus `rowVersion`. Only fields that `CarWorkflow.CanEdit` allows for this user and status are written. Other fields in the body are ignored, not applied.

### 8.3 Transition

`POST /api/v1/cars/{id}/transitions`

```json
{
  "toStatus": "Containment",
  "comment": null,
  "containmentAction": "Quarantine 120 frames",
  "rootCause": null,
  "correctiveActionPlan": null,
  "verificationNotes": null,
  "rowVersion": "<current token>"
}
```

The server loads the CAR, calls `CarWorkflow.Evaluate`, writes the new status and the step text, writes history, and writes outbox rows, in one transaction.

### 8.4 Reassign owner

`POST /api/v1/cars/{id}/owner`

```json
{ "ownerId": "<user id>", "rowVersion": "<current token>" }
```

Approver only. Status unchanged. History records old and new owner. One email outbox row for the new owner.

### 8.5 Read

`GET /api/v1/cars?status=&severity=&plant=&ownerId=&overdue=&sort=dueDate|createdAt&page=1&pageSize=20`

`GET /api/v1/cars/{id}` returns the CAR, history newest first, attachment metadata, and `allowedTransitions`.

`GET /api/v1/cars/summary` returns counts by status, counts by severity, and `overdue`.

`GET /api/v1/users` returns id, display name, email, and roles, for the owner and approver dropdowns.

### 8.6 Attachments

`POST /api/v1/cars/{id}/attachments` as multipart. The file is streamed. It is not held whole in memory.

`GET /api/v1/cars/{id}/attachments/{attachmentId}` streams the bytes with `Content-Disposition: attachment` and `X-Content-Type-Options: nosniff`.

`DELETE /api/v1/cars/{id}/attachments/{attachmentId}` sets `DeletedAt` and `DeletedBy`. The file stays on disk.

### 8.7 Sign-in, outside `/api`

| Method | Path | Auth |
|---|---|---|
| POST | `/auth/login` | Anonymous. Body `{ email, password }` |
| POST | `/auth/logout` | Cookie |
| GET | `/auth/me` | Cookie. Returns id, display name, email, roles |

### 8.8 Operations

| Method | Path | Purpose |
|---|---|---|
| GET | `/health` | Process is up. Does not touch the database |
| GET | `/health/ready` | Database and attachment folder are reachable |
| GET | `/openapi/v1.json` | Generated contract |
| POST | `/api/v1/admin/reminders/run` | Approver only. Runs the due-soon and overdue job once, so the demo does not wait until 07:00 |

## 9. Database

Database `CarDb` on local SQL Server. Windows authentication. Connection string has no password. Migrations are in source control and are applied with `dotnet ef database update` before the API starts. The API does not migrate on startup.

| Table | Notes |
|---|---|
| Users | Email unique. Password hash only |
| UserRoles | `(UserId, Role)` |
| Cars | Unique `Number`. Rowversion. Indexes on status, due date, owner, plant |
| CarHistory | Append-only. Trigger `TR_CarHistory_BlockChange` rejects update and delete |
| CarAttachments | Metadata. Bytes are not in SQL |
| NotificationOutbox | Unique `DedupKey` |
| CarNumberSequence | Starts at 21 |

Timestamps are `datetimeoffset` in UTC. Due date is a `date`.

History is inserted in the same `SaveChanges` as the CAR or attachment change. If history fails, the change rolls back.

## 10. Attachments

| Rule | Value |
|---|---|
| Size | 25 MB maximum, checked in Kestrel form limits and again in `AttachmentRules` |
| Count | 20 files per CAR, not counting soft-deleted files |
| Types | `.jpg`, `.jpeg`, `.png`, `.heic`, `.pdf`, `.docx`, `.xlsx`, `.pptx`, `.txt`, `.csv` |
| Content | Magic bytes must match the extension. A renamed `.exe` is rejected. Text that starts with `MZ` or `PK` is rejected |
| Name on disk | `{carId}/{attachmentId}`. The user's file name is display text only and is never a path |
| Hash | SHA-256 stored on the row |
| Folder | `%LOCALAPPDATA%\Car\attachments`, outside the web site |
| Download | API only, after a CAR role check. No public URL |
| Delete | Soft delete. File kept |

`AttachmentRules.RejectionReason` is the single check. The endpoint returns that sentence to the user.

## 11. Notifications

`NotificationRules` is one table-driven class. Tests call it directly.

| Event | Email | Teams channel |
|---|---|---|
| Opened | Owner and approver | Yes, one card |
| Owner reassigned | New owner | No |
| Sent to verification | Approver | No |
| Rejected | Owner | No |
| Closed | Initiator and owner | Yes |
| Cancelled | Initiator and owner | Yes |
| Due soon | Owner, once, three days before the due date | No |
| Overdue | Owner, once a day while overdue. High and Critical also email the approver | One daily digest |

The payload is number, title, severity, status, due date, what changed, and a localhost link. It does not contain description, root cause, corrective plan, verification notes, comments, or file bytes.

Outbox rows are written in the same transaction as the transition. `DedupKey` is `{event}:{carId}:{recipient}` and, for reminders, the date. A second insert with the same key does not create a second row.

`OutboxDispatcher` is a single background service. It sends due rows, sets `SentAt`, or sets `LastError` and a later `NextAttemptAt` with back-off. It stops after a fixed attempt count and logs that row. The user's HTTP call has already finished successfully.

`ReminderJob` uses `TimeProvider`. It runs once a day at 07:00 plant time while the API process is running, and on demand from the admin route for the demo.

Recipients come from the user row on the server. `INotificationRedirect` replaces every email recipient when `Notifications:RedirectAllEmailTo` is set. Until a test mailbox and a Teams bot exist, the senders log the message and do not contact a real person. Slack is not used. Seed import writes no outbox rows. `@acme.test` addresses are not delivery addresses.

## 12. Security

| Topic | Design |
|---|---|
| Sign-in | Local email and password. One method. Not Google, not Microsoft, not Entra |
| Password | `PasswordHasher`, salted adaptive hash |
| Session | Cookie `Car.Auth`, HttpOnly, SameSite=Lax, Secure on HTTPS. Not stored in `localStorage` |
| CSRF | State-changing requests other than login send `X-Requested-With`. The Angular interceptor sets it |
| Anonymous `/api` | Denied. 401 |
| No CAR role | 403 from `ApiRoleGate` |
| Lockout | 5 failures, then 5 minutes |
| Secrets | Demo password and JWT signing key are in `appsettings.json` so every machine can seed and sign in |
| Logging | Do not log cookies, tokens, or the body of long text fields |
| Errors | ProblemDetails. No stack trace |
| Identity source | Cookie claims. Resource checks use that user id against initiator and owner |

Sign-in for the demo is the real cookie flow. A fake test-auth handler may exist inside the test project only. It is not registered in the API the demo runs.

## 13. Audit

Each history row stores user, UTC time, action, from status, to status, field, old value, new value, and comment, as applicable.

| Action | When |
|---|---|
| Created | Draft saved |
| FieldChanged | An allowed field changes |
| Transition | Status changes, including reject and cancel |
| AttachmentAdded | Upload committed |
| AttachmentRemoved | Soft delete |
| SeedImport | One row when a CSV row is inserted. Not a reconstructed life story |

The detail page lists these newest first. There is no API to edit or delete a history row. The SQL trigger blocks update and delete even if a later bug tries.

## 14. Seed data

File: `data/car-seed.csv`. Twenty rows, `CAR-2026-0001` through `CAR-2026-0020`.

| Status | Count |
|---|---|
| Draft | 2 |
| Open | 3 |
| Containment | 3 |
| RootCauseAnalysis | 3 |
| CorrectiveAction | 3 |
| Verification | 2 |
| Closed | 2 |
| Cancelled | 2 |

Import rules:

- Match initiator, owner, and approver by the `@acme.test` email already in `Users`.
- Keep the number from the file.
- If that number already exists, skip the row. Do not overwrite.
- Write one `SeedImport` history row. Do not invent the earlier steps.
- Write no notifications.
- Running the import twice still leaves 20 CARs.
- Users are seeded separately from this file, from `DemoUsers`, when the users table is empty.

`CAR-2026-0019` is a draft with no owner. `CAR-2026-0020` is a draft that already has an owner and an approver. Both stay drafts until a person opens them.

## 15. Testing

Tests are written from this document and from the requirement ids, then run with `dotnet test` on this machine. A test that only repeats the production code without asserting the rule does not count.

| Test | Proves |
|---|---|
| Workflow, each T1–T8 allowed case | The happy path and reject and cancel |
| Workflow, wrong person | Owner cannot close. Initiator cannot move an open CAR. Owner cannot cancel |
| Workflow, missing field | Past due date, missing containment, missing comment on reject |
| Workflow, final state | Closed and Cancelled reject every move |
| Concurrency | Second save with an old row version returns 409 and does not change the row |
| Endpoint security | Every `/api/*` route without a cookie returns 401. `norole@acme.test` returns 403 |
| Attachments | 25 MB rejected, 20-file cap, `.exe` renamed to `.pdf` rejected, JPEG accepted, download without a role refused |
| Notifications | Correct recipients, one outbox row per dedup key, payload has no long text, transition still commits when the sender throws, redirect mailbox is used when configured |
| Reminder | A test clock moves forward. The test does not sleep until the next day |
| Seed | Second import does not duplicate `CAR-2026-0001` and does not write outbox rows |

No test holds an ACS key or a Teams secret. No test sends real mail.

## 16. Decisions

These are the choices that were open in the Polaris guidelines. They are accepted for this build.

| Id | Choice | Reason |
|---|---|---|
| D1 | Local email and password | Google and Microsoft need an app registration that is not available today. The brief allows one of the three methods |
| D2 | SQL Server database `CarDb` | The required stack, already installed on this machine |
| D3 | EF Core 10.0.11 | EF Core 11 does not run on .NET 10 |
| D4 | Private folder for files, behind `IAttachmentStore` | No Blob account in the room. The interface can be swapped later |
| D5 | SQL sequence for CAR numbers, start at 21 | Two creates at once cannot take the same number. Seed rows stay 0001–0020 |
| D6 | History in the same transaction, plus a SQL trigger | The CAR and its audit row cannot commit apart. The app cannot edit history |
| D7 | Outbox with logging senders until a test mailbox and a Teams bot are provided | The save must succeed when email is down. No message goes to a real person. Slack is not a stand-in |
| D8 | Angular calls the API. It does not own the workflow | One state machine. `allowedTransitions` is the UI contract |
| D9 | Controllers and a separate Angular app | Same shape as the team's other .NET and Angular systems. The brief allows this |
| D10 | OpenAPI is available on the local demo | Judges and the UI need the contract. This app is not a shared production host |

A later change that contradicts a row above is written here before the code changes.

## 17. Build order

The foundation already matches sections 6, 7, 9, and 12: projects, `CarWorkflow`, `AttachmentRules`, tables, sequence, history trigger, cookie sign-in, eight users, health, OpenAPI, and the Angular sign-in shell.

Implementation from this point follows the sections above, in this order, so people can work at the same time:

| Work | Spec sections | Finished when |
|---|---|---|
| CAR API | 4, 7, 8.1–8.5, 9, 13 | Draft to Closed, reject, cancel, and 409 |
| Screens | 5, 8 | Three roles complete the demo path in the browser |
| Attachments | 3, 8.6, 10 | JPEG saved, bad file refused, remove stays in history |
| Notifications | 11 | Open queues owner and approver once. A failed sender does not undo the save |
| Seed and tests | 14, 15 | Import twice leaves 20 CARs. `dotnet test` passes |

## 18. Demo script

Fifteen minutes, on this machine, with synthetic data. Then show `dotnet test`.

1. Sign in as `initiator-a@acme.test`. Create "Weld porosity on frame batch AR-1042", severity High, plant Acme Rockets - Plant 1. Attach a photo. Assign `owner-a@acme.test` and `approver-a@acme.test`. Open it.
2. Upload a file over 25 MB and an `.exe`. Both are rejected.
3. Sign in as the owner. Record containment "Quarantine 120 frames", the root cause, and the corrective plan. Attach a PDF work instruction. Send it to verification.
4. Sign in as the approver. Reject once with a comment. After the owner updates the plan, close it with verification notes.
5. Show the history, including both attachment rows, and the dashboard counts.
6. Run the reminder against a past-due seeded CAR. Show the outbox row. If a test mailbox is configured, show that the mail arrived there and nowhere else.
7. State anything that was cut, in the cut order from section 2.

## 19. Trace to the Polaris requirements

| Requirement | Where this design meets it |
|---|---|
| FR-01, FR-02, US-01, US-02 | Sections 4, 5.4, 8.1, 8.3 |
| FR-03 | Section 8.4 |
| FR-04, FR-10, FR-11, US-03, US-04 | Sections 4 and 5.5 |
| FR-05 | Sections 8 and 9, rowversion, 409 |
| FR-20, FR-21, FR-22, US-06 | Sections 9 and 13 |
| FR-30, FR-31, US-05 | Sections 5.2, 5.3, 8.5 |
| FR-40 to FR-46, US-08 | Section 11 |
| FR-50 to FR-56, US-07 | Section 10 |
| NFR-01, NFR-02, NFR-04 | Section 12 |
| NFR-05 | Section 14 |
| NFR-06, NFR-09 | Sections 6 and 8.8 |
| C1–C13 in the architecture guidelines | Sections 6, 12, and 16 |
