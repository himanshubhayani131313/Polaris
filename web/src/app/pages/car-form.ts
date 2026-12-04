import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { CarStore } from '../data/car-store';
import { PLANTS, SEVERITIES, SOURCES, Severity, canRaise, todayIso } from '../data/demo-data';

@Component({
  selector: 'app-car-form',
  imports: [FormsModule, RouterLink],
  templateUrl: './car-form.html',
})
export class CarFormPage {
  private readonly auth = inject(AuthService);
  private readonly store = inject(CarStore);
  private readonly router = inject(Router);

  readonly plants = PLANTS;
  readonly sources = SOURCES;
  readonly severities = SEVERITIES;
  readonly owners = this.store.owners;
  readonly approvers = this.store.approvers;
  readonly today = todayIso();
  readonly errors = signal<string[]>([]);
  readonly canCreate = () => canRaise(this.auth.user());

  title = '';
  description = '';
  source = '';
  severity: Severity | '' = '';
  plant = '';
  line = '';
  partNumber = '';
  ownerId = '';
  approverId = '';
  dueDate = '';

  save(open: boolean): void {
    const user = this.auth.user();
    if (!user) return;
    const result = this.store.create(
      user,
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
    );
    this.errors.set(result.errors);
    if (result.car && result.errors.length === 0) {
      void this.router.navigate(['/cars', result.car.number]);
    }
  }
}
