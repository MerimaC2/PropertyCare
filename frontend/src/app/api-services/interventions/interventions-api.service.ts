import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { buildHttpParams } from '../../core/models/build-http-params';
import { PageResult } from '../../core/models/paging/page-result';
import {
  AddWorkLogCommand,
  ChangeWorkOrderStatusCommand,
  InterventionDto,
  ListMyInterventionsQuery
} from './interventions-api.models';

@Injectable({ providedIn: 'root' })
export class InterventionsApiService {
  private readonly apiUrl = `${environment.apiUrl}/api/interventions`;

  constructor(private http: HttpClient) {}

  listMine(query: ListMyInterventionsQuery): Observable<PageResult<InterventionDto>> {
    const params = buildHttpParams(query as unknown as Record<string, unknown>);
    return this.http.get<PageResult<InterventionDto>>(this.apiUrl, { params });
  }

  addLog(workOrderId: number, command: AddWorkLogCommand): Observable<number> {
    return this.http.post<number>(`${this.apiUrl}/${workOrderId}/logs`, command);
  }

  changeStatus(workOrderId: number, command: ChangeWorkOrderStatusCommand): Observable<number> {
    return this.http.patch<number>(`${this.apiUrl}/${workOrderId}/status`, command);
  }
}
