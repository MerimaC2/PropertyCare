import { Injectable } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { MatDialog } from '@angular/material/dialog';
import { Observable, catchError, filter, map, of, switchMap } from 'rxjs';
import { InterventionsApiService } from '../../../api-services/interventions/interventions-api.service';
import { AddWorkLogCommand } from '../../../api-services/interventions/interventions-api.models';
import { ToasterService } from '../../../core/services/toaster.service';
import { WorkLogDialogComponent, WorkLogDialogData } from './work-log-dialog.component';

/**
 * "Add work log" in one place, for the interventions list, the board and the request details:
 * opens the form, saves the entry and shows the toast.
 */
@Injectable({ providedIn: 'root' })
export class WorkLogService {
  constructor(
    private dialog: MatDialog,
    private api: InterventionsApiService,
    private toaster: ToasterService
  ) {}

  /** Emits once when the entry is saved; completes without a value when cancelled or refused. */
  add(workOrderId: number, requestTitle: string): Observable<void> {
    const data: WorkLogDialogData = { requestTitle };

    return this.dialog
      .open<WorkLogDialogComponent, WorkLogDialogData, AddWorkLogCommand>(WorkLogDialogComponent, {
        data,
        width: '440px'
      })
      .afterClosed()
      .pipe(
        filter((command): command is AddWorkLogCommand => !!command),
        switchMap(command => this.api.addLog(workOrderId, command)),
        map(() => {
          this.toaster.success('Work logged.');
        }),
        catchError((err: HttpErrorResponse) => {
          this.toaster.error(err.error?.message ?? 'Failed to log work.');
          return of();
        })
      );
  }
}
