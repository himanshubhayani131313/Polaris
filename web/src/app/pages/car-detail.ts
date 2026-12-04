import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { forkJoin, map, of, switchMap } from 'rxjs';
import { AuthService } from '../core/auth.service';
import { apiError } from '../core/api-error';
import { CarApi, CarAttachmentItem, CarDetail, CarNotificationItem, NewCarBody } from '../core/car.api';
import {
  FLOW,
  STATUS_LABEL,
  PLANTS,
  SOURCES,
  SEVERITIES,
  flowIndex,
  hasRole,
  isApprover,
  sourceLabel,
  todayIso,
} from '../data/demo-data';

export type CarAction =
  | 'open'
  | 'start-containment'
  | 'to-root-cause'
  | 'to-corrective'
  | 'to-verification'
  | 'close'
  | 'reject'
  | 'cancel';

const NEXT: Record<CarAction, string> = {
  open: 'Open',
  'start-containment': 'Containment',
  'to-root-cause': 'RootCauseAnalysis',
  'to-corrective': 'CorrectiveAction',
  'to-verification': 'Verification',
  close: 'Closed',
  reject: 'CorrectiveAction',
  cancel: 'Cancelled',
};

@Component({
  selector: 'app-car-detail',
  imports: [RouterLink, DatePipe, FormsModule],
  templateUrl: './car-detail.html',
})
export class CarDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly auth = inject(AuthService);
  private readonly api = inject(CarApi);
  private readonly id = toSignal(this.route.paramMap.pipe(map((params) => params.get('id') ?? '')));

  readonly labels = STATUS_LABEL;
  readonly flow = FLOW;
  readonly plants = PLANTS;
  readonly sources = SOURCES;
  readonly severities = SEVERITIES;
  readonly today = todayIso();
  readonly owners = computed(() => this.auth.people().filter((user) => user.roles.includes('Car.Owner')));
  readonly approvers = computed(() => this.auth.people().filter((user) => user.roles.includes('Car.Approver')));
  readonly sourceLabel = sourceLabel;
  readonly flowIndex = flowIndex;
  title = '';
  description = '';
  source = '';
  severity = '';
  plant = '';
  line = '';
  partNumber = '';
  ownerId = '';
  approverId = '';
  dueDate = '';
  readonly message = signal('');
  readonly car = signal<CarDetail | null>(null);
  readonly files = signal<CarAttachmentItem[]>([]);
  readonly notices = signal<CarNotificationItem[]>([]);
  readonly loading = signal(true);
  readonly missing = signal(false);

  private seenDraft = '';
  private request = 0;

  constructor() {
    effect(() => {
      const id = this.id();
      const user = this.auth.user();
      if (!id || !hasRole(user)) return;
      untracked(() => this.fetch(id));
    });

    effect(() => {
      const car = this.car();
      if (!car || car.status !== 'Draft') {
        this.seenDraft = '';
        return;
      }
      if (this.seenDraft === car.id) return;
      this.seenDraft = car.id;
      this.title = car.title;
      this.description = car.description;
      this.source = car.source;
      this.severity = car.severity;
      this.plant = car.plant;
      this.line = car.line ?? '';
      this.partNumber = car.partNumber ?? '';
      this.ownerId = car.ownerId ?? '';
      this.approverId = car.approverId ?? '';
      this.dueDate = car.dueDate ?? '';
    });
  }

  readonly containment = signal('');
  readonly cause = signal('');
  readonly plan = signal('');
  readonly notes = signal('');
  readonly comment = signal('');
  readonly note = signal('');
  readonly nextOwner = signal('');

  readonly allowed = () => hasRole(this.auth.user());
  readonly actions = computed(() => actionsFor(this.car()));
  readonly canReassign = computed(() => {
    const car = this.car();
    return !!car && isApprover(this.auth.user()) && car.status !== 'Closed' && car.status !== 'Cancelled';
  });

  has(action: CarAction): boolean {
    return this.actions().includes(action);
  }

  historyDetail(row: CarDetail['history'][number]): string {
    if (row.fromStatus && row.toStatus) {
      const from = this.labels[row.fromStatus as keyof typeof STATUS_LABEL] ?? row.fromStatus;
      const to = this.labels[row.toStatus as keyof typeof STATUS_LABEL] ?? row.toStatus;
      return `${from} → ${to}`;
    }
    return row.newValue || row.oldValue || row.field || '';
  }

  saveDraft(open: boolean): void {
    const car = this.car();
    if (!car) return;
    const body = this.draftBody();
    const updated = this.api.update(car.id, { ...body, rowVersion: car.rowVersion });
    const request = open
      ? updated.pipe(switchMap((next) => this.api.transition(next.id, { toStatus: 'Open', rowVersion: next.rowVersion })))
      : updated;
    request.subscribe({
      next: (next) => this.apply(next, ''),
      error: (error) => this.fail(car.id, error),
    });
  }

  run(action: CarAction): void {
    const car = this.car();
    if (!car) return;
    this.api
      .transition(car.id, {
        toStatus: NEXT[action],
        comment: action === 'reject' ? this.comment().trim() || 'Returned to the owner.' : this.comment() || null,
        containmentAction: this.containment() || car.containmentAction,
        rootCause: this.cause() || car.rootCause,
        correctiveActionPlan: this.plan() || car.correctiveActionPlan,
        verificationNotes: this.notes() || car.verificationNotes,
        rowVersion: car.rowVersion,
      })
      .subscribe({
        next: (next) => {
          this.comment.set('');
          this.nextOwner.set(next.ownerId ?? '');
          this.apply(next, '');
        },
        error: (error) => this.fail(car.id, error),
      });
  }

  addComment(): void {
    const car = this.car();
    const text = this.note().trim();
    if (!car || !text) return;
    this.api.comment(car.id, text).subscribe({
      next: (next) => {
        this.note.set('');
        this.apply(next, '');
      },
      error: (error) => this.message.set(apiError(error)),
    });
  }

  reassign(): void {
    const car = this.car();
    const ownerId = this.nextOwner() || car?.ownerId || '';
    if (!car || !ownerId) return;
    const sendBack = car.status === 'Verification';
    const reason = this.comment().trim() || 'Returned to the owner.';
    this.api
      .reassign(car.id, ownerId, car.rowVersion)
      .pipe(
        switchMap((next) =>
          sendBack
            ? this.api.transition(next.id, {
                toStatus: 'CorrectiveAction',
                comment: reason,
                correctiveActionPlan: next.correctiveActionPlan,
                rowVersion: next.rowVersion,
              })
            : of(next),
        ),
      )
      .subscribe({
        next: (next) => {
          this.comment.set('');
          this.nextOwner.set(next.ownerId ?? '');
          this.apply(next, '');
        },
        error: (error) => this.fail(car.id, error),
      });
  }

  addFile(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    const car = this.car();
    input.value = '';
    if (!file || !car) return;
    this.api.upload(car.id, file).subscribe({
      next: () => this.fetch(car.id),
      error: (error) => this.message.set(apiError(error)),
    });
  }

  removeFile(fileId: string): void {
    const car = this.car();
    if (!car) return;
    this.api.removeAttachment(car.id, fileId).subscribe({
      next: () => this.fetch(car.id),
      error: (error) => this.message.set(apiError(error)),
    });
  }

  download(file: CarAttachmentItem): void {
    const car = this.car();
    if (!car) return;
    this.api.download(car.id, file.id).subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = file.fileName;
        link.click();
        URL.revokeObjectURL(url);
      },
      error: (error) => this.message.set(apiError(error, 'The file could not be downloaded.')),
    });
  }

  size(bytes: number): string {
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  }

  private draftBody(): NewCarBody {
    return {
      title: this.title.trim(),
      description: this.description.trim(),
      source: this.source,
      severity: this.severity,
      plant: this.plant,
      line: this.line.trim() || null,
      partNumber: this.partNumber.trim() || null,
      ownerId: this.ownerId || null,
      approverId: this.approverId || null,
      dueDate: this.dueDate || null,
    };
  }

  private fetch(id: string, notice = ''): void {
    const token = ++this.request;
    forkJoin({
      car: this.api.get(id),
      files: this.api.attachments(id),
      notes: this.api.notifications(id),
    }).subscribe({
      next: ({ car, files, notes }) => {
        if (token !== this.request) return;
        this.car.set(car);
        this.nextOwner.set(car.ownerId ?? '');
        this.files.set(files);
        this.notices.set(notes);
        this.loading.set(false);
        this.missing.set(false);
        this.message.set(notice);
      },
      error: (error) => {
        if (token !== this.request) return;
        this.loading.set(false);
        this.car.set(null);
        this.files.set([]);
        this.notices.set([]);
        this.missing.set(true);
        this.message.set(apiError(error, 'That CAR could not be loaded.'));
      },
    });
  }

  private apply(car: CarDetail, message: string): void {
    this.car.set(car);
    this.nextOwner.set(car.ownerId ?? '');
    this.message.set(message);
    this.api.attachments(car.id).subscribe({
      next: (files) => this.files.set(files),
    });
    this.api.notifications(car.id).subscribe({
      next: (notes) => this.notices.set(notes),
    });
  }

  private fail(id: string, error: unknown): void {
    this.fetch(id, apiError(error));
  }
}

function actionsFor(car: CarDetail | null): CarAction[] {
  if (!car) return [];
  return car.allowedTransitions.flatMap((status) => {
    if (status === 'Cancelled') return ['cancel' as const];
    if (car.status === 'Draft' && status === 'Open') return ['open' as const];
    if (car.status === 'Open' && status === 'Containment') return ['start-containment' as const];
    if (car.status === 'Containment' && status === 'RootCauseAnalysis') return ['to-root-cause' as const];
    if (car.status === 'RootCauseAnalysis' && status === 'CorrectiveAction') return ['to-corrective' as const];
    if (car.status === 'CorrectiveAction' && status === 'Verification') return ['to-verification' as const];
    if (car.status === 'Verification' && status === 'Closed') return ['close' as const];
    if (car.status === 'Verification' && status === 'CorrectiveAction') return ['reject' as const];
    return [];
  });
}
