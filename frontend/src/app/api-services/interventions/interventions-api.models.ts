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

export interface ChangeWorkOrderStatusCommand {
  statusCode: WorkOrderStatusCode;
  note?: string | null;
}

export interface AddWorkLogCommand {
  note: string;
  minutesSpent: number;
}
