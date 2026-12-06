import { PageRequest } from '../../core/models/paging/page-request';

export interface AssetDto {
  id: number;
  unitId: number;
  unitLabel: string;
  buildingId: number;
  buildingName: string;
  name: string;
  assetTypeId: number;
  assetTypeName: string;
  /** Requests for this asset that are not completed or cancelled yet. */
  openRequestCount: number;
}

/** Mirrors the backend ListAssetsQuery: paging + 5 filter parameters. */
export interface ListAssetsQuery {
  paging: PageRequest;
  search?: string | null;
  buildingId?: number | null;
  unitId?: number | null;
  assetTypeId?: number | null;
  hasOpenRequests?: boolean | null;
}

export interface CreateAssetCommand {
  unitId: number;
  name: string;
  assetTypeId: number;
}

export interface UpdateAssetCommand {
  name: string;
  assetTypeId: number;
}
