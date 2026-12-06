import { PageRequest } from '../../core/models/paging/page-request';
import { LookupItemDto } from '../lookups/lookups-api.models';

export type AuditEntityType = 'MaintenanceRequest' | 'WorkOrder';
export type AuditAction = 'Created' | 'Updated' | 'Deleted';

export const AUDIT_ENTITY_TYPE_OPTIONS: { value: AuditEntityType; label: string }[] = [
  { value: 'MaintenanceRequest', label: 'Request' },
  { value: 'WorkOrder', label: 'Work order' }
];

export const AUDIT_ACTION_OPTIONS: AuditAction[] = ['Created', 'Updated', 'Deleted'];

/** One changed field; values are already readable names. `from` is null on create. */
export interface AuditChange {
  field: string;
  from: string | null;
  to: string | null;
}

export interface AuditLogEntryDto {
  id: number;
  createdAtUtc: string;
  /** Null when no signed-in user made the change (seeding, system work). */
  userName: string | null;
  entityType: AuditEntityType;
  entityId: number;
  action: AuditAction;
  requestId: number | null;
  requestTitle: string | null;
  changes: AuditChange[];
}

export interface AuditLogFilters {
  entityType?: AuditEntityType | null;
  action?: AuditAction | null;
  userId?: number | null;
  requestId?: number | null;
  dateFrom?: Date | null;
  dateTo?: Date | null;
}

export interface ListAuditLogQuery extends AuditLogFilters {
  paging: PageRequest;
}

export interface AuditLogLookupsDto {
  users: LookupItemDto[];
}
