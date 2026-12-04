import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AuthService } from '../core/auth.service';
import { CarApi, CarDetail } from '../core/car.api';
import { DemoUser } from '../data/demo-data';
import { CarFormPage } from './car-form';

describe('CarFormPage', () => {
  const people = signal<DemoUser[]>([
    { id: 'owner', email: 'ram@x', displayName: 'Ram', roles: ['Car.Owner'] },
    { id: 'approver', email: 'jana@x', displayName: 'Jana', roles: ['Car.Approver'] },
    { id: 'initiator', email: 'himanshu@x', displayName: 'Himanshu', roles: ['Car.Initiator'] },
  ]);
  let fixture: ComponentFixture<CarFormPage>;
  let create: jasmine.Spy;

  beforeEach(async () => {
    create = jasmine.createSpy('create').and.returnValue(of(sample()));
    await TestBed.configureTestingModule({
      imports: [CarFormPage],
      providers: [
        { provide: AuthService, useValue: { people } },
        { provide: CarApi, useValue: { create, update: create, transition: create } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(CarFormPage);
    fixture.detectChanges();
  });

  it('lists owners and approvers in their own menus', () => {
    expect(fixture.componentInstance.owners().map((user) => user.displayName)).toEqual(['Ram']);
    expect(fixture.componentInstance.approvers().map((user) => user.displayName)).toEqual(['Jana']);
    expect(fixture.nativeElement.textContent).toContain('Ram');
    expect(fixture.nativeElement.textContent).toContain('Jana');
    expect(fixture.nativeElement.textContent).not.toContain('Himanshu');
  });

  it('keeps a draft until the required fields are filled', () => {
    fixture.componentInstance.save(false);

    expect(fixture.componentInstance.errors()).toContain('Title is required.');
    expect(create).not.toHaveBeenCalled();
  });

  it('asks for the owner, approver, and a future due date before opening', () => {
    fill(fixture.componentInstance);
    fixture.componentInstance.dueDate = '2000-01-01';

    fixture.componentInstance.save(true);

    expect(fixture.componentInstance.errors()).toEqual([
      'Owner is required.',
      'Approver is required.',
      'Due date must be today or later.',
    ]);
    expect(create).not.toHaveBeenCalled();
  });

  it('saves a draft without opening it', () => {
    fill(fixture.componentInstance);
    let opened = true;
    fixture.componentInstance.created.subscribe((event) => (opened = event.opened));

    fixture.componentInstance.save(false);

    expect(create).toHaveBeenCalled();
    expect(opened).toBeFalse();
    expect(fixture.componentInstance.saving()).toBeFalse();
  });
});

function fill(page: CarFormPage): void {
  page.title = 'Torque check';
  page.description = 'Out of range.';
  page.source = 'InternalAudit';
  page.severity = 'High';
  page.plant = 'Acme Rockets - Plant 1';
}

function sample(): CarDetail {
  return {
    id: 'car-1',
    number: 'CAR-2026-0025',
    title: 'Torque check',
    description: 'Out of range.',
    source: 'InternalAudit',
    severity: 'High',
    plant: 'Acme Rockets - Plant 1',
    line: null,
    partNumber: null,
    initiatorId: 'initiator',
    initiatorName: 'Himanshu',
    ownerId: null,
    ownerName: null,
    approverId: null,
    approverName: null,
    dueDate: null,
    containmentAction: null,
    rootCause: null,
    correctiveActionPlan: null,
    verificationNotes: null,
    status: 'Draft',
    overdue: false,
    createdAt: '2026-12-04T10:00:00Z',
    closedAt: null,
    rowVersion: 'row',
    allowedTransitions: ['Open'],
    history: [],
  };
}
