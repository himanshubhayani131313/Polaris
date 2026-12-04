import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { CarStatus, Severity } from '../data/demo-data';

export interface CarListItem {
  id: string;
  number: string;
  title: string;
  status: CarStatus;
  severity: Severity;
  plant: string;
  partNumber: string | null;
  ownerId: string | null;
  ownerName: string | null;
  approverId: string | null;
  approverName: string | null;
  dueDate: string | null;
  overdue: boolean;
}

export interface PagedCars {
  items: CarListItem[];
  page: number;
  pageSize: number;
  total: number;
}

export interface CarHistoryItem {
  timestamp: string;
  action: string;
  fromStatus: string | null;
  toStatus: string | null;
  field: string | null;
  oldValue: string | null;
  newValue: string | null;
  comment: string | null;
  userName: string;
}

export interface CarDetail {
  id: string;
  number: string;
  title: string;
  description: string;
  source: string;
  severity: Severity;
  plant: string;
  line: string | null;
  partNumber: string | null;
  initiatorId: string;
  initiatorName: string;
  ownerId: string | null;
  ownerName: string | null;
  approverId: string | null;
  approverName: string | null;
  dueDate: string | null;
  containmentAction: string | null;
  rootCause: string | null;
  correctiveActionPlan: string | null;
  verificationNotes: string | null;
  status: CarStatus;
  overdue: boolean;
  createdAt: string;
  closedAt: string | null;
  rowVersion: string;
  allowedTransitions: string[];
  history: CarHistoryItem[];
}

export interface CarSummary {
  byStatus: Record<string, number>;
  bySeverity: Record<string, number>;
  overdue: number;
}

export interface CarNotificationItem {
  id: string;
  eventType: string;
  channel: string;
  recipient: string;
  createdAt: string;
  sentAt: string | null;
  attempts: number;
}

export interface CarAttachmentItem {
  id: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  uploadedByName: string;
  uploadedAt: string;
}

export interface NewCarBody {
  title: string;
  description: string;
  source: string;
  severity: string;
  plant: string;
  line: string | null;
  partNumber: string | null;
  ownerId: string | null;
  approverId: string | null;
  dueDate: string | null;
}

export interface CarListParams {
  status?: string;
  severity?: string;
  plant?: string;
  ownerId?: string;
        overdue?: boolean;
        search?: string;
        sort?: string;
  page?: number;
}

@Injectable({ providedIn: 'root' })
export class CarApi {
  private readonly http = inject(HttpClient);

  list(query: CarListParams): Observable<PagedCars> {
    let params = new HttpParams().set('page', query.page ?? 1).set('pageSize', 20);
    if (query.status) params = params.set('status', query.status);
    if (query.severity) params = params.set('severity', query.severity);
    if (query.plant) params = params.set('plant', query.plant);
    if (query.ownerId) params = params.set('ownerId', query.ownerId);
    if (query.overdue) params = params.set('overdue', 'true');
    if (query.search) params = params.set('search', query.search);
    if (query.sort) params = params.set('sort', query.sort);
    return this.http.get<PagedCars>('/api/v1/cars', { params });
  }

  summary(): Observable<CarSummary> {
    return this.http.get<CarSummary>('/api/v1/cars/summary');
  }

  get(id: string): Observable<CarDetail> {
    return this.http.get<CarDetail>(`/api/v1/cars/${id}`);
  }

  create(body: NewCarBody, idempotencyKey: string): Observable<CarDetail> {
    return this.http.post<CarDetail>('/api/v1/cars', body, { headers: { 'Idempotency-Key': idempotencyKey } });
  }

  update(id: string, body: NewCarBody & { rowVersion: string }): Observable<CarDetail> {
    return this.http.put<CarDetail>(`/api/v1/cars/${id}`, body);
  }

  transition(
    id: string,
    body: {
      toStatus: string;
      comment?: string | null;
      containmentAction?: string | null;
      rootCause?: string | null;
      correctiveActionPlan?: string | null;
      verificationNotes?: string | null;
      rowVersion: string;
    },
  ): Observable<CarDetail> {
    return this.http.post<CarDetail>(`/api/v1/cars/${id}/transitions`, body);
  }

  comment(id: string, comment: string): Observable<CarDetail> {
    return this.http.post<CarDetail>(`/api/v1/cars/${id}/comments`, { comment });
  }

  reassign(id: string, ownerId: string, rowVersion: string): Observable<CarDetail> {
    return this.http.post<CarDetail>(`/api/v1/cars/${id}/owner`, { ownerId, rowVersion });
  }

  attachments(id: string): Observable<CarAttachmentItem[]> {
    return this.http.get<CarAttachmentItem[]>(`/api/v1/cars/${id}/attachments`);
  }

  notifications(id: string): Observable<CarNotificationItem[]> {
    return this.http.get<CarNotificationItem[]>(`/api/v1/cars/${id}/notifications`);
  }

  runReminders(): Observable<{ queued: number }> {
    return this.http.post<{ queued: number }>('/api/v1/admin/reminders/run', {});
  }

  upload(id: string, file: File): Observable<CarAttachmentItem> {
    const body = new FormData();
    body.append('file', file, file.name);
    return this.http.post<CarAttachmentItem>(`/api/v1/cars/${id}/attachments`, body);
  }

  download(id: string, attachmentId: string): Observable<Blob> {
    return this.http.get(`/api/v1/cars/${id}/attachments/${attachmentId}`, { responseType: 'blob' });
  }

  removeAttachment(id: string, attachmentId: string): Observable<void> {
    return this.http.delete<void>(`/api/v1/cars/${id}/attachments/${attachmentId}`);
  }
}
