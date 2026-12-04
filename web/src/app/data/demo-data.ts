export type CarStatus =
  | 'Draft'
  | 'Open'
  | 'Containment'
  | 'RootCauseAnalysis'
  | 'CorrectiveAction'
  | 'Verification'
  | 'Closed'
  | 'Cancelled';

export type Severity = 'Low' | 'Medium' | 'High' | 'Critical';

export interface DemoUser {
  id: string;
  email: string;
  displayName: string;
  roles: string[];
}

export interface HistoryItem {
  at: string;
  userId: string;
  action: string;
  detail: string;
  comment: string;
}

export interface AttachmentItem {
  id: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  uploadedBy: string;
  uploadedAt: string;
  deletedAt: string | null;
}

export interface CarRecord {
  id: string;
  number: string;
  title: string;
  description: string;
  source: string;
  severity: Severity;
  plant: string;
  line: string;
  partNumber: string;
  initiatorId: string;
  ownerId: string | null;
  approverId: string | null;
  dueDate: string | null;
  containmentAction: string;
  rootCause: string;
  correctiveActionPlan: string;
  verificationNotes: string;
  status: CarStatus;
  createdAt: string;
  closedAt: string | null;
  history: HistoryItem[];
  attachments: AttachmentItem[];
}

export const PLANTS = ['Acme Rockets - Plant 1', 'Acme Rockets - Plant 2'];
export const SOURCES: { value: string; label: string }[] = [
  { value: 'InternalAudit', label: 'Internal Audit' },
  { value: 'CustomerComplaint', label: 'Customer Complaint' },
  { value: 'ProductionNonconformance', label: 'Production Nonconformance' },
  { value: 'Supplier', label: 'Supplier' },
];

export function sourceLabel(value: string): string {
  return SOURCES.find((source) => source.value === value)?.label ?? value;
}

export function flowIndex(status: CarStatus): number {
  return FLOW.indexOf(status);
}
export const SEVERITIES: Severity[] = ['Low', 'Medium', 'High', 'Critical'];
export const STATUSES: CarStatus[] = [
  'Draft',
  'Open',
  'Containment',
  'RootCauseAnalysis',
  'CorrectiveAction',
  'Verification',
  'Closed',
  'Cancelled',
];
export const FLOW: CarStatus[] = [
  'Draft',
  'Open',
  'Containment',
  'RootCauseAnalysis',
  'CorrectiveAction',
  'Verification',
  'Closed',
];

export const STATUS_LABEL: Record<CarStatus, string> = {
  Draft: 'Draft',
  Open: 'Open',
  Containment: 'Containment',
  RootCauseAnalysis: 'Root cause',
  CorrectiveAction: 'Corrective action',
  Verification: 'Verification',
  Closed: 'Closed',
  Cancelled: 'Cancelled',
};

export const USERS: DemoUser[] = [
  { id: 'himanshubhayani1313@gmail.com', email: 'himanshubhayani1313@gmail.com', displayName: 'Himanshu', roles: ['Car.Initiator'] },
  { id: 'skraamkumar@gmail.com', email: 'skraamkumar@gmail.com', displayName: 'Ram', roles: ['Car.Owner'] },
  { id: 'janarthananmanick93@gmail.com', email: 'janarthananmanick93@gmail.com', displayName: 'Jana', roles: ['Car.Approver'] },
  { id: 'initiator-a@acme.test', email: 'initiator-a@acme.test', displayName: 'Initiator A', roles: ['Car.Initiator'] },
  { id: 'initiator-b@acme.test', email: 'initiator-b@acme.test', displayName: 'Initiator B', roles: ['Car.Initiator'] },
  { id: 'owner-a@acme.test', email: 'owner-a@acme.test', displayName: 'Owner A', roles: ['Car.Owner'] },
  { id: 'owner-b@acme.test', email: 'owner-b@acme.test', displayName: 'Owner B', roles: ['Car.Owner'] },
  { id: 'owner-c@acme.test', email: 'owner-c@acme.test', displayName: 'Owner C', roles: ['Car.Owner'] },
  { id: 'approver-a@acme.test', email: 'approver-a@acme.test', displayName: 'Approver A', roles: ['Car.Approver'] },
  { id: 'approver-b@acme.test', email: 'approver-b@acme.test', displayName: 'Approver B', roles: ['Car.Approver'] },
  { id: 'norole@acme.test', email: 'norole@acme.test', displayName: 'No Role', roles: [] },
];

export function person(id: string | null): DemoUser | undefined {
  return USERS.find((user) => user.id === id);
}

export function personName(id: string | null): string {
  return person(id)?.displayName ?? '—';
}

export function roleLabel(roles: string[]): string {
  if (roles.includes('Car.Approver')) return 'Quality manager';
  if (roles.includes('Car.Owner')) return 'Assigned fixer';
  if (roles.includes('Car.Initiator')) return 'Quality engineer';
  return 'No role';
}

export function hasRole(user: DemoUser | null): boolean {
  return !!user && user.roles.length > 0;
}

export function canRaise(user: DemoUser | null): boolean {
  return !!user && user.roles.some((role) => role === 'Car.Initiator' || role === 'Car.Owner' || role === 'Car.Approver');
}

export function isApprover(user: DemoUser | null): boolean {
  return !!user && user.roles.includes('Car.Approver');
}

export function canOwn(user: DemoUser): boolean {
  return user.roles.includes('Car.Owner') || user.roles.includes('Car.Approver');
}

export function todayIso(): string {
  const now = new Date();
  const month = String(now.getMonth() + 1).padStart(2, '0');
  const day = String(now.getDate()).padStart(2, '0');
  return `${now.getFullYear()}-${month}-${day}`;
}

export function isOverdue(car: CarRecord, today = todayIso()): boolean {
  if (!car.dueDate || car.status === 'Closed' || car.status === 'Cancelled') return false;
  return car.dueDate < today;
}

export function buildSeed(): CarRecord[] {
  return ROWS.map((row) => toCar(row));
}

type Row = [
  string,
  string,
  string,
  string,
  Severity,
  string,
  string,
  string,
  string,
  string,
  string,
  string,
  string,
  string,
  string,
  string,
  CarStatus,
  string,
  string,
  string,
];

function toCar(row: Row): CarRecord {
  const [
    number,
    title,
    description,
    source,
    severity,
    plant,
    line,
    partNumber,
    initiatorId,
    ownerId,
    approverId,
    dueDate,
    containmentAction,
    rootCause,
    correctiveActionPlan,
    verificationNotes,
    status,
    createdAt,
    closedAt,
    cancellationComment,
  ] = row;

  const car: CarRecord = {
    id: `CAR-2026-${number}`,
    number: `CAR-2026-${number}`,
    title,
    description,
    source,
    severity,
    plant,
    line,
    partNumber,
    initiatorId,
    ownerId: ownerId || null,
    approverId: approverId || null,
    dueDate: dueDate || null,
    containmentAction,
    rootCause,
    correctiveActionPlan,
    verificationNotes,
    status,
    createdAt,
    closedAt: closedAt || null,
    history: [],
    attachments: [],
  };

  const history: HistoryItem[] = [
    { at: createdAt, userId: initiatorId, action: 'Created', detail: 'CAR saved', comment: '' },
  ];
  if (status !== 'Draft') {
    history.push({ at: createdAt, userId: initiatorId, action: 'Opened', detail: 'Draft → Open', comment: '' });
  }
  if (containmentAction) {
    history.push({
      at: createdAt,
      userId: ownerId,
      action: 'Field changed',
      detail: 'Containment recorded',
      comment: '',
    });
  }
  if (rootCause) {
    history.push({ at: createdAt, userId: ownerId, action: 'Field changed', detail: 'Root cause recorded', comment: '' });
  }
  if (correctiveActionPlan) {
    history.push({
      at: createdAt,
      userId: ownerId,
      action: 'Field changed',
      detail: 'Corrective action recorded',
      comment: '',
    });
  }
  if (verificationNotes) {
    history.push({
      at: closedAt || createdAt,
      userId: approverId,
      action: 'Closed',
      detail: 'Verification → Closed',
      comment: '',
    });
  }
  if (status === 'Cancelled') {
    history.push({
      at: createdAt,
      userId: approverId,
      action: 'Cancelled',
      detail: 'Cancelled',
      comment: cancellationComment,
    });
  }
  car.history = history.reverse();

  if (car.number === 'CAR-2026-0001') {
    car.attachments.push({
      id: 'att-0001',
      fileName: 'torque-check.pdf',
      contentType: 'application/pdf',
      sizeBytes: 184320,
      uploadedBy: ownerId,
      uploadedAt: '2026-09-12T10:00:00Z',
      deletedAt: null,
    });
  }
  return car;
}

const ROWS: Row[] = [
  ['0001', 'Torque check out of range', 'Final audit found low torque readings on a sample assembly.', 'Internal Audit', 'High', 'Acme Rockets - Plant 1', 'Assembly A', 'AR-1001', 'initiator-a@acme.test', 'owner-a@acme.test', 'approver-a@acme.test', '2026-09-20', 'Quarantined the affected assemblies.', 'The torque tool calibration had drifted.', 'Recalibrated the tool and added a weekly check.', 'Three follow-up checks met the target.', 'Closed', '2026-09-01T09:00:00Z', '2026-09-17T15:00:00Z', ''],
  ['0002', 'Duplicate inspection alert', 'An inspection alert was raised twice for the same fictional batch.', 'Production Nonconformance', 'Low', 'Acme Rockets - Plant 1', 'Assembly A', 'AR-1002', 'initiator-b@acme.test', 'owner-b@acme.test', 'approver-b@acme.test', '2026-09-22', '', '', '', '', 'Cancelled', '2026-09-03T10:00:00Z', '', 'Duplicate of a separately tracked CAR.'],
  ['0003', 'Paint coverage low', 'Sample panels showed uneven paint coverage during inspection.', 'Customer Complaint', 'Medium', 'Acme Rockets - Plant 2', 'Coating A', 'AR-1003', 'initiator-a@acme.test', 'owner-c@acme.test', 'approver-a@acme.test', '2026-09-28', 'Held the affected sample panels.', 'A worn spray nozzle produced an uneven pattern.', 'Replaced the nozzle and added an inspection interval.', 'Inspection of the next three sample lots passed.', 'Closed', '2026-09-10T08:30:00Z', '2026-10-03T14:00:00Z', ''],
  ['0004', 'Misrouted label report', 'A test label was reported as a production labeling issue.', 'Internal Audit', 'Low', 'Acme Rockets - Plant 2', 'Packaging A', 'AR-1004', 'initiator-b@acme.test', 'owner-a@acme.test', 'approver-b@acme.test', '2026-10-22', 'Held the reported labels for review.', '', '', '', 'Cancelled', '2026-10-01T11:00:00Z', '', 'Review confirmed that the report came from a simulation.'],
  ['0005', 'Fixture alignment drift', 'A fixture position shifted between routine checks.', 'Production Nonconformance', 'High', 'Acme Rockets - Plant 1', 'Assembly B', 'AR-1005', 'initiator-a@acme.test', 'owner-b@acme.test', 'approver-a@acme.test', '2026-11-15', 'Isolated the affected work and checked the fixture.', 'A locating pin had loosened during repeated use.', 'Replace the pin and add a documented inspection.', '', 'CorrectiveAction', '2026-10-12T09:15:00Z', '', ''],
  ['0006', 'Packing label missing revision', 'A fictional shipment label omitted the document revision.', 'Customer Complaint', 'High', 'Acme Rockets - Plant 2', 'Packaging A', 'AR-1006', 'initiator-b@acme.test', 'owner-c@acme.test', 'approver-b@acme.test', '2026-11-25', 'Held the affected cartons for relabeling.', 'The print template did not include the revision field.', 'Update the template and verify the release checklist.', '', 'Verification', '2026-10-20T13:00:00Z', '', ''],
  ['0007', 'Gauge readings inconsistent', 'Two checks of the same sample produced different gauge readings.', 'Production Nonconformance', 'Medium', 'Acme Rockets - Plant 1', 'Inspection A', 'AR-1007', 'initiator-a@acme.test', 'owner-a@acme.test', 'approver-a@acme.test', '2026-12-03', 'Set aside the gauge and used a verified replacement.', '', '', '', 'RootCauseAnalysis', '2026-10-25T08:00:00Z', '', ''],
  ['0008', 'Material label mismatch', 'A received container label did not match the sample receipt.', 'Supplier', 'Critical', 'Acme Rockets - Plant 1', 'Receiving A', 'AR-1008', 'initiator-b@acme.test', 'owner-b@acme.test', 'approver-b@acme.test', '2026-11-25', '', '', '', '', 'Open', '2026-10-28T10:20:00Z', '', ''],
  ['0009', 'Seal inspection rejects', 'A routine check found an increase in rejected seals.', 'Production Nonconformance', 'High', 'Acme Rockets - Plant 2', 'Assembly C', 'AR-1009', 'initiator-a@acme.test', 'owner-c@acme.test', 'approver-a@acme.test', '2026-11-27', 'Separated the affected samples for inspection.', '', '', '', 'Containment', '2026-11-01T09:45:00Z', '', ''],
  ['0010', 'Carton count mismatch', 'The recorded carton count differed from the sample count.', 'Internal Audit', 'Medium', 'Acme Rockets - Plant 2', 'Packaging B', 'AR-1010', 'initiator-b@acme.test', 'owner-a@acme.test', 'approver-b@acme.test', '2026-12-10', 'Recounted and held the affected cartons.', 'A manual handoff omitted the final count update.', '', '', 'CorrectiveAction', '2026-11-03T14:15:00Z', '', ''],
  ['0011', 'Work instruction missing step', 'A fictional work instruction did not include a final inspection step.', 'Internal Audit', 'Medium', 'Acme Rockets - Plant 1', 'Assembly A', 'AR-1011', 'initiator-a@acme.test', 'owner-b@acme.test', 'approver-a@acme.test', '2026-12-15', 'Added a temporary check for the affected work.', 'The document update did not include the final review change.', '', '', 'RootCauseAnalysis', '2026-11-05T11:30:00Z', '', ''],
  ['0012', 'Weld sample inspection failure', 'A sample weld did not pass the documented visual check.', 'Production Nonconformance', 'Critical', 'Acme Rockets - Plant 1', 'Fabrication A', 'AR-1012', 'initiator-b@acme.test', 'owner-c@acme.test', 'approver-b@acme.test', '2026-12-18', 'Held the affected samples for review.', 'The setup checklist did not reflect the current setting.', 'Updated the checklist and retrained the sample team.', '', 'Verification', '2026-11-07T08:40:00Z', '', ''],
  ['0013', 'Fastener bin mixed', 'A sample bin contained two different fastener sizes.', 'Production Nonconformance', 'Medium', 'Acme Rockets - Plant 2', 'Assembly C', 'AR-1013', 'initiator-a@acme.test', 'owner-a@acme.test', 'approver-a@acme.test', '2026-12-12', '', '', '', '', 'Containment', '2026-11-10T09:10:00Z', '', ''],
  ['0014', 'Barcode unreadable', 'A printed barcode could not be read during a sample scan.', 'Customer Complaint', 'Medium', 'Acme Rockets - Plant 2', 'Packaging B', 'AR-1014', 'initiator-b@acme.test', 'owner-b@acme.test', 'approver-b@acme.test', '2026-12-01', '', '', '', '', 'Open', '2026-11-14T12:00:00Z', '', ''],
  ['0015', 'Tooling sensor false alarm', 'A fixture sensor raised repeated false alarms in a test run.', 'Production Nonconformance', 'Low', 'Acme Rockets - Plant 1', 'Fabrication B', 'AR-1015', 'initiator-a@acme.test', 'owner-c@acme.test', 'approver-a@acme.test', '2026-12-20', 'Paused the affected test run and checked the fixture.', 'A connector was not seated securely.', 'Add a connector check to the setup instructions.', '', 'CorrectiveAction', '2026-11-16T10:00:00Z', '', ''],
  ['0016', 'Surface blemishes during coating', 'Sample parts showed visible blemishes after coating.', 'Production Nonconformance', 'High', 'Acme Rockets - Plant 2', 'Coating A', 'AR-1016', 'initiator-b@acme.test', 'owner-a@acme.test', 'approver-b@acme.test', '2026-12-23', 'Separated the affected sample parts.', '', '', '', 'RootCauseAnalysis', '2026-11-18T15:25:00Z', '', ''],
  ['0017', 'Incorrect carton divider', 'A sample carton used a divider of the wrong size.', 'Supplier', 'Low', 'Acme Rockets - Plant 2', 'Packaging A', 'AR-1017', 'initiator-a@acme.test', 'owner-b@acme.test', 'approver-a@acme.test', '2026-12-24', 'Held the remaining dividers for inspection.', '', '', '', 'Containment', '2026-11-20T08:50:00Z', '', ''],
  ['0018', 'Training checklist incomplete', 'A sample training checklist was missing a review signature.', 'Internal Audit', 'Low', 'Acme Rockets - Plant 1', 'Training A', 'AR-1018', 'initiator-b@acme.test', 'owner-c@acme.test', 'approver-b@acme.test', '2026-12-09', '', '', '', '', 'Open', '2026-11-22T13:30:00Z', '', ''],
  ['0019', 'Dimension check sheet missing', 'A fictional sample lot did not include its dimension check sheet.', 'Internal Audit', 'Medium', 'Acme Rockets - Plant 1', 'Inspection A', 'AR-1019', 'initiator-a@acme.test', '', '', '', '', '', '', '', 'Draft', '2026-11-25T09:00:00Z', '', ''],
  ['0020', 'Batch tag print shifted', 'A sample batch tag printed outside its expected label area.', 'Production Nonconformance', 'Medium', 'Acme Rockets - Plant 2', 'Packaging B', 'AR-1020', 'initiator-b@acme.test', 'owner-a@acme.test', 'approver-b@acme.test', '2026-12-31', '', '', '', '', 'Draft', '2026-11-26T14:20:00Z', '', ''],
];
