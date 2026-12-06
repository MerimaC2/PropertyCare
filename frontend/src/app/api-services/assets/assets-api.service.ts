import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { buildHttpParams } from '../../core/models/build-http-params';
import { PageResult } from '../../core/models/paging/page-result';
import {
  AssetDto,
  CreateAssetCommand,
  ListAssetsQuery,
  UpdateAssetCommand
} from './assets-api.models';

@Injectable({ providedIn: 'root' })
export class AssetsApiService {
  private readonly apiUrl = `${environment.apiUrl}/api/assets`;

  constructor(private http: HttpClient) {}

  /** Paged, filtered list for the assets screen. */
  list(query: ListAssetsQuery): Observable<PageResult<AssetDto>> {
    const params = buildHttpParams(query as unknown as Record<string, unknown>);
    return this.http.get<PageResult<AssetDto>>(this.apiUrl, { params });
  }

  create(command: CreateAssetCommand): Observable<number> {
    return this.http.post<number>(this.apiUrl, command);
  }

  update(id: number, command: UpdateAssetCommand): Observable<void> {
    return this.http.put<void>(`${this.apiUrl}/${id}`, command);
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`);
  }
}
