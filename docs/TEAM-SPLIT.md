# CAR — five people, one shared setup

The solution, database, sign-in, workflow rules, and Angular shell are already in place. Each person owns the files below and does not edit another person's files.

Shared password is `CarDemo-2026!` in `src/Car.Api/appsettings.json` (`Seed:DemoPassword`). Startup inserts a demo user only when that email is missing, and adds a missing role without deleting anyone.

Demo users (already seeded after the API starts):

| Email | Role |
|---|---|
| initiator-a@acme.test | Car.Initiator |
| initiator-b@acme.test | Car.Initiator |
| owner-a@acme.test | Car.Owner |
| owner-b@acme.test | Car.Owner |
| owner-c@acme.test | Car.Owner |
| approver-a@acme.test | Car.Approver |
| approver-b@acme.test | Car.Approver |
| norole@acme.test | none — must get 403 on `/api/*` |

Do not change `CarWorkflow`, `AttachmentRules`, `CarDbContext`, or the InitialCreate migration. Call them. A second migration needs a one-minute team check so two people do not add one at the same time.

JSON from the API is camelCase. The C# contracts are in `src/Car.Application/Cars/CarDtos.cs`.

---

## Person 1 — API workflow

**Story.** As an initiator, owner, or approver, I can create a CAR, open it, and move it only through the allowed steps, and every change is stored in history.

**Build**

- `POST /api/v1/cars` creates a Draft. The server assigns the number from `ICarNumberAllocator`. The initiator is the signed-in user. Call `CarWorkflow` before Open.
- `PUT /api/v1/cars/{id}` updates only fields `CarWorkflow.CanEdit` allows. Send the `rowVersion`. A stale version returns **409** with the message "This CAR changed. Reload."
- `POST /api/v1/cars/{id}/transitions` body is `TransitionCarRequest`. Call `CarWorkflow.Evaluate`. On success, save the new status and the step text, and write `CarHistory` in the **same** transaction.
- `POST /api/v1/cars/{id}/owner` body is `ReassignOwnerRequest`. Only an approver, and only when `CarWorkflow.CanReassignOwner` is true.
- `GET /api/v1/cars` filters by status, severity, plant, ownerId, and overdue. Sort by due date or created date. Page with `page` and `pageSize` (max 50).
- `GET /api/v1/cars/{id}` returns `CarDetail`, including history newest first and `allowedTransitions` for this user.
- `GET /api/v1/cars/summary` returns counts by status, counts by severity, and the overdue count. Overdue means the due date is before today and the status is not Closed or Cancelled.
- Use `TimeProvider` for "today". Return `ProblemDetails` for a bad transition (400) or a missing CAR (404).
- Write history for create, each field change, and each transition. Do not add an update or delete path for `CarHistory`.

**Files.** `src/Car.Api/Controllers/CarsController.cs`, `src/Car.Application/Cars/` (except the existing DTO file), `src/Car.Infrastructure/Cars/`.

**Done when.** Initiator A can draft and open a CAR, Owner A can walk it to Verification, Approver A can reject it and then close it, and a second save with an old row version returns 409.

---

## Person 2 — Screens

**Story.** As each role, I see only the actions I am allowed to take, and I can raise a CAR and follow it on one detail page.

**Build**

Replace the placeholder routes in `web/src/app`. Keep sign-in, the header, and the HTTP interceptor.

- Dashboard: counts by status, counts by severity, overdue count. Clicking a count opens the list with that filter.
- List: filter by status, severity, plant, owner, and overdue. Sort by due date and created date. Page the results.
- New CAR: the fields from the requirements. Title, description, source, severity, and plant are required to save a draft. Owner, approver, and due date are required to open. Owner and approver come from `GET /api/v1/users`.
- Detail: show the fields, a step panel, and one button per value in `allowedTransitions`. Do not invent extra buttons. Collect the required note for that step, then `POST .../transitions`. On 409, tell the user to reload.
- History timeline, newest first.
- Every input has a label. Status is text, not colour alone. Keyboard can reach every button.

**Files.** `web/src/app/pages/` and `web/src/app/cars/`. Do not change `core/auth.service.ts` or `core/api.interceptor.ts`.

**Done when.** Three browsers (or three sign-ins) can play initiator, owner, and approver through Draft to Closed, including one reject.

---

## Person 3 — Attachments

**Story.** As the initiator, the assigned owner, or an approver, I can attach a photo or a document, and a renamed or oversized file is rejected.

**Build**

- `POST /api/v1/cars/{id}/attachments` multipart, streamed, not buffered whole. Call `AttachmentRules.RejectionReason` with the extension, size, current file count, and the first bytes. Store with `IAttachmentStore` under `{carId}/{attachmentId}`. Save SHA-256. The user's file name is display text only.
- `GET /api/v1/cars/{id}/attachments/{attachmentId}` streams the file with `Content-Disposition: attachment` and `X-Content-Type-Options: nosniff`. Any signed-in CAR role can download. `norole` cannot.
- `DELETE` soft-deletes. The uploader or an approver can remove a file while the CAR is not Closed or Cancelled. The file stays on disk.
- Write a history row for add and remove in the same transaction.
- On the detail page, add an attachments panel: name, size, type, who, when, upload progress, download, remove. Person 2 owns the rest of that page, so add the panel as `web/src/app/cars/attachments/` and export one component Person 2 can drop in.

**Files.** `src/Car.Api/Controllers/AttachmentsController.cs`, `src/Car.Infrastructure/Attachments/` (the store class already exists — call it, do not replace the path rule), `web/src/app/cars/attachments/`.

**Done when.** A 5 MB JPEG is stored and downloaded, a 30 MB file and an `.exe` renamed to `.pdf` are rejected, and a removed file disappears from the list but stays in history.

---

## Person 4 — Notifications

**Story.** As an owner or approver, a notification is queued when a CAR needs me, and a failed send never undoes my save.

**Build**

- `NotificationRules` in the domain or application layer: one table of event, who gets email, and whether Teams is posted. Match the briefing. Events: opened, reassigned, sent to verification, rejected, closed, cancelled, due soon (once, 3 days before), overdue (daily).
- When Person 1 commits a transition, write `NotificationOutbox` rows in that **same** transaction. Agree the hook with Person 1: a method `QueueFor(car, event)` that Person 1 calls before `SaveChanges`.
- `OutboxDispatcher` is a `BackgroundService`. It sends due rows through `IEmailSender` and `ITeamsNotifier`, then sets `SentAt` or `LastError`. Retry with back-off. Cap the attempts.
- `DedupKey` is unique: `{event}:{carId}:{recipient}` and for reminders add the date.
- `INotificationRedirect` replaces every email recipient when `Notifications:RedirectAllEmailTo` is set. Leave it empty until a test mailbox exists. The logging sender is already registered. Do not send to a real person.
- Teams stays on `LoggingTeamsNotifier` unless a bot is provided. Do not use Slack.
- Payload is only number, title, severity, status, due date, what changed, and a localhost link. No description, root cause, comment, or file content.
- `ReminderJob` uses `TimeProvider` and can be triggered from `POST /api/v1/admin/reminders/run` for the demo, protected by the approver role.

**Files.** `src/Car.Application/Notifications/`, `src/Car.Infrastructure/Notifications/` (add the dispatcher next to the logging senders; do not delete those senders).

**Done when.** Opening a CAR creates two outbox rows (owner and approver), running the action again does not create a second row, and stopping the email sender still leaves the CAR saved.

---

## Person 5 — Seed and tests

**Story.** As a judge, I can start from the 20 synthetic CARs and the automated tests fail if auth, workflow, files, or notifications are wrong.

**Build**

- Import `data/car-seed.csv` with `dotnet run --project src/Car.Api -- --import-seed`. Match users by the email already in the database. Keep the supplied CAR numbers. Do not overwrite a CAR that already exists. Do not queue notifications. Write one history row per imported CAR with action `SeedImport`. New numbers from `ICarNumberAllocator` already start at 21, so they do not collide with `CAR-2026-0020`.
- `tests/Car.Api.Tests`: an unauthenticated call to every `/api/*` route returns 401. `norole@acme.test` returns 403.
- Extend workflow tests only where a required field or the wrong role is still missing. The happy path is already covered in `Car.Domain.Tests`.
- Attachment tests call `AttachmentRules` for 25 MB, 20 files, and a renamed exe. Notification tests use a fake sender: wrong recipient, duplicate dedup key, long text absent from the payload, and the user action still commits when the sender throws.

**Files.** `src/Car.Infrastructure/Seed/`, `tests/Car.Api.Tests/`.

**Done when.** Importing the CSV twice leaves 20 CARs, `dotnet test` passes, and the dashboard numbers match the imported rows.

---

## Run

```powershell
cd "D:\HCL Hackathon"
dotnet ef database update --project src/Car.Infrastructure --startup-project src/Car.Api
dotnet run --project src/Car.Api --launch-profile http
```

In a second terminal:

```powershell
cd "D:\HCL Hackathon\web"
npm start
```

Open `http://localhost:4200`. The API listens on `http://localhost:5252`. The Angular dev server proxies `/api`, `/auth`, `/health`, and `/openapi`.
