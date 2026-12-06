import { Injectable } from '@angular/core';
import { HttpClient, HttpResponse } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { buildHttpParams } from '../../core/models/build-http-params';
import { InterventionsReportQuery } from './reports-api.models';

/**
 * PDF reports. The full response is returned (not only the body) so the caller can read the
 * file name from the Content-Disposition header.
 */
@Injectable({ providedIn: 'root' })
export class ReportsApiService {
  private readonly apiUrl = `${environment.apiUrl}/api/reports`;

  constructor(private http: HttpClient) {}

  interventions(query: InterventionsReportQuery): Observable<HttpResponse<Blob>> {
    const params = buildHttpParams(query as unknown as Record<string, unknown>);
    return this.http.get(`${this.apiUrl}/interventions`, { params, responseType: 'blob', observe: 'response' });
  }

  workOrder(id: number): Observable<HttpResponse<Blob>> {
    return this.http.get(`${this.apiUrl}/work-orders/${id}`, { responseType: 'blob', observe: 'response' });
  }
}
