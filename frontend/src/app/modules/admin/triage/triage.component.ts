import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { FormBuilder, FormGroup } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { PageEvent } from '@angular/material/paginator';
import { Sort } from '@angular/material/sort';
import { HttpErrorResponse } from '@angular/common/http';
import { finalize } from 'rxjs';
import { LookupsApiService } from '../../../api-services/lookups/lookups-api.service';
import { TriageLookupsDto } from '../../../api-services/lookups/lookups-api.models';
import { MaintenanceRequestsApiService } from '../../../api-services/maintenance-requests/maintenance-requests-api.service';
import {
  ExportFormat,
  TriageRequestDto,
  TriageRequestFilters
} from '../../../api-services/maintenance-requests/maintenance-requests-api.models';
import { WorkOrdersApiService } from '../../../api-services/work-orders/work-orders-api.service';
import { DEFAULT_PAGE_SIZE } from '../../../core/models/paging/page-request';
import { ToasterService } from '../../../core/services/toaster.service';
import { FileDownloadService } from '../../../core/services/file-download.service';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { AssignDialogComponent, AssignDialogResult } from './assign-dialog/assign-dialog.component';

/**
 * Admin triage screen: filterable, sortable, paged list of all
 * maintenance requests with a one-click "assign technician" action.
 */
@Component({
  selector: 'app-triage',
  templateUrl: './triage.component.html',
  styleUrls: ['./triage.component.scss'],
  standalone: false
})
export class TriageComponent implements OnInit {
  readonly displayedColumns = [
    'title', 'building', 'priority', 'status', 'createdBy', 'assignedTo', 'createdAtUtc', 'actions'
  ];

  filterForm: FormGroup;
  lookups: TriageLookupsDto | null = null;

  items: TriageRequestDto[] = [];
  isLoading = false;
  // Id of the request whose assignment is being saved; all Assign buttons stay disabled until it ends.
  assigningId: number | null = null;
  totalItems = 0;
  pageSize = DEFAULT_PAGE_SIZE;
  currentPage = 1;

  // Backend column sorting state
  sortBy: string | null = null;
  sortDesc = true;

  /** Format being exported right now; both export options stay disabled until it ends. */
  exportingFormat: ExportFormat | null = null;

  constructor(
    private formBuilder: FormBuilder,
    private requestsApi: MaintenanceRequestsApiService,
    private workOrdersApi: WorkOrdersApiService,
    private lookupsApi: LookupsApiService,
    private toaster: ToasterService,
    private dialog: MatDialog,
    private downloads: FileDownloadService,
    private cdr: ChangeDetectorRef
  ) {
    this.filterForm = this.formBuilder.group({
      search: [''],
      statusId: [null],
      priorityId: [null],
      buildingId: [null],
      dateFrom: [null],
      dateTo: [null]
    });
  }

  ngOnInit(): void {
    this.lookupsApi.getTriageLookups().subscribe({
      next: lookups => {
        this.lookups = lookups;
        this.cdr.markForCheck();
      },
      error: () => this.toaster.error('Failed to load filter options.')
    });
    this.loadData();
  }

  loadData(): void {
    this.isLoading = true;

    this.requestsApi
      .listForTriage({
        paging: { page: this.currentPage, pageSize: this.pageSize },
        ...this.currentFilters()
      })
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
          this.toaster.error('Failed to load requests.');
        }
      });
  }

  onApplyFilters(): void {
    this.currentPage = 1;
    this.loadData();
  }

  onResetFilters(): void {
    this.filterForm.reset({ search: '' });
    this.currentPage = 1;
    this.loadData();
  }

  onPageChange(event: PageEvent): void {
    this.currentPage = event.pageIndex + 1;
    this.pageSize = event.pageSize;
    this.loadData();
  }

  /** The filters and sorting the list uses, so an export contains exactly the rows on the screen. */
  private currentFilters(): TriageRequestFilters {
    const filters = this.filterForm.value;
    return {
      search: filters.search,
      statusId: filters.statusId,
      priorityId: filters.priorityId,
      buildingId: filters.buildingId,
      dateFrom: filters.dateFrom,
      dateTo: filters.dateTo,
      sortBy: this.sortBy,
      sortDesc: this.sortDesc
    };
  }

  /** Every row matching the filters (not only this page) as CSV or Excel. */
  export(format: ExportFormat): void {
    if (this.exportingFormat !== null) return;

    this.exportingFormat = format;
    this.cdr.markForCheck();

    this.downloads
      .save(this.requestsApi.exportTriage(this.currentFilters(), format), `triage.${format}`)
      .pipe(
        finalize(() => {
          this.exportingFormat = null;
          this.cdr.markForCheck();
        })
      )
      .subscribe({ error: () => {} }); // the download service already showed the message
  }

  /** MatSort event mapped to backend sorting parameters. */
  onSortChange(sort: Sort): void {
    if (!sort.direction) {
      this.sortBy = null;
      this.sortDesc = true;
    } else {
      this.sortBy = sort.active;
      this.sortDesc = sort.direction === 'desc';
    }
    this.currentPage = 1;
    this.loadData();
  }

  canAssign(item: TriageRequestDto): boolean {
    return !item.statusIsTerminal && !item.assignedToName && this.assigningId === null;
  }

  assignTooltip(item: TriageRequestDto): string {
    if (this.assigningId !== null) {
      return 'Saving the assignment…';
    }
    return this.canAssign(item) ? 'Assign a technician' : 'Already assigned or closed';
  }

  onAssign(item: TriageRequestDto): void {
    if (!this.lookups || this.assigningId !== null) {
      return;
    }

    const assignDialogRef = this.dialog.open<AssignDialogComponent, unknown, AssignDialogResult>(
      AssignDialogComponent,
      { width: '420px', data: { request: item, technicians: this.lookups.technicians } }
    );

    assignDialogRef.afterClosed().subscribe(result => {
      if (!result) {
        return;
      }

      // Assigning is confirmed explicitly because it changes the request status.
      const confirmRef = this.dialog.open<ConfirmDialogComponent, ConfirmDialogData, boolean>(
        ConfirmDialogComponent,
        {
          data: {
            title: 'Assign technician',
            message: `Assign "${item.title}" to ${result.technicianName}?`,
            confirmLabel: 'Assign'
          }
        }
      );

      confirmRef.afterClosed().subscribe(confirmed => {
        if (confirmed && this.assigningId === null) {
          this.assign(item, result);
        }
      });
    });
  }

  private assign(item: TriageRequestDto, result: AssignDialogResult): void {
    this.assigningId = item.id;
    this.cdr.markForCheck();
    this.workOrdersApi
      .assign({
        requestId: item.id,
        assignedToUserId: result.technicianId,
        note: result.note
      })
      .subscribe({
        next: () => {
          this.assigningId = null;
          this.toaster.success(`Request assigned to ${result.technicianName}.`);
          this.loadData();
        },
        error: (error: HttpErrorResponse) => {
          this.assigningId = null;
          this.cdr.markForCheck();
          this.toaster.error(error.error?.message ?? 'Failed to assign the request.');
        }
      });
  }

  statusClass(statusAbrv: string): string {
    return `status-chip status-${statusAbrv.toLowerCase()}`;
  }

  priorityClass(priorityAbrv: string): string {
    return `priority-chip priority-${priorityAbrv.toLowerCase()}`;
  }
}
