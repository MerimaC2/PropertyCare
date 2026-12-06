import { PageRequest } from '../../core/models/paging/page-request';

export interface UnitDto {
  id: number;
  buildingId: number;
  buildingName: string;
  label: string;
  assetCount: number;
  /** Requests in this unit that are not completed or cancelled yet. */
  openRequestCount: number;
}

/** Mirrors the backend ListUnitsQuery: paging + 5 filter parameters. */
export interface ListUnitsQuery {
  paging: PageRequest;
  search?: string | null;
  buildingId?: number | null;
  minAssetCount?: number | null;
  maxAssetCount?: number | null;
  hasOpenRequests?: boolean | null;
}

export interface CreateUnitCommand {
  buildingId: number;
  label: string;
}

export interface UpdateUnitCommand {
  label: string;
}
