import { PageRequest } from '../../core/models/paging/page-request';

// === COMMANDS ===

export interface CreateMaintenanceRequestCommand {
  title: string;
  description: string;
  buildingId: number;
  unitId?: number | null;
  assetId?: number | null;
  priorityId: number;
}

// === QUERIES ===

/** 5 filter parameters: status, priority, building, date from, date to. */
export interface ListMyMaintenanceRequestsQuery {
  paging: PageRequest;
  statusId?: number | null;
  priorityId?: number | null;
  buildingId?: number | null;
  dateFrom?: Date | null;
  dateTo?: Date | null;
}

/** The triage filters and sorting; the list adds paging, the export adds the format. */
export interface TriageRequestFilters {
  search?: string | null;
  statusId?: number | null;
  priorityId?: number | null;
  buildingId?: number | null;
  dateFrom?: Date | null;
  dateTo?: Date | null;
  sortBy?: string | null;
  sortDesc?: boolean;
}

export interface ListTriageRequestsQuery extends TriageRequestFilters {
  paging: PageRequest;
}

export type ExportFormat = 'csv' | 'xlsx';

// === DTOs ===

export interface MyMaintenanceRequestDto {
  id: number;
  title: string;
  buildingName: string;
  unitLabel?: string | null;
  assetName?: string | null;
  priorityName: string;
  priorityAbrv: string;
  statusName: string;
  statusAbrv: string;
  createdAtUtc: string;
}

export interface TriageRequestDto {
  id: number;
  title: string;
  description: string;
  buildingName: string;
  unitLabel?: string | null;
  priorityName: string;
  priorityAbrv: string;
  statusName: string;
  statusAbrv: string;
  statusIsTerminal: boolean;
  createdByName: string;
  assignedToName?: string | null;
  createdAtUtc: string;
}

/** A photo attached to a maintenance request. `url` is relative to the API origin. */
export interface RequestImageDto {
  id: number;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  url: string;
}

/** A comment on a request. `isMine` marks the current user's own comments. */
export interface RequestCommentDto {
  id: number;
  text: string;
  authorName: string;
  authorRole: string;
  isMine: boolean;
  createdAtUtc: string;
}

export interface AddRequestCommentCommand {
  text: string;
}

export interface RequestWorkOrderDto {
  id: number;
  technicianName: string;
  statusName: string;
  /** Note the administrator wrote when assigning the request. */
  note?: string | null;
  totalMinutes: number;
  createdAtUtc: string;
  /** True when the signed-in user is the assigned technician. */
  isMine: boolean;
  /** Completed or cancelled: no more work can be logged. */
  statusIsTerminal: boolean;
  /** Logged work, newest first. Empty for reporters. */
  logs: RequestWorkLogDto[];
}

export interface RequestWorkLogDto {
  id: number;
  note: string;
  minutesSpent: number;
  createdAtUtc: string;
}

/** One row of the status timeline. */
export interface RequestStatusHistoryDto {
  fromStatusName?: string | null;
  toStatusName: string;
  changedByName: string;
  note?: string | null;
  createdAtUtc: string;
}

/** Everything about one request, for the details screen of every role. */
export interface RequestDetailsDto {
  id: number;
  title: string;
  description: string;
  buildingName: string;
  buildingAddress?: string | null;
  unitLabel?: string | null;
  assetName?: string | null;
  priorityName: string;
  priorityAbrv: string;
  statusName: string;
  statusAbrv: string;
  statusIsTerminal: boolean;
  createdByName: string;
  createdAtUtc: string;
  workOrder?: RequestWorkOrderDto | null;
  images: RequestImageDto[];
  history: RequestStatusHistoryDto[];
  comments: RequestCommentDto[];
}
