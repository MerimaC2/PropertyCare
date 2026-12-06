import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { PageEvent } from '@angular/material/paginator';
import { AuditLogApiService } from '../../../api-services/audit-log/audit-log-api.service';
import {
  AUDIT_ACTION_OPTIONS,
  AUDIT_ENTITY_TYPE_OPTIONS,
  AuditAction,
  AuditChange,
  AuditEntityType,
  AuditLogEntryDto,
  AuditLogFilters
} from '../../../api-services/audit-log/audit-log-api.models';
import { LookupItemDto } from '../../../api-services/lookups/lookups-api.models';
import { DEFAULT_PAGE_SIZE } from '../../../core/models/paging/page-request';
import { ToasterService } from '../../../core/services/toaster.service';

/**
 * Admin audit log: who changed what and when on requests and work orders, newest first.
 * Opened with ?requestId=12 (from the request details page) it starts filtered to that request.
 */
@Component({
  selector: 'app-audit-log',
  templateUrl: './audit-log.component.html',
  styleUrls: ['./audit-log.component.scss'],
  standalone: false
})
export class AuditLogComponent implements OnInit {
  readonly displayedColumns = ['createdAtUtc', 'user', 'record', 'action', 'changes'];
  readonly entityTypeOptions = AUDIT_ENTITY_TYPE_OPTIONS;
  readonly actionOptions = AUDIT_ACTION_OPTIONS;

  filterForm: FormGroup;
  users: LookupItemDto[] = [];

  items: AuditLogEntryDto[] = [];
  isLoading = false;
  totalItems = 0;
  pageSize = DEFAULT_PAGE_SIZE;
  currentPage = 1;

  constructor(
    private formBuilder: FormBuilder,
    private auditLogApi: AuditLogApiService,
    private route: ActivatedRoute,
    private toaster: ToasterService,
    private cdr: ChangeDetectorRef
  ) {
    this.filterForm = this.formBuilder.group({
      entityType: [null],
      action: [null],
      userId: [null],
      requestId: [null, [Validators.min(1)]],
      dateFrom: [null],
      dateTo: [null]
    });
  }

  ngOnInit(): void {
    const requestId = Number(this.route.snapshot.queryParamMap.get('requestId'));
    if (requestId > 0) {
      this.filterForm.patchValue({ requestId });
    }

    this.auditLogApi.getLookups().subscribe({
      next: lookups => {
        this.users = lookups.users;
        this.cdr.markForCheck();
      },
      error: () => this.toaster.error('Failed to load filter options.')
    });
    this.loadData();
  }

  loadData(): void {
    this.isLoading = true;

    this.auditLogApi
      .list({ paging: { page: this.currentPage, pageSize: this.pageSize }, ...this.currentFilters() })
      .subscribe({
        next: result => {
          this.items = result.items;
          this.totalItems = result.totalItems;
          this.currentPage = result.currentPage;
          this.pageSize = result.pageSize;
          this.isLoading = false;
          this.cdr.markForCheck();
        },
        error: () => {
          this.isLoading = false;
          this.cdr.markForCheck();
          this.toaster.error('Failed to load the audit log.');
        }
      });
  }

  onApplyFilters(): void {
    if (this.filterForm.invalid) {
      this.filterForm.markAllAsTouched();
      return;
    }
    this.currentPage = 1;
    this.loadData();
  }

  onResetFilters(): void {
    this.filterForm.reset();
    this.currentPage = 1;
    this.loadData();
  }

  onPageChange(event: PageEvent): void {
    this.currentPage = event.pageIndex + 1;
    this.pageSize = event.pageSize;
    this.loadData();
  }

  entityTypeLabel(type: AuditEntityType): string {
    return this.entityTypeOptions.find(o => o.value === type)?.label ?? type;
  }

  actionClass(action: AuditAction): string {
    return `action-chip action-${action.toLowerCase()}`;
  }

  /** On create there is no old value, so only the new one is shown. */
  isCreate(change: AuditChange): boolean {
    return change.from === null;
  }

  private currentFilters(): AuditLogFilters {
    const filters = this.filterForm.value;
    return {
      entityType: filters.entityType,
      action: filters.action,
      userId: filters.userId,
      requestId: filters.requestId,
      dateFrom: filters.dateFrom,
      dateTo: filters.dateTo
    };
  }
}
