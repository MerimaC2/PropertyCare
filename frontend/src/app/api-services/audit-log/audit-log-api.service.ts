import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { buildHttpParams } from '../../core/models/build-http-params';
import { PageResult } from '../../core/models/paging/page-result';
import { AuditLogEntryDto, AuditLogLookupsDto, ListAuditLogQuery } from './audit-log-api.models';

/** Read-only audit log of requests and work orders (administrators). */
@Injectable({ providedIn: 'root' })
export class AuditLogApiService {
  private readonly apiUrl = `${environment.apiUrl}/api/audit-log`;

  constructor(private http: HttpClient) {}

  list(query: ListAuditLogQuery): Observable<PageResult<AuditLogEntryDto>> {
    const params = buildHttpParams(query as unknown as Record<string, unknown>);
    return this.http.get<PageResult<AuditLogEntryDto>>(this.apiUrl, { params });
  }

  getLookups(): Observable<AuditLogLookupsDto> {
    return this.http.get<AuditLogLookupsDto>(`${this.apiUrl}/lookups`);
  }
}
