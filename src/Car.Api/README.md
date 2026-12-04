# CAR API

ASP.NET Core service for Corrective Action Requests. It is the HTTP edge of a four-project clean architecture. The product overview, roles, and how to run the whole app are in the [repository README](../../README.md). This file is what a reviewer should read about the server.

Target framework: `net10.0`. Nullable reference types and implicit usings are on.

## Projects

```
Car.Api               this project. Controllers, JWT, middleware, hosted dispatcher
Car.Application       ICarService, DTOs, ports (IEmailSender, IAttachmentStore, ...)
Car.Domain            CarWorkflow, AttachmentRules, entities, roles, statuses
Car.Infrastructure    EF Core, SQL Server, seed, local files, email and Teams senders
```

`Car.Domain` has no package references. `Car.Application` references only the domain. `Car.Infrastructure` references the application. `Car.Api` references application and infrastructure and is the only project that knows about HTTP.

The composition root is `Program.cs`. Feature services are registered by `AddCarInfrastructure` in `Car.Infrastructure/DependencyInjection.cs`. Controllers do not construct repositories.

## Request pipeline

Order in `Program.cs`:

1. `Cache-Control: no-store` on every response.
2. Exception handler (Problem Details for unexpected failures).
3. HTTPS redirection **only outside Development**, so the local proxy can stay on `http://localhost:5252`.
4. CORS policy `local-ui` for `http://localhost:4200` and `http://127.0.0.1:4200`.
5. Swagger UI at `/swagger`, before authentication, so the page itself loads. Try it out adds `X-Requested-With: CAR`.
6. Authentication, then authorization. The fallback policy requires an authenticated user.
7. `CsrfHeaderGate` — POST, PUT, PATCH, and DELETE must send `X-Requested-With`, except `POST /auth/login`.
8. `ApiRoleGate` — any `/api` path without a CAR role returns 401 if anonymous and 403 if signed in with no role.
9. Controllers.
10. After the host is built, `PrepareDatabaseAsync` migrates (Development) and seeds.

Anonymous exceptions are health checks, OpenAPI, and the login action. Logout is anonymous because the token lives in the browser. Calling logout with no token still returns 204.

## Coding pattern

| Rule | Where it shows up |
|---|---|
| One use-case interface | `ICarService` in `Car.Application/Cars`. `CarService` is the only implementation |
| DTOs are sealed records | `CarDtos.cs`. Controllers return those types. JSON is camelCase |
| Actor from claims | `CarsController.CurrentActor` reads `ClaimTypes.NameIdentifier` and the three role claims. The body cannot name the caller |
| Expected failure | `CarRequestException(statusCode, detail)`. Controllers catch it and return `Problem(...)` |
| Workflow | `CarWorkflow.Evaluate` and `CanView` / `CanEdit`. The service does not re-code the transition table |
| Cancellation | Async actions take `CancellationToken` and pass it to EF |
| Clock | `TimeProvider` injected into the service, the reminder runner, and auth |
| Idempotency | `POST /api/v1/cars` accepts `Idempotency-Key`. `CarIdempotencyStore` returns the same draft for a repeat |
| Concurrency | Updates and transitions send `rowVersion`. A mismatch is 409 |
| History | Inserted in the same `SaveChanges` as the CAR. The SQL trigger rejects later updates and deletes |
| Outbox | Notification rows use the same transaction. `OutboxDispatcher` is a hosted service and is the only sender |

`CarsController` is the template for a new CAR action: accept the DTO, call the service with `CurrentActor()`, map `CarRequestException` to Problem Details. Attachment and notification queries that are not use-cases go through `CarDbContext` in their own controllers and still call `CarWorkflow.CanView` before returning a row.

## Authentication

`JwtTokenIssuer` signs HS256 tokens.

| Setting | Value |
|---|---|
| Issuer | `car-api` |
| Audience | `car-web` |
| Lifetime | 8 hours from `DateTime.UtcNow` |
| Clock skew | 1 minute |
| Key | `Jwt:SigningKey` in configuration, at least 32 UTF-8 bytes. Missing or short fails startup |
| Name claim | `ClaimTypes.Name` |
| Role claim | `ClaimTypes.Role`, one per role |
| Subject | `sub`, mapped inbound to `ClaimTypes.NameIdentifier` |

`POST /auth/login` checks the password with `PasswordHasher`, then returns `LoginResponse` including `accessToken`. Five failures for the same email in `LoginThrottle` return 429 for five minutes. The plain password is never stored and never logged.

`GET /auth/me` returns the user described by the token.

## Configuration

| Key | Purpose |
|---|---|
| `ConnectionStrings:CarDb` | Required. The API throws on startup if it is missing |
| `Database:ApplyMigrationsOnStartup` | `false` in `appsettings.json`. `true` in `appsettings.Development.json` |
| `Seed:DemoPassword` | Hashed into any demo user that is not already in `Users` |
| `Jwt:SigningKey` | HMAC key |
| `Attachments:RootPath` | Empty means `%LOCALAPPDATA%\Car\attachments` |
| `Notifications:RedirectAllEmailTo` | Replaces every recipient. Committed value `car-demo@acme.test` |
| `Notifications:PublicBaseUrl` | Absolute links in the email body |
| `Notifications:AcsEndpoint` and `Notifications:SenderAddress` | Both set → `AcsEmailSender`. Either missing → `LoggingEmailSender` |
| `appsettings.Local.json` | Optional, gitignored, loaded last. Per-machine SQL login. Copy from `appsettings.Local.example.json` |

`CarDbContextFactory` reads `appsettings.json`, `appsettings.Development.json`, and `appsettings.Local.json` so `dotnet ef` uses the same connection as the running API.

`Seed:DemoPassword` and `Jwt:SigningKey` are in `appsettings.json`, so a new machine can start and seed without extra setup. A Development user-secret with the same name overrides the file on that machine only. Startup never deletes an existing user or role.

## Persistence

`CarDbContext` maps:

| Entity | Table |
|---|---|
| `AppUser` | `Users`, `UserRoles` |
| `CorrectiveActionRequest` | `Cars` |
| `CarHistoryEntry` | `CarHistory` |
| `CarAttachment` | `CarAttachments` |
| `NotificationOutboxEntry` | `NotificationOutbox` |

The initial migration is `20261204060207_InitialCreate`. It creates the tables, the rowversion, the history trigger, the indexes, and `CarNumberSequence` starting at 21.

Startup, when the flag is on, calls `GetPendingMigrationsAsync` and migrates only when something is pending. Seed failures are logged and do not stop the host. Migration failures propagate.

`DemoUserSeeder` inserts the three named demo users and the Acme users, skipping emails that already exist (ordinal ignore case). `CarSeedImporter` imports `data/car-seed.csv` for CAR numbers that are not already in `Cars`. Existing history rows are left alone, because the trigger blocks updates. A fresh import records action `SeedImport`.

## Attachments

`AttachmentsController` streams the upload through `AttachmentRules` (size, count, extension, magic bytes) and `IAttachmentStore`. The stored blob name is `{carId}/{attachmentId}`. Download sets `Content-Disposition: attachment` and `X-Content-Type-Options: nosniff`. Delete is a soft delete.

`LocalAttachmentStore` is the implementation. Replacing it with Blob storage means a new class behind `IAttachmentStore`. Callers do not change.

## Notifications

`CarService` writes outbox rows when a CAR is opened, reassigned, sent to verification, rejected, closed, or cancelled. `ReminderRunner` queues DueSoon (due date equals today + 3) and Overdue (due date before today). High and Critical overdue also mail the approver. Teams gets one digest per day.

`OutboxDispatcher` runs every 5 seconds, batch 20, max 5 attempts, back-off `2^Attempts` minutes. The email channel renders `EmailBody.FromPayload` and calls `IEmailSender`. Teams still posts the payload through `ITeamsNotifier`, which logs.

`POST /api/v1/admin/reminders/run` is limited to `Car.Approver`.

## Routes

| Method | Route | Controller |
|---|---|---|
| POST | `/auth/login` | `AuthController` |
| POST | `/auth/logout` | `AuthController` |
| GET | `/auth/me` | `AuthController` |
| GET | `/api/v1/cars` | `CarsController.List` — `search` covers number, title, part number |
| GET | `/api/v1/cars/summary` | `CarsController.Summary` |
| GET | `/api/v1/cars/{id}` | `CarsController.Get` |
| POST | `/api/v1/cars` | `CarsController.Create` |
| PUT | `/api/v1/cars/{id}` | `CarsController.Update` |
| POST | `/api/v1/cars/{id}/transitions` | `CarsController.Transition` |
| POST | `/api/v1/cars/{id}/comments` | `CarsController.Comment` |
| POST | `/api/v1/cars/{id}/owner` | `CarsController.Reassign` |
| GET | `/api/v1/users` | `UsersController` |
| POST/GET/DELETE | `/api/v1/cars/{id}/attachments/...` | `AttachmentsController` |
| GET | `/api/v1/cars/{id}/notifications` | `CarNotificationsController` |
| POST | `/api/v1/admin/reminders/run` | `RemindersController` |
| GET | `/health` | Liveness. No database check |
| GET | `/health/ready` | Database check tagged `ready` |
| GET | `/openapi/v1.json` | Generated OpenAPI document |

List default page size is 20. Sort defaults to `createdAt` newest first. `sort=dueDate` puts null due dates last.

## Tests

`tests/Car.Api.Tests` references this project and uses EF Core InMemory plus a fake `ICarService`. Controllers are constructed directly and given a service provider so `Problem()` can build Problem Details.

```powershell
dotnet test tests/Car.Api.Tests
dotnet test tests/Car.Domain.Tests
```

Covered here: login success, wrong password, lockout, logout, claims on `/auth/me`, JWT signing, list search and role, create 201, missing CAR 404, comment on a closed CAR 400, login throttle, and the HTML email body.

Stop a running `Car.Api` before a solution build. The process locks `src/Car.Api/bin`.

## Run

```powershell
dotnet run --project src/Car.Api --launch-profile http
```

| Profile | URL |
|---|---|
| `http` | http://localhost:5252 |
| `https` | https://localhost:7135 and http://localhost:5252 |

The launch profile sets `ASPNETCORE_ENVIRONMENT=Development`, which turns startup migration on.
