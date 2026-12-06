import { WorkOrderStatusCode } from '../interventions/interventions-api.models';

/** Mirrors the backend InterventionsReportQuery. Both dates are required, the end date is inclusive. */
export interface InterventionsReportQuery {
  dateFrom: Date;
  dateTo: Date;
  buildingId?: number | null;
  statusCode?: WorkOrderStatusCode | null;
}
