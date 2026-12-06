import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { MatDialog } from '@angular/material/dialog';
import { InterventionsApiService } from '../../../api-services/interventions/interventions-api.service';
import {
  InterventionDto,
  WorkOrderStatusCode
} from '../../../api-services/interventions/interventions-api.models';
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

/** Technician's work orders with their logged work, status changes and logging new work. */
@Component({
  selector: 'app-interventions',
  templateUrl: './interventions.component.html',
  styleUrls: ['./interventions.component.scss'],
  standalone: false
})
export class InterventionsComponent implements OnInit {
  items: InterventionDto[] = [];
  isLoading = false;
  /** Work order whose status change is in flight, so its buttons cannot be clicked twice. */
  changingId: number | null = null;

  constructor(
    private api: InterventionsApiService,
    private dialog: MatDialog,
    private toaster: ToasterService,
    private cdr: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.loadData();
  }

  loadData(): void {
    this.isLoading = true;
    this.api.listMine().subscribe({
      next: items => {
        this.items = items;
        this.isLoading = false;
        this.cdr.markForCheck();
      },
      error: () => {
        this.isLoading = false;
        this.cdr.markForCheck();
        this.toaster.error('Failed to load your interventions.');
      }
    });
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
