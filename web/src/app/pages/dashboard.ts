import { Component, effect, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { apiError } from '../core/api-error';
import { CarApi, CarSummary } from '../core/car.api';
import { SEVERITIES, STATUSES, STATUS_LABEL, Severity, CarStatus, hasRole, isApprover } from '../data/demo-data';

const empty = (): CarSummary => ({
  byStatus: Object.fromEntries(STATUSES.map((status) => [status, 0])) as Record<CarStatus, number>,
  bySeverity: Object.fromEntries(SEVERITIES.map((severity) => [severity, 0])) as Record<Severity, number>,
  overdue: 0,
});

@Component({
  selector: 'app-dashboard',
  imports: [RouterLink],
  template: `
    @if (!allowed()) {
      <section class="blocked">
        <h1>No access</h1>
        <p>This person has no CAR role. The plant system refuses the list, the dashboard, and every CAR.</p>
      </section>
    } @else {
      <header class="page-head">
        <div>
          <h1>Open problems</h1>
          <p>Acme Rockets. One owner, one due date, the same steps for every CAR.</p>
        </div>
      </header>

      @if (error()) {
        <p class="error">{{ error() }}</p>
      }

      @if (approver()) {
        <p>
          <button type="button" (click)="remind()">Send due reminders</button>
          @if (reminded()) { <span> {{ reminded() }}</span> }
        </p>
      }

      <a class="overdue-banner" routerLink="/cars" [queryParams]="{ overdue: 'yes' }">
        <strong>{{ summary().overdue }}</strong>
        <span>overdue. Due date has passed and the CAR is still open.</span>
      </a>

      <h2>By stage</h2>
      <div class="count-grid">
        @for (status of statuses; track status) {
          <a [routerLink]="['/cars']" [queryParams]="{ status }">
            <strong>{{ summary().byStatus[status] }}</strong>
            <span>{{ labels[status] }}</span>
          </a>
        }
      </div>

      <h2>By severity</h2>
      <div class="count-grid severity">
        @for (severity of severities; track severity) {
          <a [routerLink]="['/cars']" [queryParams]="{ severity }">
            <strong>{{ summary().bySeverity[severity] }}</strong>
            <span>{{ severity }}</span>
          </a>
        }
      </div>
    }
  `,
})
export class DashboardPage {
  private readonly auth = inject(AuthService);
  private readonly api = inject(CarApi);
  readonly summary = signal(empty());
  readonly error = signal('');
  readonly statuses = STATUSES;
  readonly severities = SEVERITIES;
  readonly labels = STATUS_LABEL;
  readonly allowed = () => hasRole(this.auth.user());
  readonly approver = () => isApprover(this.auth.user());
  readonly reminded = signal('');

  remind(): void {
    this.api.runReminders().subscribe({
      next: (result) => this.reminded.set(result.queued === 0 ? 'No new reminders. Today’s notices are already queued.' : `${result.queued} reminders queued. They send in the background and do not change the CARs.`),
      error: (error) => this.reminded.set(apiError(error)),
    });
  }

  constructor() {
    effect(() => {
      if (!hasRole(this.auth.user())) return;
      this.api.summary().subscribe({
        next: (summary) => {
          const base = empty();
          this.summary.set({
            byStatus: { ...base.byStatus, ...summary.byStatus },
            bySeverity: { ...base.bySeverity, ...summary.bySeverity },
            overdue: summary.overdue,
          });
          this.error.set('');
        },
        error: () => this.error.set('The dashboard could not be loaded.'),
      });
    });
  }
}
