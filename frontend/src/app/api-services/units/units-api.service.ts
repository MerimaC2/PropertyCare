import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { buildHttpParams } from '../../core/models/build-http-params';
import { PageResult } from '../../core/models/paging/page-result';
import { CreateUnitCommand, ListUnitsQuery, UnitDto, UpdateUnitCommand } from './units-api.models';

@Injectable({ providedIn: 'root' })
export class UnitsApiService {
  private readonly apiUrl = `${environment.apiUrl}/api/units`;

  constructor(private http: HttpClient) {}

  /** Paged, filtered list for the units screen. */
  list(query: ListUnitsQuery): Observable<PageResult<UnitDto>> {
    const params = buildHttpParams(query as unknown as Record<string, unknown>);
    return this.http.get<PageResult<UnitDto>>(this.apiUrl, { params });
  }

  /** All units of one building, unpaged, for dropdowns. */
  listByBuilding(buildingId: number): Observable<UnitDto[]> {
    const params = new HttpParams().set('buildingId', buildingId);
    return this.http.get<UnitDto[]>(`${this.apiUrl}/by-building`, { params });
  }

  create(command: CreateUnitCommand): Observable<number> {
    return this.http.post<number>(this.apiUrl, command);
  }

  update(id: number, command: UpdateUnitCommand): Observable<void> {
    return this.http.put<void>(`${this.apiUrl}/${id}`, command);
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`);
  }
}
