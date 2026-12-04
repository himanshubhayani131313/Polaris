# Reminder background service

This guide describes the reminder demo as it currently works in Polaris. It sends email notifications only; there is no Teams reminder or digest.

## End-to-end flow

```text
Car.Api starts
  -> Program.cs calls AddCarInfrastructure(...)
  -> DI registers ReminderBackgroundService as a hosted service
  -> hosted service reads Reminders:PlantTimeZone
  -> hosted service creates a scope and calls ReminderService.ProcessAsync(...)
  -> ReminderService reads open static items and role-based recipients
  -> date / priority rules decide whether an email reminder is due
  -> notification log checks the deduplication key
  -> IEmailSender sends the email message
  -> current LoggingEmailSender writes a demo-only log entry
```

`ReminderBackgroundService` runs one immediate pass when the API starts, then checks again every minute. Each pass gets a new DI scope and resolves the scoped `ReminderService`.

The service converts the current UTC time to the configured plant time zone before making date comparisons:

- **Due soon:** one reminder to each Owner when the plant date is exactly three calendar days before the item's due date.
- **Overdue:** at 07:00 plant time, send to the Owner daily while the item remains overdue. For High/Critical items, also send to the Approver.
- **Open items only:** the in-memory repository excludes Draft, Closed, and Cancelled items.
- **No email:** skip that recipient and log a warning. A High/Critical overdue item without an Approver logs a warning and still notifies the Owner.

The deduplication key is checked before sending:

- Due soon: item + user role recipient, with no date, so it is sent once for that item and recipient.
- Overdue: item + user role recipient + plant date, so it is sent once per item, recipient, and plant day.

## Files and responsibilities

| File | Responsibility |
|---|---|
| `src/Car.Api/Program.cs` | Adds infrastructure services during API startup. |
| `src/Car.Api/appsettings.json` | Selects the plant time zone and repository provider. |
| `src/Car.Infrastructure/DependencyInjection.cs` | Registers the hosted service and chooses in-memory or EF repository implementations. |
| `src/Car.Infrastructure/Reminders/ReminderBackgroundService.cs` | Runs the periodic background loop and creates a scope per pass. |
| `src/Car.Application/Reminders/ReminderService.cs` | Applies due-soon/overdue rules, selects recipients by role name, deduplicates, and calls the email sender. |
| `src/Car.Application/Reminders/ReminderContracts.cs` | Reminder item/user models, `RoleNames`, and repository interfaces. |
| `src/Car.Application/Reminders/PlantTimeZone.cs` | Resolves Windows or IANA time-zone IDs. |
| `src/Car.Infrastructure/Reminders/InMemoryReminderRepositories.cs` | Static demo items, demo Owner/Approver, and in-memory notification log. |
| `src/Car.Infrastructure/Reminders/EfReminderRepositories.cs` | Future EF repository stubs; currently return no data and do not write a persistent log. |
| `src/Car.Infrastructure/Notifications/LoggingSenders.cs` | Current `IEmailSender` implementation; logs the recipient and subject but does not deliver email. |
| `tests/Car.Domain.Tests/ReminderServiceTests.cs` | Tests reminder rules using a fixed clock, in-memory repositories, and a fake email sender. |

## Static demo data and settings

Default settings in `src/Car.Api/appsettings.json`:

```json
"Reminders": {
  "PlantTimeZone": "India Standard Time",
  "RepositoryProvider": "InMemory"
}
```

The in-memory item repository creates three demo items relative to the current plant date:

1. `Demo due soon` is due in three days, so it is eligible on startup.
2. `Demo overdue critical` is one day overdue, High/Critical priority, and has an Owner and Approver.
3. `Demo closed (no reminder)` is closed and must be ignored.

The demo recipient addresses are `owner-a@acme.test` and `approver-a@acme.test`. These are sample addresses, not real mailboxes.

To select the EF stubs later, set `Reminders:RepositoryProvider` to `EF`. This does **not** make database reminders work yet: the stubs intentionally return empty data and have TODO comments for the eventual queries and persistence.

## Run and verify locally

From the repository root, run:

```powershell
dotnet run --project src\Car.Api --launch-profile http
```

Look in the API terminal for a line similar to:

```text
DEMO EMAIL ONLY (not delivered): To=owner-a@acme.test; Subject=Reminder: Demo due soon is due soon.
```

That confirms the hosted service ran and reached the email sender. It does **not** mean an email arrived in an inbox. The current sender is a logging stand-in; an SMTP/ACS provider and its configuration are needed for actual delivery. The current log prints recipient and subject, while the message body is composed in `ReminderService`.

Run the unit tests from the repository root with:

```powershell
dotnet test tests\Car.Domain.Tests\Car.Domain.Tests.csproj
```

## Current demo limitations

- The in-memory notification log is lost when the API process restarts. Restart-safe deduplication requires persistent storage.
- The EF repositories are stubs; no database data is fetched or saved for reminders yet.
- The API process must remain running for reminders to be checked.
- Actual email delivery is not configured.
- The screenshot mentions a daily Teams digest for overdue work; it is intentionally omitted because this implementation is email-only.
