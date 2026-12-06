import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { FormBuilder, FormGroup } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { finalize } from 'rxjs';
import { MatDialog } from '@angular/material/dialog';
import { PageEvent } from '@angular/material/paginator';
import { InterventionsApiService } from '../../../api-services/interventions/interventions-api.service';
import {
  InterventionDto,
  WORK_ORDER_STATUS_OPTIONS,
  WorkOrderStatusCode
} from '../../../api-services/interventions/interventions-api.models';
import { ReportsApiService } from '../../../api-services/reports/reports-api.service';
import { FileDownloadService } from '../../../core/services/file-download.service';
import { DEFAULT_PAGE_SIZE } from '../../../core/models/paging/page-request';
import { ToasterService } from '../../../core/services/toaster.service';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { WorkLogDialogComponent } from './work-log-dialog/work-log-dialog.component';

interface StatusAction {
  label: string;
  icon: string;
  confirm: string;
}

/** Button text and confirmation text for each target status. */
const STATUS_ACTIONS: Record<WorkOrderStatusCode, StatusAction> = {
  ASSIGNED: { label: 'Assign', icon: 'assignment_ind', confirm: 'assign' },
  IN_PROGRESS: { label: 'Start', icon: 'play_arrow', confirm: 'start working on' },
  ON_HOLD: { label: 'Pause', icon: 'pause', confirm: 'put on hold' },
  COMPLETED: { label: 'Complete', icon: 'task_alt', confirm: 'mark as completed' },
  CANCELLED: { label: 'Cancel order', icon: 'block', confirm: 'cancel' }
};

/**
 * Technician's work orders with their logged work, status changes and logging new work.
 * Paged, and filtered by search term, status and the date range the order was created in.
 */
@Component({
  selector: 'app-interventions',
  templateUrl: './interventions.component.html',
  styleUrls: ['./interventions.component.scss'],
  standalone: false
})
export class InterventionsComponent implements OnInit {
  readonly statusOptions = WORK_ORDER_STATUS_OPTIONS;

  filterForm: FormGroup;
  items: InterventionDto[] = [];
  isLoading = false;

  totalItems = 0;
  // Cards are taller than table rows, so a page holds fewer of them.
  pageSize = 5;
  currentPage = 1;

  /** Work order whose status change is in flight, so its buttons cannot be clicked twice. */
  changingId: number | null = null;

  /** Work order whose PDF is being created. */
  downloadingId: number | null = null;

  constructor(
    private formBuilder: FormBuilder,
    private api: InterventionsApiService,
    private dialog: MatDialog,
    private toaster: ToasterService,
    private reportsApi: ReportsApiService,
    private downloads: FileDownloadService,
    private cdr: ChangeDetectorRef
  ) {
    this.filterForm = this.formBuilder.group({
      search: [''],
      statusCode: [null],
      dateFrom: [null],
      dateTo: [null]
    });
  }

  ngOnInit(): void {
    this.loadData();
  }

  loadData(): void {
    this.isLoading = true;
    const filters = this.filterForm.value;

    this.api
      .listMine({
        paging: { page: this.currentPage, pageSize: this.pageSize },
        search: filters.search || null,
        statusCode: filters.statusCode,
        dateFrom: filters.dateFrom,
        dateTo: filters.dateTo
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
        error: (err: HttpErrorResponse) => {
          this.isLoading = false;
          this.cdr.markForCheck();
          const fieldErrors = err.error?.errors as { message: string }[] | undefined;
          this.toaster.error(
            fieldErrors?.length
              ? fieldErrors.map(e => e.message).join(' ')
              : 'Failed to load your interventions.'
          );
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

  /** True when any filter is set, so the empty state can say "no match" instead of "no work orders". */
  get hasFilters(): boolean {
    const f = this.filterForm.value;
    return !!(f.search || f.statusCode || f.dateFrom || f.dateTo);
  }

  downloadPdf(item: InterventionDto): void {
    if (this.downloadingId !== null) return;

    this.downloadingId = item.workOrderId;
    this.cdr.markForCheck();

    this.downloads
      .save(this.reportsApi.workOrder(item.workOrderId), `work-order-${item.workOrderId}.pdf`)
      .pipe(
        finalize(() => {
          this.downloadingId = null;
          this.cdr.markForCheck();
        })
      )
      .subscribe({ error: () => {} }); // the download service already showed the message
  }

  action(code: WorkOrderStatusCode): StatusAction {
    return STATUS_ACTIONS[code];
  }

  actionLabel(item: InterventionDto, code: WorkOrderStatusCode): string {
    // Going back to IN_PROGRESS from ON_HOLD reads better as "Resume".
    return code === 'IN_PROGRESS' && item.statusCode === 'ON_HOLD'
      ? 'Resume'
      : STATUS_ACTIONS[code].label;
  }

  changeStatus(item: InterventionDto, code: WorkOrderStatusCode): void {
    const label = this.actionLabel(item, code);
    const data: ConfirmDialogData = {
      title: `${label} work order`,
      message:
        code === 'IN_PROGRESS' && item.statusCode === 'ON_HOLD'
          ? `Resume work on "${item.requestTitle}"?`
          : `Do you want to ${STATUS_ACTIONS[code].confirm} "${item.requestTitle}"?`,
      confirmLabel: label,
      cancelLabel: 'Back'
    };
    this.dialog
      .open(ConfirmDialogComponent, { data, width: '400px' })
      .afterClosed()
      .subscribe(confirmed => {
        if (!confirmed) {
          return;
        }
        this.changingId = item.workOrderId;
        this.cdr.markForCheck();
        this.api.changeStatus(item.workOrderId, { statusCode: code }).subscribe({
          next: () => {
            this.changingId = null;
            this.toaster.success('Status updated.');
            this.loadData();
          },
          error: (err: HttpErrorResponse) => {
            this.changingId = null;
            this.cdr.markForCheck();
            this.toaster.error(err.error?.message ?? 'Failed to update the status.');
          }
        });
      });
  }

  addLog(item: InterventionDto): void {
    this.dialog
      .open(WorkLogDialogComponent, {
        data: { requestTitle: item.requestTitle },
        width: '440px'
      })
      .afterClosed()
      .subscribe(command => {
        if (!command) {
          return;
        }
        this.api.addLog(item.workOrderId, command).subscribe({
          next: () => {
            this.toaster.success('Work logged.');
            this.loadData();
          },
          error: (err: HttpErrorResponse) =>
            this.toaster.error(err.error?.message ?? 'Failed to log work.')
        });
      });
  }
}
