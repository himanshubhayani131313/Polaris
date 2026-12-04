import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { of } from 'rxjs';
import { AuthService } from '../core/auth.service';
import { CarApi } from '../core/car.api';
import { DemoUser } from '../data/demo-data';
import { CarListPage } from './car-list';

describe('CarListPage', () => {
  const user = signal<DemoUser | null>({ id: 'i', email: 'h@x', displayName: 'Himanshu', roles: ['Car.Initiator'] });
  const people = signal<DemoUser[]>([
    { id: 'owner', email: 'ram@x', displayName: 'Ram', roles: ['Car.Owner'] },
    { id: 'approver', email: 'jana@x', displayName: 'Jana', roles: ['Car.Approver'] },
  ]);
  let fixture: ComponentFixture<CarListPage>;
  let list: jasmine.Spy;
  let navigate: jasmine.Spy;

  beforeEach(async () => {
    list = jasmine.createSpy('list').and.returnValue(of({ items: [], page: 2, pageSize: 20, total: 0 }));
    navigate = jasmine.createSpy('navigate').and.resolveTo(true);
    TestBed.overrideComponent(CarListPage, { set: { imports: [], template: '' } });
    await TestBed.configureTestingModule({
      imports: [CarListPage],
      providers: [
        { provide: AuthService, useValue: { user, people } },
        { provide: CarApi, useValue: { list } },
        { provide: Router, useValue: { navigate } },
        {
          provide: ActivatedRoute,
          useValue: { queryParamMap: of(convertToParamMap({ search: 'CAR-2026-0001', sort: 'dueDate', page: '2' })) },
        },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(CarListPage);
    fixture.detectChanges();
    TestBed.flushEffects();
  });

  it('asks the API for the search text and the due-date sort', () => {
    expect(list).toHaveBeenCalledWith(
      jasmine.objectContaining({ search: 'CAR-2026-0001', sort: 'dueDate', page: 2, overdue: false }),
    );
  });

  it('offers only owners in the owner filter', () => {
    expect(fixture.componentInstance.owners().map((person) => person.displayName)).toEqual(['Ram']);
  });

  it('clears the page when the search changes', () => {
    fixture.componentInstance.filter('search', 'bolt');

    expect(navigate).toHaveBeenCalledWith([], {
      relativeTo: TestBed.inject(ActivatedRoute),
      queryParams: { search: 'bolt', page: null },
      queryParamsHandling: 'merge',
    });
  });
});
