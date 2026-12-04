# CAR — Flowchart

Present this from the browser, not from this preview. Open `showcase.html` in this folder. The boxes and the stage explanations are drawn there. The diagrams below are the source notes.

Every stage of a Corrective Action Request. The server is the only place these rules run. The screen shows the next button. It does not decide the next stage.

People:

| Person | Role |
|---|---|
| Initiator | Quality engineer who created this CAR |
| Owner | The one person assigned to fix this CAR |
| Approver | Quality manager. Can close, reject, cancel, and change the owner |

---

## 1. All stages

```mermaid
stateDiagram-v2
    [*] --> Draft
    Draft --> Open: T1 Initiator opens
    Open --> Containment: T2 Assigned owner
    Containment --> RootCauseAnalysis: T3 Containment text
    RootCauseAnalysis --> CorrectiveAction: T4 Root cause
    CorrectiveAction --> Verification: T5 Corrective plan
    Verification --> Closed: T6 Approver and verification notes
    Verification --> CorrectiveAction: T7 Approver rejects with a comment
    Draft --> Cancelled: T8 Approver and comment
    Open --> Cancelled: T8
    Containment --> Cancelled: T8
    RootCauseAnalysis --> Cancelled: T8
    CorrectiveAction --> Cancelled: T8
    Verification --> Cancelled: T8
    Closed --> [*]
    Cancelled --> [*]
```

Closed and Cancelled stop. Nothing leaves them.

---

## 2. From sign-in to a new CAR

```mermaid
flowchart TD
    A[Open the app] --> B{Cookie still valid?}
    B -->|No| C[Sign-in page]
    C --> D{Email and password correct?}
    D -->|No| E[Show sign-in failed]
    E --> F{5 failures?}
    F -->|Yes| G[Lock this email for 5 minutes]
    F -->|No| C
    D -->|Yes| H[Dashboard]
    B -->|Yes| H
    H --> I[CAR list or New CAR]
    I --> J[Save draft]
    J --> K{Title, description, source, severity, plant present?}
    K -->|No| L[Name the missing field. Save nothing]
    K -->|Yes| M[Status = Draft. Number assigned. Initiator = signed-in user. History = Created]
```

---

## 3. Stage by stage

### Stage 0 — Draft

Who acts: the initiator who created it.

What they can change: title, description, source, severity, plant, line, part number, owner, approver, due date.

What they can attach: yes, until the CAR is closed or cancelled.

```mermaid
flowchart TD
    A[Draft CAR] --> B{Who is signed in?}
    B -->|Not the creator| Z[Refuse. No change]
    B -->|Creator| C{Which action?}
    C -->|Save fields| D[Update allowed draft fields. History = FieldChanged]
    C -->|Open| E{All open fields present?}
    E -->|Title, description, source, severity, or plant missing| F[Refuse. Stay Draft]
    E -->|Owner missing| F
    E -->|Approver missing or approver has no Approver role| F
    E -->|Due date missing or before today| F
    E -->|Complete| G[Status = Open]
    G --> H[History = Transition Draft to Open]
    H --> I[Email owner]
    H --> J[Email approver]
    H --> K[Teams card: new CAR]
    C -->|Cancel| L{Signed-in user is an approver with a comment?}
    L -->|No| Z
    L -->|Yes| M[Go to Cancelled stage]
```

### Stage 1 — Open

Who moves it forward: the assigned owner only.

No extra text is required to start containment.

```mermaid
flowchart TD
    A[Status = Open] --> B{Action}
    B -->|Start containment| C{Signed-in user is the assigned owner?}
    C -->|No| Z[Refuse. Stay Open]
    C -->|Yes| D[Status = Containment]
    D --> E[History = Transition Open to Containment]
    E --> F[No email. No Teams card]
    B -->|Approver changes owner| G[Owner id changes. Status stays Open]
    G --> H[History = FieldChanged owner]
    H --> I[Email the new owner]
    B -->|Cancel| J{Approver and comment?}
    J -->|Yes| K[Cancelled]
    J -->|No| Z
```

### Stage 2 — Containment

Who: assigned owner.

Required to leave: containment action. Example: "Quarantine 120 frames."

```mermaid
flowchart TD
    A[Status = Containment] --> B[Owner writes containment action]
    B --> C{Move to root cause?}
    C -->|Not the assigned owner| Z[Refuse]
    C -->|Containment text empty| Y[Refuse. Stay in Containment]
    C -->|Owner and text present| D[Status = RootCauseAnalysis]
    D --> E[History records the text and the move]
    E --> F[No email. No Teams card]
    A --> G{Cancel?}
    G -->|Approver plus comment| H[Cancelled]
```

### Stage 3 — Root cause analysis

Who: assigned owner.

Required to leave: root cause. Example: "The torque tool calibration had drifted."

```mermaid
flowchart TD
    A[Status = RootCauseAnalysis] --> B[Owner writes root cause]
    B --> C{Move to corrective action?}
    C -->|Not the assigned owner| Z[Refuse]
    C -->|Root cause empty| Y[Refuse. Stay here]
    C -->|Owner and text present| D[Status = CorrectiveAction]
    D --> E[History records the cause and the move]
    E --> F[No email. No Teams card]
```

### Stage 4 — Corrective action

Who: assigned owner.

Required to leave: corrective action plan. Example: "Recalibrate the tool and add a weekly check."

This is also the stage a rejected CAR comes back to.

```mermaid
flowchart TD
    A[Status = CorrectiveAction] --> B{How did it get here?}
    B -->|First time from root cause| C[Owner writes the plan]
    B -->|Sent back by approver| D[Owner reads the reject comment]
    D --> C
    C --> E{Send to verification?}
    E -->|Not the assigned owner| Z[Refuse]
    E -->|Plan empty| Y[Refuse. Stay here]
    E -->|Owner and plan present| F[Status = Verification]
    F --> G[History records the plan and the move]
    G --> H[Email the approver]
    H --> I[No Teams card on this step]
```

### Stage 5 — Verification

Who: an approver. The owner cannot close and cannot reject.

```mermaid
flowchart TD
    A[Status = Verification] --> B{Approver decision}
    B -->|Not an approver| Z[Refuse. Stay in Verification]
    B -->|Close| C{Verification notes present?}
    C -->|No| Y[Refuse]
    C -->|Yes| D[Status = Closed. ClosedAt = now]
    D --> E[History = Transition to Closed]
    E --> F[Email initiator and owner]
    E --> G[Teams card: closed]
    B -->|Reject| H{Comment present?}
    H -->|No| Y
    H -->|Yes| I[Status = CorrectiveAction]
    I --> J[History keeps the comment]
    J --> K[Email the owner]
    K --> L[Owner fixes the plan and can send it here again]
    B -->|Cancel| M{Comment present?}
    M -->|Yes| N[Cancelled]
```

### Stage 6 — Closed

Final. No edits. No new attachments. No remove. No cancel. No reopen.

History and files stay readable. ClosedAt is set.

```mermaid
flowchart TD
    A[Status = Closed] --> B[Any transition, edit, upload, or delete]
    B --> C[Refuse. Closed is final]
```

### Stage 7 — Cancelled

Final. Same lock as Closed. The approver's comment is in history. Email goes to the initiator and the owner. A Teams card is posted.

```mermaid
flowchart TD
    A[Any status except Closed or Cancelled] --> B{Approver?}
    B -->|No| Z[Refuse]
    B -->|Yes| C{Comment entered?}
    C -->|No| Y[Refuse. Comment is required]
    C -->|Yes| D[Status = Cancelled]
    D --> E[History stores the comment]
    E --> F[Email initiator and owner]
    E --> G[Teams card: cancelled]
    D --> H[Further moves are refused]
```

---

## 4. Who can act at each stage

| Stage | Initiator | Assigned owner | Approver |
|---|---|---|---|
| Draft | Edit and open, if they created it | Edit and open only if they created it | Cancel with a comment. Open only if they created it |
| Open | Read | Start containment | Cancel. Change owner |
| Containment | Read | Write containment and move on | Cancel. Change owner |
| Root cause | Read | Write root cause and move on | Cancel. Change owner |
| Corrective action | Read | Write the plan and send to verification | Cancel. Change owner |
| Verification | Read | Read. Wait | Close, reject, or cancel |
| Closed | Read | Read | Read |
| Cancelled | Read | Read | Read |

An approver who is also the assigned owner may do the owner steps on that CAR.

---

## 5. What is sent at each stage

| Stage change | Email | Teams |
|---|---|---|
| Draft → Open | Owner, approver | New CAR card |
| Open → Containment | — | — |
| Containment → Root cause | — | — |
| Root cause → Corrective action | — | — |
| Corrective action → Verification | Approver | — |
| Verification → Closed | Initiator, owner | Closed card |
| Verification → Corrective action (reject) | Owner | — |
| Any → Cancelled | Initiator, owner | Cancelled card |
| Owner changed | New owner | — |
| 3 days before due date, once | Owner | — |
| Each day overdue | Owner. High or Critical also the approver | One digest of overdue CARs |

The message contains number, title, severity, status, due date, what changed, and a link. It does not contain the description, root cause, plan, comments, or files.

---

## 6. Attachment flow

```mermaid
flowchart TD
    A[User picks a file on an open CAR] --> B{CAR Closed or Cancelled?}
    B -->|Yes| Z[Refuse. Read only]
    B -->|No| C{Initiator, assigned owner, or approver?}
    C -->|No| Z
    C -->|Yes| D{20 files already?}
    D -->|Yes| Z
    D -->|No| E{Larger than 25 MB?}
    E -->|Yes| Z
    E -->|No| F{Extension allowed and bytes match the type?}
    F -->|No| G[Refuse. Example: exe renamed to pdf]
    F -->|Yes| H[Store as carId/attachmentId. Keep display name as text only]
    H --> I[Save SHA-256. History = AttachmentAdded]
    I --> J[User can download through the API]
    J --> K{Remove?}
    K -->|Uploader or approver, CAR still open| L[Hide the row. Keep the file. History = AttachmentRemoved]
```

Allowed types: JPG, PNG, HEIC, PDF, DOCX, XLSX, PPTX, TXT, CSV.

---

## 7. Two people edit the same CAR

```mermaid
flowchart TD
    A[User A loads the CAR and receives rowVersion 1] --> B[User B loads the same CAR and receives rowVersion 1]
    B --> C[User A saves. Row becomes version 2]
    C --> D[User B saves with version 1]
    D --> E[409 This CAR changed. Reload]
    E --> F[User B's edit is not written]
```

---

## 8. End-to-end demo path

```mermaid
flowchart LR
    A[Initiator creates weld porosity draft] --> B[Attaches a photo]
    B --> C[Assigns owner and approver and opens]
    C --> D[Bad files are rejected]
    D --> E[Owner: containment, cause, plan, PDF]
    E --> F[Owner sends to verification]
    F --> G[Approver rejects once]
    G --> H[Owner updates the plan]
    H --> I[Approver closes]
    I --> J[History, dashboard, reminder]
```
