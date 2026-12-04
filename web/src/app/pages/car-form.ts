import { Component, computed, inject, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { of, switchMap, tap } from 'rxjs';
import { AuthService } from '../core/auth.service';
import { apiError } from '../core/api-error';
import { CarApi, NewCarBody } from '../core/car.api';
import { PLANTS, SEVERITIES, SOURCES, todayIso } from '../data/demo-data';

@Component({
  selector: 'app-car-form',
  imports: [FormsModule],
  templateUrl: './car-form.html',
})
export class CarFormPage {
  private readonly auth = inject(AuthService);
  private readonly api = inject(CarApi);
  private readonly idempotencyKey = crypto.randomUUID();
  private draftId = '';
  private draftVersion = '';

  readonly dismissed = output<void>();
  readonly created = output<{ id: string; opened: boolean }>();

  readonly plants = PLANTS;
  readonly sources = SOURCES;
  readonly severities = SEVERITIES;
  readonly owners = computed(() => this.auth.people().filter((user) => user.roles.includes('Car.Owner')));
  readonly approvers = computed(() => this.auth.people().filter((user) => user.roles.includes('Car.Approver')));
  readonly today = todayIso();
  readonly errors = signal<string[]>([]);
  readonly saving = signal(false);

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

  save(open: boolean): void {
    if (this.saving()) return;
    const errors = validate(this.body(), open, this.today);
    this.errors.set(errors);
    if (errors.length) return;

    this.saving.set(true);
    const saved = this.draftId
      ? this.api.update(this.draftId, { ...this.body(), rowVersion: this.draftVersion })
      : this.api.create(this.body(), this.idempotencyKey);
    const request = saved.pipe(
      tap((car) => {
        this.draftId = car.id;
        this.draftVersion = car.rowVersion;
      }),
      switchMap((car) => (open ? this.api.transition(car.id, { toStatus: 'Open', rowVersion: car.rowVersion }) : of(car))),
    );
    request.subscribe({
      next: (car) => {
        this.saving.set(false);
        this.created.emit({ id: car.id, opened: open });
      },
      error: (error) => {
        this.saving.set(false);
        this.errors.set([apiError(error)]);
      },
    });
  }

  private body(): NewCarBody {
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
}

function validate(input: NewCarBody, open: boolean, today: string): string[] {
  const errors: string[] = [];
  if (!input.title) errors.push('Title is required.');
  if (input.title.length > 200) errors.push('Title must be 200 characters or fewer.');
  if (!input.description) errors.push('Description is required.');
  if (!input.source) errors.push('Source is required.');
  if (!SEVERITIES.includes(input.severity as (typeof SEVERITIES)[number])) errors.push('Severity is required.');
  if (!input.plant) errors.push('Plant is required.');
  if (open && !input.ownerId) errors.push('Owner is required.');
  if (open && !input.approverId) errors.push('Approver is required.');
  if (open && !input.dueDate) errors.push('Due date is required.');
  if (open && input.dueDate && input.dueDate < today) errors.push('Due date must be today or later.');
  return errors;
}
