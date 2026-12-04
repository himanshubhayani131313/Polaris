import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { CarStore } from '../data/car-store';
import { SEVERITIES, STATUSES, STATUS_LABEL, hasRole } from '../data/demo-data';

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
  private readonly store = inject(CarStore);
  readonly summary = this.store.summary;
  readonly statuses = STATUSES;
  readonly severities = SEVERITIES;
  readonly labels = STATUS_LABEL;
  readonly allowed = () => hasRole(this.auth.user());
}
