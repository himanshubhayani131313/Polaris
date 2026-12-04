import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { of } from 'rxjs';
import { AuthService } from '../core/auth.service';
import { CarApi, CarDetail } from '../core/car.api';
import { DemoUser } from '../data/demo-data';
import { CarDetailPage } from './car-detail';

describe('CarDetailPage', () => {
  const user = signal<DemoUser | null>({ id: 'a', email: 'jana@x', displayName: 'Jana', roles: ['Car.Approver'] });
  const people = signal<DemoUser[]>([
    { id: 'owner', email: 'ram@x', displayName: 'Ram', roles: ['Car.Owner'] },
    { id: 'approver', email: 'jana@x', displayName: 'Jana', roles: ['Car.Approver'] },
    { id: 'both', email: 'mix@x', displayName: 'Mix', roles: ['Car.Owner', 'Car.Approver'] },
  ]);
  let fixture: ComponentFixture<CarDetailPage>;
  let comment: jasmine.Spy;

  beforeEach(async () => {
    comment = jasmine.createSpy('comment').and.returnValue(of(sample()));
    TestBed.overrideComponent(CarDetailPage, { set: { imports: [], template: '' } });
    await TestBed.configureTestingModule({
      imports: [CarDetailPage],
      providers: [
        { provide: AuthService, useValue: { user, people } },
        { provide: CarApi, useValue: { comment, attachments: () => of([]), notifications: () => of([]) } },
        { provide: ActivatedRoute, useValue: { paramMap: of(convertToParamMap({})) } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(CarDetailPage);
    fixture.detectChanges();
  });

  it('keeps owners and approvers in separate menus', () => {
    expect(fixture.componentInstance.owners().map((person) => person.displayName)).toEqual(['Ram', 'Mix']);
    expect(fixture.componentInstance.approvers().map((person) => person.displayName)).toEqual(['Jana', 'Mix']);
  });

  it('does not post a blank comment', () => {
    fixture.componentInstance.car.set(sample());
    fixture.componentInstance.note.set('   ');

    fixture.componentInstance.addComment();

    expect(comment).not.toHaveBeenCalled();
  });

  it('posts a comment and clears the box', () => {
    fixture.componentInstance.car.set(sample());
    fixture.componentInstance.note.set(' Checked the line. ');

    fixture.componentInstance.addComment();

    expect(comment).toHaveBeenCalledWith('car-1', 'Checked the line.');
    expect(fixture.componentInstance.note()).toBe('');
  });

  it('lets an approver reassign until the CAR is closed', () => {
    fixture.componentInstance.car.set(sample());
    expect(fixture.componentInstance.canReassign()).toBeTrue();

    fixture.componentInstance.car.set({ ...sample(), status: 'Closed' });
    expect(fixture.componentInstance.canReassign()).toBeFalse();
  });
});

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
    initiatorId: 'i',
    initiatorName: 'Himanshu',
    ownerId: 'owner',
    ownerName: 'Ram',
    approverId: 'approver',
    approverName: 'Jana',
    dueDate: '2026-12-11',
    containmentAction: null,
    rootCause: null,
    correctiveActionPlan: null,
    verificationNotes: null,
    status: 'Open',
    overdue: false,
    createdAt: '2026-12-04T10:00:00Z',
    closedAt: null,
    rowVersion: 'row',
    allowedTransitions: [],
    history: [],
  };
}
