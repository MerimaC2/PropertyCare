import { PageRequest } from '../../core/models/paging/page-request';

export interface AssetTypeDto {
  id: number;
  name: string;
  defaultSlaHours?: number | null;
  assetCount: number;
}

/** Mirrors the backend ListAssetTypesPagedQuery. */
export interface ListAssetTypesQuery {
  paging: PageRequest;
  search?: string | null;
  minSlaHours?: number | null;
  maxSlaHours?: number | null;
  inUse?: boolean | null;
}

export interface SaveAssetTypeCommand {
  name: string;
  defaultSlaHours?: number | null;
}
