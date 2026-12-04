# CAR — Database design

Present this from the browser, not from this preview. Open `database.html` in this folder. The tables and the links between them are drawn there. The notes below are the column source.

SQL Server database `CarDb` on this machine. Windows authentication. No password in the connection string.

The API does not create or alter tables on startup. Apply the migration first:

```powershell
dotnet ef database update --project src/Car.Infrastructure --startup-project src/Car.Api
```

All dates and times except `DueDate` are stored as UTC `datetimeoffset`. `DueDate` is a `date`.

---

## 1. Entity relationship

```mermaid
erDiagram
    Users ||--o{ UserRoles : has
    Users ||--o{ Cars : initiates
    Users ||--o{ Cars : owns
    Users ||--o{ Cars : approves
    Cars ||--o{ CarHistory : records
    Cars ||--o{ CarAttachments : holds
    Cars ||--o{ NotificationOutbox : queues
    Users ||--o{ CarHistory : writes
    Users ||--o{ CarAttachments : uploads

    Users {
        uniqueidentifier Id PK
        nvarchar Email UK
        nvarchar DisplayName
        nvarchar PasswordHash
    }
    UserRoles {
        uniqueidentifier UserId PK
        nvarchar Role PK
    }
    Cars {
        uniqueidentifier Id PK
        nvarchar Number UK
        nvarchar Status
        date DueDate
        rowversion RowVersion
    }
    CarHistory {
        uniqueidentifier Id PK
        uniqueidentifier CarId
        datetimeoffset Timestamp
        nvarchar Action
    }
    CarAttachments {
        uniqueidentifier Id PK
        uniqueidentifier CarId
        nvarchar StoredName
        datetimeoffset DeletedAt
    }
    NotificationOutbox {
        uniqueidentifier Id PK
        nvarchar DedupKey UK
        datetimeoffset SentAt
    }
```

`CarNumberSequence` is a SQL Server sequence, not a table. It starts at 21 and steps by 1. The first CAR created in the app is `CAR-2026-0021`. Seed rows already use `0001` through `0020`.

File bytes are not in SQL. They sit in `%LOCALAPPDATA%\Car\attachments\{carId}\{attachmentId}`.

---

## 2. Users

Application accounts. Separate from the CAR seed file. Inserted once, when the table is empty.

| Column | Type | Null | Rule |
|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |
| Email | nvarchar(200) | No | Unique. `@acme.test` only in this build |
| DisplayName | nvarchar(200) | No | Shown on the CAR and in history |
| PasswordHash | nvarchar(500) | No | Salted adaptive hash. The password is never stored |

Index: unique `IX_Users_Email`.

Seeded rows:

| Email | Role |
|---|---|
| initiator-a@acme.test | Car.Initiator |
| initiator-b@acme.test | Car.Initiator |
| owner-a@acme.test | Car.Owner |
| owner-b@acme.test | Car.Owner |
| owner-c@acme.test | Car.Owner |
| approver-a@acme.test | Car.Approver |
| approver-b@acme.test | Car.Approver |
| norole@acme.test | none |

---

## 3. UserRoles

| Column | Type | Null | Rule |
|---|---|---|---|
| UserId | uniqueidentifier | No | Primary key, part 1. Foreign key to Users.Id |
| Role | nvarchar(50) | No | Primary key, part 2 |

Allowed role text: `Car.Initiator`, `Car.Owner`, `Car.Approver`.

A user may have more than one row. `norole@acme.test` has no row. Users cannot insert their own role.

---

## 4. Cars

One row is one corrective action request.

| Column | Type | Null | Rule |
|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |
| Number | nvarchar(20) | No | Unique. `CAR-YYYY-NNNN`. Never reused |
| Title | nvarchar(200) | No | |
| Description | nvarchar(4000) | No | |
| Source | int | No | 0 InternalAudit, 1 CustomerComplaint, 2 ProductionNonconformance, 3 Supplier |
| Severity | int | No | 0 Low, 1 Medium, 2 High, 3 Critical |
| Plant | nvarchar(200) | No | `Acme Rockets - Plant 1` or `Acme Rockets - Plant 2` |
| Line | nvarchar(200) | Yes | |
| PartNumber | nvarchar(100) | Yes | |
| InitiatorId | uniqueidentifier | No | User who created it. Not a database user login |
| OwnerId | uniqueidentifier | Yes | Required before status leaves Draft |
| ApproverId | uniqueidentifier | Yes | Required before Open. That user must have `Car.Approver` |
| DueDate | date | Yes | Required before Open. Today or later at the moment of Open |
| ContainmentAction | nvarchar(4000) | Yes | Required to leave Containment |
| RootCause | nvarchar(4000) | Yes | Required to leave RootCauseAnalysis |
| CorrectiveActionPlan | nvarchar(4000) | Yes | Required to leave CorrectiveAction |
| VerificationNotes | nvarchar(4000) | Yes | Required to enter Closed |
| Status | int | No | See the status table below |
| CreatedAt | datetimeoffset | No | UTC |
| ClosedAt | datetimeoffset | Yes | Set only when status becomes Closed |
| RowVersion | rowversion | No | Changes on every update. Sent to the client and required on the next write |

Indexes:

| Name | Columns |
|---|---|
| Unique on Number | Number |
| IX_Cars_Status | Status |
| IX_Cars_DueDate | DueDate |
| IX_Cars_OwnerId | OwnerId |
| IX_Cars_Plant | Plant |

Status values:

| Value | Name | Meaning |
|---|---|---|
| 0 | Draft | Saved, not yet assigned into the live queue |
| 1 | Open | Owner and approver named. Work has not started |
| 2 | Containment | Short-term hold so the problem does not spread |
| 3 | RootCauseAnalysis | Owner is recording why it happened |
| 4 | CorrectiveAction | Owner is recording the permanent fix. Also the landing stage after a reject |
| 5 | Verification | Waiting for the approver |
| 6 | Closed | Approver accepted the fix. Final |
| 7 | Cancelled | Approver stopped it. Final |

Overdue is not a column. A CAR is overdue when `DueDate < today` and `Status` is not 6 or 7.

---

## 5. CarHistory

Append-only. One row per create, field change, stage change, comment, attachment add, attachment remove, or seed import.

| Column | Type | Null | Rule |
|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |
| CarId | uniqueidentifier | No | The CAR. Indexed |
| Timestamp | datetimeoffset | No | UTC |
| UserId | uniqueidentifier | No | Who did it |
| Action | nvarchar(50) | No | Created, FieldChanged, Transition, AttachmentAdded, AttachmentRemoved, SeedImport |
| FromStatus | nvarchar(40) | Yes | Set on Transition |
| ToStatus | nvarchar(40) | Yes | Set on Transition |
| Field | nvarchar(80) | Yes | Set on FieldChanged |
| OldValue | nvarchar(4000) | Yes | Previous value |
| NewValue | nvarchar(4000) | Yes | New value |
| Comment | nvarchar(2000) | Yes | Required in the app for reject and cancel |

Index: `IX_CarHistory_CarId`.

Trigger `TR_CarHistory_BlockChange` is `INSTEAD OF UPDATE, DELETE`. It throws `Car history cannot be changed.` The application has no update or delete method for this table.

A history row is inserted in the same transaction as the CAR or attachment change. If the history insert fails, the CAR change is rolled back.

Seed import writes one row with action `SeedImport`. It does not invent the earlier stage history.

---

## 6. CarAttachments

Metadata only.

| Column | Type | Null | Rule |
|---|---|---|---|
| Id | uniqueidentifier | No | Primary key. Also the file id on disk |
| CarId | uniqueidentifier | No | Indexed |
| FileName | nvarchar(260) | No | Original name for display. Never used as a path |
| ContentType | nvarchar(120) | No | Stored type sent back on download |
| SizeBytes | bigint | No | Server-measured. Maximum 26,214,400 (25 MB) |
| Sha256 | nvarchar(64) | No | Hash of the bytes |
| StoredName | nvarchar(200) | No | `{carId}/{attachmentId}` |
| UploadedBy | uniqueidentifier | No | |
| UploadedAt | datetimeoffset | No | UTC |
| DeletedBy | uniqueidentifier | Yes | Set on soft delete |
| DeletedAt | datetimeoffset | Yes | Null means the file is still on the CAR |

At most 20 rows per CAR have `DeletedAt` null.

After the CAR status is Closed or Cancelled, the application refuses insert and refuses setting `DeletedAt`.

Download reads the file only after the API has checked the cookie and the CAR role.

---

## 7. NotificationOutbox

One row is one logical message. The user's save and these rows commit together.

| Column | Type | Null | Rule |
|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |
| CarId | uniqueidentifier | Yes | Null only for a daily digest that lists many CARs |
| EventType | nvarchar(50) | No | Opened, Reassigned, SentToVerification, Rejected, Closed, Cancelled, DueSoon, Overdue |
| Channel | nvarchar(20) | No | `Email` or `Teams` |
| Recipient | nvarchar(200) | No | Email address, or the test Teams channel name |
| PayloadJson | nvarchar(max) | No | Number, title, severity, status, due date, what changed, link. No long text and no file bytes |
| CreatedAt | datetimeoffset | No | UTC |
| Attempts | int | No | Starts at 0 |
| NextAttemptAt | datetimeoffset | No | Dispatcher picks rows where this is due and `SentAt` is null |
| SentAt | datetimeoffset | Yes | Null until the sender accepts it |
| LastError | nvarchar(max) | Yes | Last failure. The CAR is not rolled back |
| DedupKey | nvarchar(300) | No | Unique |

Indexes: unique `IX_NotificationOutbox_DedupKey`, and `IX_NotificationOutbox_SentAt`.

`DedupKey` shape:

| Kind | Key |
|---|---|
| Stage event | `{event}:{carId}:{recipient}` |
| Reminder | `{event}:{carId}:{date}:{recipient}` |
| Daily digest | `overdue-digest:{date}:{channel}` |

A second insert with the same key fails. The dispatcher does not create a second logical message. A provider can still deliver twice if it accepted the first send and the acknowledgement was lost.

`@acme.test` is not a delivery address. When `Notifications:RedirectAllEmailTo` is set, the stored recipient for email is that test mailbox instead.

No rows are written for a draft save, for containment, for root cause, or for the CSV import.

---

## 8. How a write fits together

```mermaid
flowchart TD
    A[API receives transition] --> B[Read Cars row and RowVersion]
    B --> C{Version matches?}
    C -->|No| D[409. No write]
    C -->|Yes| E[CarWorkflow allows this person and this stage]
    E -->|No| F[400. No write]
    E -->|Yes| G[Begin transaction]
    G --> H[Update Cars]
    G --> I[Insert CarHistory]
    G --> J[Insert NotificationOutbox when this stage sends mail]
    H --> K[Commit]
    I --> K
    J --> K
    K --> L[Background dispatcher sends later]
```

The dispatcher updates `NotificationOutbox` only. It does not update `Cars` or `CarHistory`.
