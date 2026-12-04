import { Component, HostListener, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { DatePipe } from '@angular/common';
import { AuthService } from '../core/auth.service';
import { apiError } from '../core/api-error';
import { CarApi, CarListItem } from '../core/car.api';
import { CarFormPage } from './car-form';
import { PLANTS, SEVERITIES, STATUSES, STATUS_LABEL, canRaise, hasRole } from '../data/demo-data';

@Component({
  selector: 'app-car-list',
  imports: [RouterLink, DatePipe, CarFormPage],
  templateUrl: './car-list.html',
})
export class CarListPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly auth = inject(AuthService);
  private readonly api = inject(CarApi);
  private readonly params = toSignal(this.route.queryParamMap);
  private request = 0;

  readonly labels = STATUS_LABEL;
  readonly statuses = STATUSES;
  readonly severities = SEVERITIES;
  readonly plants = PLANTS;
  readonly owners = computed(() => this.auth.people().filter((user) => user.roles.includes('Car.Owner')));
  readonly allowed = () => hasRole(this.auth.user());
  readonly canCreate = () => canRaise(this.auth.user());
  readonly creating = signal(false);
  readonly error = signal('');
  readonly refreshTick = signal(0);
  readonly result = signal<{ rows: CarListItem[]; total: number; page: number; pages: number }>({
    rows: [],
    total: 0,
    page: 1,
    pages: 1,
  });

  constructor() {
    effect(() => {
      if (this.params()?.get('new') === '1' && this.canCreate()) this.creating.set(true);
    });

    effect(() => {
      const params = this.params();
      const tick = this.refreshTick();
      if (!hasRole(this.auth.user())) return;
      untracked(() => this.load(params, tick));
    });
  }

  openNew(): void {
    this.creating.set(true);
  }

  closeNew(): void {
    this.creating.set(false);
    if (this.params()?.get('new') === '1') {
      void this.router.navigate([], {
        relativeTo: this.route,
        queryParams: { new: null },
        queryParamsHandling: 'merge',
      });
    }
  }

  onCreated(event: { id: string; opened: boolean }): void {
    this.creating.set(false);
    if (event.opened) {
      void this.router.navigate(['/cars', event.id]);
      return;
    }
    this.refreshTick.update((value) => value + 1);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { new: null, page: null },
      queryParamsHandling: 'merge',
    });
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.creating()) this.closeNew();
  }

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

  private load(params: { get(name: string): string | null } | undefined, _tick: number): void {
    const id = ++this.request;
    const page = Number(params?.get('page') ?? '1') || 1;
    this.api
      .list({
        status: params?.get('status') ?? '',
        severity: params?.get('severity') ?? '',
        plant: params?.get('plant') ?? '',
        ownerId: params?.get('ownerId') ?? '',
        overdue: params?.get('overdue') === 'yes',
        search: params?.get('search') ?? '',
        sort: params?.get('sort') === 'dueDate' ? 'dueDate' : 'createdAt',
        page,
      })
      .subscribe({
        next: (result) => {
          if (id !== this.request) return;
          const pages = Math.max(1, Math.ceil(result.total / result.pageSize));
          this.result.set({ rows: result.items, total: result.total, page: result.page, pages });
          this.error.set('');
        },
        error: (error) => {
          if (id !== this.request) return;
          this.error.set(apiError(error, 'The list could not be loaded.'));
        },
      });
  }
}
