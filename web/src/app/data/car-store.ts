import { Injectable, computed, signal } from '@angular/core';
import {
  AttachmentItem,
  CarRecord,
  CarStatus,
  DemoUser,
  FLOW,
  HistoryItem,
  SEVERITIES,
  STATUSES,
  Severity,
  USERS,
  buildSeed,
  canOwn,
  canRaise,
  isApprover,
  isOverdue,
  todayIso,
} from './demo-data';

const STORAGE_KEY = 'car.static.cars';

export type CarAction =
  | 'open'
  | 'start-containment'
  | 'to-root-cause'
  | 'to-corrective'
  | 'to-verification'
  | 'close'
  | 'reject'
  | 'cancel';

export interface StepInput {
  containmentAction?: string;
  rootCause?: string;
  correctiveActionPlan?: string;
  verificationNotes?: string;
  comment?: string;
}

export interface NewCarInput {
  title: string;
  description: string;
  source: string;
  severity: string;
  plant: string;
  line: string;
  partNumber: string;
  ownerId: string;
  approverId: string;
  dueDate: string;
}

export interface CarQuery {
  status: string;
  severity: string;
  plant: string;
  ownerId: string;
  overdue: boolean;
  sort: 'dueDate' | 'createdAt';
  page: number;
}

const PAGE_SIZE = 20;
const MAX_BYTES = 26_214_400;
const ALLOWED_EXT = ['jpg', 'jpeg', 'png', 'heic', 'pdf', 'doc', 'docx', 'xls', 'xlsx', 'ppt', 'pptx', 'txt', 'csv'];

@Injectable({ providedIn: 'root' })
export class CarStore {
  private readonly cars = signal<CarRecord[]>(readCars());
  readonly all = this.cars.asReadonly();
  readonly owners = USERS.filter(canOwn);
  readonly approvers = USERS.filter((user) => user.roles.includes('Car.Approver'));

  readonly summary = computed(() => {
    const cars = this.cars();
    const byStatus = Object.fromEntries(STATUSES.map((status) => [status, 0])) as Record<CarStatus, number>;
    const bySeverity = Object.fromEntries(SEVERITIES.map((severity) => [severity, 0])) as Record<Severity, number>;
    for (const car of cars) {
      byStatus[car.status] += 1;
      bySeverity[car.severity] += 1;
    }
    return {
      byStatus,
      bySeverity,
      overdue: cars.filter((car) => isOverdue(car)).length,
      total: cars.length,
    };
  });

  find(id: string): CarRecord | undefined {
    return this.cars().find((car) => car.id === id || car.number === id);
  }

  query(input: CarQuery): { rows: CarRecord[]; total: number; page: number; pages: number } {
    let rows = this.cars().slice();
    if (input.status) rows = rows.filter((car) => car.status === input.status);
    if (input.severity) rows = rows.filter((car) => car.severity === input.severity);
    if (input.plant) rows = rows.filter((car) => car.plant === input.plant);
    if (input.ownerId) rows = rows.filter((car) => car.ownerId === input.ownerId);
    if (input.overdue) rows = rows.filter((car) => isOverdue(car));
    rows.sort((a, b) =>
      input.sort === 'createdAt' ? b.createdAt.localeCompare(a.createdAt) : compareDue(a, b),
    );
    const pages = Math.max(1, Math.ceil(rows.length / PAGE_SIZE));
    const page = Math.min(Math.max(input.page, 1), pages);
    return { rows: rows.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE), total: rows.length, page, pages };
  }

  reset(): void {
    sessionStorage.removeItem(STORAGE_KEY);
    this.cars.set(buildSeed());
  }

  create(user: DemoUser, input: NewCarInput, open: boolean): { car?: CarRecord; errors: string[] } {
    if (!canRaise(user)) return { errors: ['You cannot raise a CAR.'] };
    const errors = validateNew(input, open);
    if (errors.length) return { errors };

    const now = new Date().toISOString();
    const number = nextNumber(this.cars());
    const car: CarRecord = {
      id: number,
      number,
      title: input.title.trim(),
      description: input.description.trim(),
      source: input.source,
      severity: input.severity as Severity,
      plant: input.plant,
      line: input.line.trim(),
      partNumber: input.partNumber.trim(),
      initiatorId: user.id,
      ownerId: input.ownerId || null,
      approverId: input.approverId || null,
      dueDate: input.dueDate || null,
      containmentAction: '',
      rootCause: '',
      correctiveActionPlan: '',
      verificationNotes: '',
      status: 'Draft',
      createdAt: now,
      closedAt: null,
      history: [{ at: now, userId: user.id, action: 'Created', detail: 'Draft saved', comment: '' }],
      attachments: [],
    };

    if (open) {
      car.status = 'Open';
      car.history.unshift({ at: now, userId: user.id, action: 'Opened', detail: 'Draft → Open', comment: '' });
    }

    this.cars.update((list) => [car, ...list]);
    this.persist();
    return { car, errors: [] };
  }

  saveDraft(user: DemoUser, id: string, input: NewCarInput, open = false): string | null {
    const current = this.find(id);
    if (!current) return 'This CAR is not in the sample.';
    if (current.status !== 'Draft' || current.initiatorId !== user.id || !canRaise(user)) {
      return 'Only the person who created this draft can edit it.';
    }
    const errors = validateNew(input, open);
    if (errors.length) return errors.join(' ');
    this.patch(id, (car) => {
      const history = open
        ? [entry(user.id, 'Opened', 'Draft → Open', ''), ...car.history]
        : [entry(user.id, 'Field changed', 'Draft updated', ''), ...car.history];
      return {
        ...car,
        title: input.title.trim(),
        description: input.description.trim(),
        source: input.source,
        severity: input.severity as Severity,
        plant: input.plant,
        line: input.line.trim(),
        partNumber: input.partNumber.trim(),
        ownerId: input.ownerId || null,
        approverId: input.approverId || null,
        dueDate: input.dueDate || null,
        status: open ? 'Open' : car.status,
        history,
      };
    });
    return null;
  }

  act(user: DemoUser, id: string, action: CarAction, input: StepInput): string | null {
    const current = this.find(id);
    if (!current) return 'This CAR is not in the sample.';
    if (!actionsFor(current, user).includes(action)) return 'You cannot take that step.';

    if (action === 'cancel' || action === 'reject') {
      if (!input.comment?.trim()) return 'A comment is required.';
    }
    if (action === 'to-root-cause' && !input.containmentAction?.trim()) return 'Containment action is required.';
    if (action === 'to-corrective' && !input.rootCause?.trim()) return 'Root cause is required.';
    if (action === 'to-verification' && !input.correctiveActionPlan?.trim()) return 'Corrective action plan is required.';
    if (action === 'close' && !input.verificationNotes?.trim()) return 'Verification notes are required.';
    if (action === 'open') {
      const errors = validateNew(toInput(current), true);
      if (errors.length) return errors.join(' ');
    }

    this.patch(id, (car) => applyAction(car, user, action, input));
    return null;
  }

  reassign(user: DemoUser, id: string, ownerId: string): string | null {
    const current = this.find(id);
    if (!current) return 'This CAR is not in the sample.';
    if (!isApprover(user) || current.status === 'Closed' || current.status === 'Cancelled') {
      return 'Only an approver can change the owner.';
    }
    const next = USERS.find((item) => item.id === ownerId);
    if (!next || !canOwn(next)) return 'Choose a person who can own a CAR.';
    this.patch(id, (car) => ({
      ...car,
      ownerId,
      history: [entry(user.id, 'Reassigned', `Owner set to ${next.displayName}`, ''), ...car.history],
    }));
    return null;
  }

  async addFile(user: DemoUser, id: string, file: File): Promise<string | null> {
    const current = this.find(id);
    if (!current) return 'This CAR is not in the sample.';
    if (current.status === 'Closed' || current.status === 'Cancelled') return 'This CAR is finished. Files cannot be added.';
    if (!canTouchFiles(user, current)) return 'You cannot add a file to this CAR.';
    const live = current.attachments.filter((item) => !item.deletedAt);
    if (live.length >= 20) return 'A CAR can hold 20 files.';
    if (file.size > MAX_BYTES) return 'Files must be 25 MB or smaller.';
    const ext = file.name.split('.').pop()?.toLowerCase() ?? '';
    if (!ALLOWED_EXT.includes(ext)) return 'This file type is not allowed.';
    const header = new Uint8Array(await file.slice(0, 4).arrayBuffer());
    if (header[0] === 0x4d && header[1] === 0x5a) return 'This file is not an allowed type.';
    const item: AttachmentItem = {
      id: crypto.randomUUID(),
      fileName: file.name,
      contentType: file.type || 'application/octet-stream',
      sizeBytes: file.size,
      uploadedBy: user.id,
      uploadedAt: new Date().toISOString(),
      deletedAt: null,
    };
    this.patch(id, (car) => ({
      ...car,
      attachments: [item, ...car.attachments],
      history: [entry(user.id, 'File added', file.name, ''), ...car.history],
    }));
    return null;
  }

  removeFile(user: DemoUser, id: string, fileId: string): string | null {
    const current = this.find(id);
    if (!current) return 'This CAR is not in the sample.';
    if (current.status === 'Closed' || current.status === 'Cancelled') return 'This CAR is finished. Files stay as they are.';
    if (!canTouchFiles(user, current)) return 'You cannot remove a file from this CAR.';
    const file = current.attachments.find((item) => item.id === fileId && !item.deletedAt);
    if (!file) return 'That file is not on the CAR.';
    this.patch(id, (car) => ({
      ...car,
      attachments: car.attachments.map((item) =>
        item.id === fileId ? { ...item, deletedAt: new Date().toISOString() } : item,
      ),
      history: [entry(user.id, 'File hidden', file.fileName, ''), ...car.history],
    }));
    return null;
  }

  private patch(id: string, change: (car: CarRecord) => CarRecord): void {
    this.cars.update((list) => list.map((car) => (car.id === id ? change(car) : car)));
    this.persist();
  }

  private persist(): void {
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(this.cars()));
  }
}

export function actionsFor(car: CarRecord, user: DemoUser | null): CarAction[] {
  if (!user || car.status === 'Closed' || car.status === 'Cancelled') return [];
  const approver = isApprover(user);
  const assigned = car.ownerId === user.id && (user.roles.includes('Car.Owner') || approver);
  const creator = car.initiatorId === user.id && canRaise(user);
  const actions: CarAction[] = [];
  if (approver) actions.push('cancel');
  if (car.status === 'Draft' && creator) actions.push('open');
  if (car.status === 'Open' && assigned) actions.push('start-containment');
  if (car.status === 'Containment' && assigned) actions.push('to-root-cause');
  if (car.status === 'RootCauseAnalysis' && assigned) actions.push('to-corrective');
  if (car.status === 'CorrectiveAction' && assigned) actions.push('to-verification');
  if (car.status === 'Verification' && approver) {
    actions.push('close', 'reject');
  }
  return actions;
}

export function flowIndex(status: CarStatus): number {
  return FLOW.indexOf(status);
}

function canTouchFiles(user: DemoUser, car: CarRecord): boolean {
  if (!user.roles.length) return false;
  return user.id === car.initiatorId || user.id === car.ownerId || isApprover(user);
}

function applyAction(car: CarRecord, user: DemoUser, action: CarAction, input: StepInput): CarRecord {
  const comment = input.comment?.trim() ?? '';
  const next: CarRecord = { ...car, history: [...car.history] };
  if (action === 'open') {
    next.status = 'Open';
    next.history.unshift(entry(user.id, 'Opened', 'Draft → Open', ''));
  } else if (action === 'start-containment') {
    next.status = 'Containment';
    next.history.unshift(entry(user.id, 'Moved', 'Open → Containment', ''));
  } else if (action === 'to-root-cause') {
    next.containmentAction = input.containmentAction?.trim() ?? '';
    next.status = 'RootCauseAnalysis';
    next.history.unshift(entry(user.id, 'Moved', 'Containment → Root cause', ''));
  } else if (action === 'to-corrective') {
    next.rootCause = input.rootCause?.trim() ?? '';
    next.status = 'CorrectiveAction';
    next.history.unshift(entry(user.id, 'Moved', 'Root cause → Corrective action', ''));
  } else if (action === 'to-verification') {
    next.correctiveActionPlan = input.correctiveActionPlan?.trim() ?? '';
    next.status = 'Verification';
    next.history.unshift(entry(user.id, 'Moved', 'Corrective action → Verification', ''));
  } else if (action === 'close') {
    next.verificationNotes = input.verificationNotes?.trim() ?? '';
    next.status = 'Closed';
    next.closedAt = new Date().toISOString();
    next.history.unshift(entry(user.id, 'Closed', 'Verification → Closed', ''));
  } else if (action === 'reject') {
    next.status = 'CorrectiveAction';
    next.history.unshift(entry(user.id, 'Rejected', 'Verification → Corrective action', comment));
  } else if (action === 'cancel') {
    next.status = 'Cancelled';
    next.history.unshift(entry(user.id, 'Cancelled', 'Cancelled', comment));
  }
  return next;
}

function entry(userId: string, action: string, detail: string, comment: string): HistoryItem {
  return { at: new Date().toISOString(), userId, action, detail, comment };
}

function toInput(car: CarRecord): NewCarInput {
  return {
    title: car.title,
    description: car.description,
    source: car.source,
    severity: car.severity,
    plant: car.plant,
    line: car.line,
    partNumber: car.partNumber,
    ownerId: car.ownerId ?? '',
    approverId: car.approverId ?? '',
    dueDate: car.dueDate ?? '',
  };
}

function validateNew(input: NewCarInput, open: boolean): string[] {
  const errors: string[] = [];
  if (!input.title.trim()) errors.push('Title is required.');
  if (input.title.trim().length > 200) errors.push('Title must be 200 characters or fewer.');
  if (!input.description.trim()) errors.push('Description is required.');
  if (!input.source) errors.push('Source is required.');
  if (!SEVERITIES.includes(input.severity as Severity)) errors.push('Severity is required.');
  if (!input.plant) errors.push('Plant is required.');
  if (open && !input.ownerId) errors.push('Owner is required.');
  if (open && !input.approverId) errors.push('Approver is required.');
  if (open && !input.dueDate) errors.push('Due date is required.');
  if (open && input.dueDate && input.dueDate < todayIso()) errors.push('Due date must be today or later.');
  return errors;
}

function nextNumber(cars: CarRecord[]): string {
  const highest = cars.reduce((max, car) => {
    const value = Number(car.number.slice(-4));
    return Number.isFinite(value) ? Math.max(max, value) : max;
  }, 20);
  return `CAR-2026-${String(highest + 1).padStart(4, '0')}`;
}

function compareDue(a: CarRecord, b: CarRecord): number {
  if (!a.dueDate && !b.dueDate) return b.createdAt.localeCompare(a.createdAt);
  if (!a.dueDate) return 1;
  if (!b.dueDate) return -1;
  return a.dueDate.localeCompare(b.dueDate);
}

function readCars(): CarRecord[] {
  const raw = sessionStorage.getItem(STORAGE_KEY);
  if (!raw) return buildSeed();
  try {
    const parsed = JSON.parse(raw) as CarRecord[];
    return Array.isArray(parsed) && parsed.length ? parsed : buildSeed();
  } catch {
    return buildSeed();
  }
}
