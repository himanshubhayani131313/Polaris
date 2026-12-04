import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../core/auth.service';
import { CarAction, CarStore, actionsFor, flowIndex } from '../data/car-store';
import {
  FLOW,
  STATUS_LABEL,
  PLANTS,
  SOURCES,
  SEVERITIES,
  hasRole,
  isApprover,
  isOverdue,
  personName,
  todayIso,
} from '../data/demo-data';

@Component({
  selector: 'app-car-detail',
  imports: [RouterLink, DatePipe, FormsModule],
  templateUrl: './car-detail.html',
})
export class CarDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly auth = inject(AuthService);
  private readonly store = inject(CarStore);
  private readonly id = toSignal(this.route.paramMap.pipe(map((params) => params.get('id') ?? '')));

  readonly labels = STATUS_LABEL;
  readonly flow = FLOW;
  readonly plants = PLANTS;
  readonly sources = SOURCES;
  readonly severities = SEVERITIES;
  readonly today = todayIso();
  readonly owners = this.store.owners;
  readonly approvers = this.store.approvers;
  readonly personName = personName;
  readonly isOverdue = isOverdue;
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

  private seenDraft = '';

  constructor() {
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
      this.line = car.line;
      this.partNumber = car.partNumber;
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
  readonly nextOwner = signal('');

  readonly allowed = () => hasRole(this.auth.user());
  readonly car = computed(() => this.store.find(this.id() ?? ''));
  readonly actions = computed(() => {
    const car = this.car();
    return car ? actionsFor(car, this.auth.user()) : [];
  });
  readonly canReassign = computed(() => {
    const car = this.car();
    return !!car && isApprover(this.auth.user()) && car.status !== 'Closed' && car.status !== 'Cancelled';
  });
  readonly files = computed(() => this.car()?.attachments.filter((file) => !file.deletedAt) ?? []);

  has(action: CarAction): boolean {
    return !!this.car() && this.actions().includes(action);
  }

  saveDraft(open: boolean): void {
    const user = this.auth.user();
    const car = this.car();
    if (!user || !car) return;
    this.message.set(
      this.store.saveDraft(
        user,
        car.id,
        {
          title: this.title,
          description: this.description,
          source: this.source,
          severity: this.severity,
          plant: this.plant,
          line: this.line,
          partNumber: this.partNumber,
          ownerId: this.ownerId,
          approverId: this.approverId,
          dueDate: this.dueDate,
        },
        open,
      ) ?? '',
    );
  }

  run(action: CarAction): void {
    const user = this.auth.user();
    const car = this.car();
    if (!user || !car) return;
    const error = this.store.act(user, car.id, action, {
      containmentAction: this.containment() || car.containmentAction,
      rootCause: this.cause() || car.rootCause,
      correctiveActionPlan: this.plan() || car.correctiveActionPlan,
      verificationNotes: this.notes() || car.verificationNotes,
      comment: this.comment(),
    });
    this.message.set(error ?? '');
    if (!error) this.comment.set('');
  }

  reassign(): void {
    const user = this.auth.user();
    const car = this.car();
    if (!user || !car) return;
    this.message.set(this.store.reassign(user, car.id, this.nextOwner()) ?? '');
  }

  async addFile(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    const user = this.auth.user();
    const car = this.car();
    input.value = '';
    if (!file || !user || !car) return;
    this.message.set((await this.store.addFile(user, car.id, file)) ?? '');
  }

  removeFile(fileId: string): void {
    const user = this.auth.user();
    const car = this.car();
    if (!user || !car) return;
    this.message.set(this.store.removeFile(user, car.id, fileId) ?? '');
  }

  download(name: string): void {
    const blob = new Blob([`Sample file for the preview: ${name}`], { type: 'text/plain' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = name;
    link.click();
    URL.revokeObjectURL(url);
  }

  size(bytes: number): string {
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  }
}
