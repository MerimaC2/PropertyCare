import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { buildHttpParams } from '../../core/models/build-http-params';
import { PageResult } from '../../core/models/paging/page-result';
import { JobRunDto, ListJobRunsQuery, ScheduledJobDto } from './scheduled-jobs-api.models';

/** Scheduled background jobs: status, run log and "Run now" (administrators). */
@Injectable({ providedIn: 'root' })
export class ScheduledJobsApiService {
  private readonly apiUrl = `${environment.apiUrl}/api/scheduled-jobs`;

  constructor(private http: HttpClient) {}

  list(): Observable<ScheduledJobDto[]> {
    return this.http.get<ScheduledJobDto[]>(this.apiUrl);
  }

  listRuns(query: ListJobRunsQuery): Observable<PageResult<JobRunDto>> {
    const params = buildHttpParams(query as unknown as Record<string, unknown>);
    return this.http.get<PageResult<JobRunDto>>(`${this.apiUrl}/runs`, { params });
  }

  /** Runs the job now and returns the finished run (succeeded or failed). */
  run(id: number): Observable<JobRunDto> {
    return this.http.post<JobRunDto>(`${this.apiUrl}/${id}/run`, {});
  }
}
