import { PageRequest } from '../../core/models/paging/page-request';

export interface WorkLogDto {
  id: number;
  note: string;
  minutesSpent: number;
  createdAtUtc: string;
}

export interface InterventionDto {
  workOrderId: number;
  requestId: number;
  requestTitle: string;
  buildingName: string;
  statusName: string;
  statusCode: WorkOrderStatusCode;
  /** Statuses this order can move to next, from the backend transition matrix. */
  nextStatusCodes: WorkOrderStatusCode[];
  /** True once the order is completed or cancelled, so no further work can be logged. */
  statusIsTerminal: boolean;
  createdAtUtc: string;
  totalMinutes: number;
  logs: WorkLogDto[];
}

export type WorkOrderStatusCode =
  | 'ASSIGNED'
  | 'IN_PROGRESS'
  | 'ON_HOLD'
  | 'COMPLETED'
  | 'CANCELLED';

/** Work order statuses for filters; the codes are the seeded WorkOrderStatus abbreviations. */
export const WORK_ORDER_STATUS_OPTIONS: { code: WorkOrderStatusCode; name: string }[] = [
  { code: 'ASSIGNED', name: 'Assigned' },
  { code: 'IN_PROGRESS', name: 'In progress' },
  { code: 'ON_HOLD', name: 'On hold' },
  { code: 'COMPLETED', name: 'Completed' },
  { code: 'CANCELLED', name: 'Cancelled' }
];

/** Mirrors the backend ListMyInterventionsQuery. */
export interface ListMyInterventionsQuery {
  paging: PageRequest;
  search?: string | null;
  statusCode?: WorkOrderStatusCode | null;
  dateFrom?: Date | null;
  dateTo?: Date | null;
}

export interface ChangeWorkOrderStatusCommand {
  statusCode: WorkOrderStatusCode;
  note?: string | null;
}

export interface AddWorkLogCommand {
  note: string;
  minutesSpent: number;
}
