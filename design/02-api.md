# CAR — API document

Base URL on this machine: `http://localhost:5252`

JSON uses camelCase. The signed-in person is taken from the cookie. The body never supplies the acting user id.

Feature routes live under `/api/v1`. Sign-in routes live under `/auth` and are not under `/api`.

| Result | When |
|---|---|
| 200 | Read or update succeeded |
| 201 | CAR or attachment created |
| 204 | Sign-out, or attachment removed |
| 400 | Missing field, illegal stage change, or bad file. Body is ProblemDetails and includes the reason |
| 401 | No cookie on an `/api` or signed-in `/auth` route |
| 403 | Signed in, but no CAR role, or this person cannot act on this CAR |
| 404 | CAR or attachment id does not exist, or the attachment was removed |
| 409 | `rowVersion` is stale. Title: "This CAR changed. Reload." |
| 429 | Sign-in locked after 5 failures |

Errors do not include a stack trace.

`POST /api/v1/cars` accepts header `Idempotency-Key`. The same key for the same user returns the CAR already created.

Every state-changing call except `POST /auth/login` sends header `X-Requested-With: CAR`.

---

## 1. Sign-in

### POST /auth/login

Anonymous.

```json
{ "email": "initiator-a@acme.test", "password": "<demo password>" }
```

200:

```json
{
  "id": "00000000-0000-0000-0000-000000000000",
  "displayName": "Initiator A",
  "email": "initiator-a@acme.test",
  "roles": ["Car.Initiator"]
}
```

Sets cookie `Car.Auth`. HttpOnly. SameSite=Lax.

401 when the email or password is wrong. 429 when that email is locked.

### POST /auth/logout

Cookie required. 204. Clears the cookie.

### GET /auth/me

Cookie required. Same body as login. A user with no role still receives 200 here, with `"roles": []`. Their later `/api` calls return 403.

---

## 2. Users

### GET /api/v1/users

Any CAR role.

```json
[
  {
    "id": "00000000-0000-0000-0000-000000000000",
    "displayName": "Owner A",
    "email": "owner-a@acme.test",
    "roles": ["Car.Owner"]
  }
]
```

Used to fill the owner and approver dropdowns. The approver dropdown shows only users whose roles include `Car.Approver`.

---

## 3. CARs

### POST /api/v1/cars

Creates a Draft. Caller must hold Initiator, Owner, or Approver. The initiator is the signed-in user.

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

| Field | Rule |
|---|---|
| title | Required. Max 200 |
| description | Required. Max 4,000 |
| source | Required. `InternalAudit`, `CustomerComplaint`, `ProductionNonconformance`, `Supplier` |
| severity | Required. `Low`, `Medium`, `High`, `Critical` |
| plant | Required. `Acme Rockets - Plant 1` or `Acme Rockets - Plant 2` |
| line | Optional. Max 200 |
| partNumber | Optional. Max 100 |
| ownerId | Optional at create. Required before Open |
| approverId | Optional at create. Required before Open. That user must hold `Car.Approver` |
| dueDate | Optional at create. `YYYY-MM-DD`. Required before Open. Today or later |

201 returns the detail object in section 3.4. `status` is `Draft`. `number` is `CAR-2026-0021` or the next sequence value. A history row `Created` is written. No email is sent for a draft.

400 names the missing field and saves nothing.

### PUT /api/v1/cars/{id}

Updates fields that are legal for this status and this person. Send the current `rowVersion`.

```json
{
  "title": "Weld porosity on frame batch AR-1042",
  "description": "Sample welds failed the visual check.",
  "source": "ProductionNonconformance",
  "severity": "High",
  "plant": "Acme Rockets - Plant 1",
  "line": "Fabrication A",
  "partNumber": "AR-1042",
  "ownerId": "00000000-0000-0000-0000-000000000001",
  "approverId": "00000000-0000-0000-0000-000000000002",
  "dueDate": "2026-12-18",
  "containmentAction": null,
  "rootCause": null,
  "correctiveActionPlan": null,
  "verificationNotes": null,
  "rowVersion": "<token from the last GET>"
}
```

| Status | Fields the server will write |
|---|---|
| Draft | title, description, source, severity, plant, line, partNumber, ownerId, approverId, dueDate. Creator only |
| Containment | containmentAction. Assigned owner only |
| RootCauseAnalysis | rootCause. Assigned owner only |
| CorrectiveAction | correctiveActionPlan. Assigned owner only |
| Verification | verificationNotes. Approver only |
| Closed, Cancelled | none |

Other fields in the body are ignored. Each changed field writes `FieldChanged` history with old and new values. 200 returns the detail.

### POST /api/v1/cars/{id}/transitions

Moves the stage. This is the only way to change `status`.

```json
{
  "toStatus": "Verification",
  "comment": null,
  "containmentAction": null,
  "rootCause": null,
  "correctiveActionPlan": "Updated the work instruction and retrained the sample team.",
  "verificationNotes": null,
  "rowVersion": "<token>"
}
```

`toStatus` is one of `Open`, `Containment`, `RootCauseAnalysis`, `CorrectiveAction`, `Verification`, `Closed`, `Cancelled`.

| toStatus | Who | Body must include |
|---|---|---|
| Open | Creator | Owner, approver, and due date already on the CAR. Approver has the Approver role. Due date is today or later |
| Containment | Assigned owner | — |
| RootCauseAnalysis | Assigned owner | containmentAction in the body or already saved |
| CorrectiveAction from root cause | Assigned owner | rootCause |
| Verification | Assigned owner | correctiveActionPlan |
| Closed | Approver | verificationNotes |
| CorrectiveAction from Verification | Approver | comment |
| Cancelled | Approver | comment |

200 returns the detail. History action is `Transition`. Notification rows are written in the same save. 400 uses the sentence from the workflow, for example `Due date must be today or later.` or `Only the assigned owner can move this CAR.`

### POST /api/v1/cars/{id}/owner

Approver only. CAR must not be Closed or Cancelled. Status does not change.

```json
{
  "ownerId": "00000000-0000-0000-0000-000000000003",
  "rowVersion": "<token>"
}
```

200 returns the detail. History records the old and new owner. One email is queued for the new owner.

### GET /api/v1/cars

Any CAR role.

Query:

| Name | Meaning |
|---|---|
| status | One status name, or omit for all |
| severity | One severity, or omit |
| plant | Exact plant text, or omit |
| ownerId | Guid, or omit |
| overdue | `true` or `false`. Overdue means due date is before today and status is not Closed or Cancelled |
| sort | `dueDate` or `createdAt`. Default `dueDate` |
| page | Default 1 |
| pageSize | Default 20. Maximum 50 |

```json
{
  "items": [
    {
      "id": "00000000-0000-0000-0000-000000000010",
      "number": "CAR-2026-0008",
      "title": "Material label mismatch",
      "status": "Open",
      "severity": "Critical",
      "plant": "Acme Rockets - Plant 1",
      "partNumber": "AR-1008",
      "ownerId": "00000000-0000-0000-0000-000000000001",
      "ownerName": "Owner B",
      "dueDate": "2026-11-25",
      "overdue": true
    }
  ],
  "page": 1,
  "pageSize": 20,
  "total": 20
}
```

### GET /api/v1/cars/{id}

```json
{
  "id": "00000000-0000-0000-0000-000000000010",
  "number": "CAR-2026-0012",
  "title": "Weld sample inspection failure",
  "description": "A sample weld did not pass the documented visual check.",
  "source": "ProductionNonconformance",
  "severity": "Critical",
  "plant": "Acme Rockets - Plant 1",
  "line": "Fabrication A",
  "partNumber": "AR-1012",
  "initiatorId": "00000000-0000-0000-0000-000000000004",
  "initiatorName": "Initiator B",
  "ownerId": "00000000-0000-0000-0000-000000000001",
  "ownerName": "Owner C",
  "approverId": "00000000-0000-0000-0000-000000000002",
  "approverName": "Approver B",
  "dueDate": "2026-12-18",
  "containmentAction": "Held the affected samples for review.",
  "rootCause": "The setup checklist did not reflect the current setting.",
  "correctiveActionPlan": "Updated the checklist and retrained the sample team.",
  "verificationNotes": null,
  "status": "Verification",
  "overdue": false,
  "createdAt": "2026-11-07T08:40:00Z",
  "closedAt": null,
  "rowVersion": "<token>",
  "allowedTransitions": ["Closed", "CorrectiveAction", "Cancelled"],
  "history": [
    {
      "timestamp": "2026-11-07T08:40:00Z",
      "action": "Transition",
      "fromStatus": "CorrectiveAction",
      "toStatus": "Verification",
      "field": null,
      "oldValue": null,
      "newValue": null,
      "comment": null,
      "userName": "Owner C"
    }
  ]
}
```

`allowedTransitions` is calculated for the signed-in user. The screen renders only those buttons. `history` is newest first.

`rowVersion` is sent back on every update, transition, and owner change.

### GET /api/v1/cars/summary

```json
{
  "byStatus": {
    "Draft": 2,
    "Open": 3,
    "Containment": 3,
    "RootCauseAnalysis": 3,
    "CorrectiveAction": 3,
    "Verification": 2,
    "Closed": 2,
    "Cancelled": 2
  },
  "bySeverity": {
    "Low": 4,
    "Medium": 8,
    "High": 6,
    "Critical": 2
  },
  "overdue": 6
}
```

Counts match the list when the same filter is applied. The numbers above are the shape, not a promise of today's overdue total. Overdue depends on today's date.

---

## 4. Attachments

### POST /api/v1/cars/{id}/attachments

`multipart/form-data`, file field name `file`.

Caller is the initiator of this CAR, the assigned owner, or an approver. The CAR is not Closed or Cancelled.

The server checks:

- 25 MB maximum
- at most 20 files still visible on the CAR
- extension is JPG, JPEG, PNG, HEIC, PDF, DOCX, XLSX, PPTX, TXT, or CSV
- the first bytes match that type

400 body states the reason. Nothing is stored. A renamed `.exe` is rejected even when the name ends in `.pdf`.

201:

```json
{
  "id": "00000000-0000-0000-0000-000000000020",
  "fileName": "weld-photo.jpg",
  "contentType": "image/jpeg",
  "sizeBytes": 5242880,
  "uploadedByName": "Initiator A",
  "uploadedAt": "2026-12-04T06:30:00Z"
}
```

History action is `AttachmentAdded`.

### GET /api/v1/cars/{id}/attachments

Any CAR role. Soft-deleted files are omitted.

```json
[
  {
    "id": "00000000-0000-0000-0000-000000000020",
    "fileName": "weld-photo.jpg",
    "contentType": "image/jpeg",
    "sizeBytes": 5242880,
    "uploadedByName": "Initiator A",
    "uploadedAt": "2026-12-04T06:30:00Z"
  }
]
```

### GET /api/v1/cars/{id}/attachments/{attachmentId}

Any CAR role. Streams the file.

Response headers:

- `Content-Type` from the stored type
- `Content-Disposition: attachment`
- `X-Content-Type-Options: nosniff`

There is no public or shared link. 403 for `norole@acme.test` even if they know the id.

### DELETE /api/v1/cars/{id}/attachments/{attachmentId}

Uploader or approver. CAR is not Closed or Cancelled. 204.

The row stays, with `deletedAt` and `deletedBy` set. The file stays on disk. The list hides it. History action is `AttachmentRemoved`.

---

## 5. Operations

### GET /health

Anonymous. 200 when the process is up. Does not touch the database.

### GET /health/ready

Anonymous. 200 when SQL Server and the attachment folder can be reached. 503 otherwise.

### GET /openapi/v1.json

Anonymous on this local demo. Generated from the controllers.

### POST /api/v1/admin/reminders/run

Approver only. Runs the due-soon and overdue job once, using the application clock. 200:

```json
{ "queued": 3 }
```

Used in the demo so the team does not wait until 07:00. Running it twice on the same day does not create a second outbox row for the same CAR and recipient.

---

## 6. Notification side effect

These calls do not return the email. They write `NotificationOutbox` in the same transaction as the CAR change. If the sender later fails, the CAR stays saved.

| Call | Outbox |
|---|---|
| Transition to Open | Email owner, email approver, Teams card |
| Transition to Verification | Email approver |
| Transition to Closed | Email initiator, email owner, Teams card |
| Reject back to CorrectiveAction | Email owner |
| Transition to Cancelled | Email initiator, email owner, Teams card |
| Change owner | Email new owner |
| Create draft, other stage moves, seed import | None |

Payload fields are only `carNumber`, `title`, `severity`, `status`, `dueDate`, `whatChanged`, and `link`.
