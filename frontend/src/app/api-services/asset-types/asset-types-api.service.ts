import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { buildHttpParams } from '../../core/models/build-http-params';
import { PageResult } from '../../core/models/paging/page-result';
import { AssetTypeDto, ListAssetTypesQuery, SaveAssetTypeCommand } from './asset-types-api.models';

@Injectable({ providedIn: 'root' })
export class AssetTypesApiService {
  private readonly apiUrl = `${environment.apiUrl}/api/asset-types`;

  constructor(private http: HttpClient) {}

  /** Paged, filtered list for the asset types screen. */
  list(query: ListAssetTypesQuery): Observable<PageResult<AssetTypeDto>> {
    const params = buildHttpParams(query as unknown as Record<string, unknown>);
    return this.http.get<PageResult<AssetTypeDto>>(this.apiUrl, { params });
  }

  /** All asset types, unpaged, for dropdowns. */
  all(): Observable<AssetTypeDto[]> {
    return this.http.get<AssetTypeDto[]>(`${this.apiUrl}/all`);
  }

  create(command: SaveAssetTypeCommand): Observable<number> {
    return this.http.post<number>(this.apiUrl, command);
  }

  update(id: number, command: SaveAssetTypeCommand): Observable<void> {
    return this.http.put<void>(`${this.apiUrl}/${id}`, command);
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`);
  }
}
