import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { DatePipe } from '@angular/common';
import { AuthService } from '../core/auth.service';
import { CarStore } from '../data/car-store';
import {
  PLANTS,
  SEVERITIES,
  STATUSES,
  STATUS_LABEL,
  USERS,
  canOwn,
  canRaise,
  hasRole,
  isOverdue,
  personName,
} from '../data/demo-data';

@Component({
  selector: 'app-car-list',
  imports: [RouterLink, DatePipe],
  templateUrl: './car-list.html',
})
export class CarListPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly auth = inject(AuthService);
  private readonly store = inject(CarStore);
  private readonly params = toSignal(this.route.queryParamMap);

  readonly labels = STATUS_LABEL;
  readonly statuses = STATUSES;
  readonly severities = SEVERITIES;
  readonly plants = PLANTS;
  readonly owners = USERS.filter(canOwn);
  readonly personName = personName;
  readonly isOverdue = isOverdue;
  readonly allowed = () => hasRole(this.auth.user());
  readonly canCreate = () => canRaise(this.auth.user());

  readonly result = computed(() => {
    const params = this.params();
    return this.store.query({
      status: params?.get('status') ?? '',
      severity: params?.get('severity') ?? '',
      plant: params?.get('plant') ?? '',
      ownerId: params?.get('ownerId') ?? '',
      overdue: params?.get('overdue') === 'yes',
      sort: params?.get('sort') === 'createdAt' ? 'createdAt' : 'dueDate',
      page: Number(params?.get('page') ?? '1') || 1,
    });
  });

  selected(key: string): string {
    return this.params()?.get(key) ?? '';
  }

  filter(key: string, value: string): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { [key]: value || null, page: null },
      queryParamsHandling: 'merge',
    });
  }

  page(next: number): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { page: next <= 1 ? null : next },
      queryParamsHandling: 'merge',
    });
  }
}
