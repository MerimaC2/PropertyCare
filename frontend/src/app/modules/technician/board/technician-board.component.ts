import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { forkJoin } from 'rxjs';
import { MatDialog } from '@angular/material/dialog';
import { CdkDrag, CdkDragDrop, CdkDropList, transferArrayItem } from '@angular/cdk/drag-drop';
import { InterventionsApiService } from '../../../api-services/interventions/interventions-api.service';
import {
  InterventionDto,
  WORK_ORDER_STATUS_OPTIONS,
  WorkOrderStatusCode
} from '../../../api-services/interventions/interventions-api.models';
import { ToasterService } from '../../../core/services/toaster.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { STATUS_ACTIONS, statusActionLabel, statusConfirmData } from '../work-order-actions';
import { WorkLogService } from '../../../shared/components/work-log-dialog/work-log.service';

interface BoardColumn {
  code: WorkOrderStatusCode;
  name: string;
  icon: string;
  items: InterventionDto[];
  /** All orders in this status; for the closed columns only the latest are loaded. */
  total: number;
}

const COLUMN_ICONS: Record<WorkOrderStatusCode, string> = {
  ASSIGNED: 'assignment_ind',
  IN_PROGRESS: 'construction',
  ON_HOLD: 'pause_circle',
  COMPLETED: 'task_alt',
  CANCELLED: 'block'
};

/** Open columns load everything (up to the API's page limit); closed ones only the latest. */
const OPEN_PAGE_SIZE = 100;
const CLOSED_PAGE_SIZE = 10;

/**
 * The technician's work orders as a board with one column per status.
 * A card is dragged to the next status; only the moves the backend allows are accepted,
 * and the same moves are offered in each card's menu for touch and keyboard users.
 */
@Component({
  selector: 'app-technician-board',
  templateUrl: './technician-board.component.html',
  styleUrls: ['./technician-board.component.scss'],
  standalone: false
})
export class TechnicianBoardComponent implements OnInit {
  columns: BoardColumn[] = WORK_ORDER_STATUS_OPTIONS.map(s => ({
    code: s.code,
    name: s.name,
    icon: COLUMN_ICONS[s.code],
    items: [],
    total: 0
  }));

  isLoading = false;

  /** The card being dragged, so the columns it may go to can be highlighted. */
  dragging: InterventionDto | null = null;

  /** Work order whose status change is in flight; it can't be moved again until it's done. */
  changingId: number | null = null;

  constructor(
    private api: InterventionsApiService,
    private dialog: MatDialog,
    private toaster: ToasterService,
    private workLogs: WorkLogService,
    private cdr: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.loadData();
  }

  /** One request per column, so finished orders can never push active ones off the board. */
  loadData(): void {
    this.isLoading = true;
    this.cdr.markForCheck();

    forkJoin(
      this.columns.map(column =>
        this.api.listMine({
          paging: { page: 1, pageSize: this.isClosed(column.code) ? CLOSED_PAGE_SIZE : OPEN_PAGE_SIZE },
          statusCode: column.code
        })
      )
    ).subscribe({
      next: results => {
        results.forEach((result, i) => {
          this.columns[i].items = result.items;
          this.columns[i].total = result.totalItems;
        });
        this.isLoading = false;
        this.cdr.markForCheck();
      },
      error: () => {
        this.isLoading = false;
        this.cdr.markForCheck();
        this.toaster.error('Failed to load your work orders.');
      }
    });
  }

  get isEmpty(): boolean {
    return this.columns.every(c => c.total === 0);
  }

  isClosed(code: WorkOrderStatusCode): boolean {
    return code === 'COMPLETED' || code === 'CANCELLED';
  }

  /** CDK asks this before a card may enter a column: only the allowed next statuses. */
  canEnter = (drag: CdkDrag<InterventionDto>, drop: CdkDropList<BoardColumn>): boolean =>
    drag.data.nextStatusCodes.includes(drop.data.code);

  /** Highlight for the columns while a card is dragged: allowed, blocked, or its own. */
  columnState(column: BoardColumn): string {
    if (!this.dragging) return '';
    if (column.code === this.dragging.statusCode) return 'source';
    return this.dragging.nextStatusCodes.includes(column.code) ? 'allowed' : 'blocked';
  }

  onDragStarted(item: InterventionDto): void {
    this.dragging = item;
    this.cdr.markForCheck();
  }

  onDragEnded(): void {
    this.dragging = null;
    this.cdr.markForCheck();
  }

  onDrop(event: BoardDrop): void {
    // Order inside a column isn't stored, so a drop in the same column changes nothing.
    if (event.previousContainer === event.container) return;

    const item = event.item.data;
    const from = event.previousContainer.data;
    const to = event.container.data;

    // Move the card right away so it doesn't jump back while the dialog is open.
    transferArrayItem(from.items, to.items, event.previousIndex, event.currentIndex);
    from.total--;
    to.total++;
    this.cdr.markForCheck();

    this.confirmAndSave(item, to.code, () => {
      const index = to.items.indexOf(item);
      if (index >= 0) transferArrayItem(to.items, from.items, index, event.previousIndex);
      from.total++;
      to.total--;
      this.cdr.markForCheck();
    });
  }

  /** The same move from the card's menu, for touch screens and keyboards. */
  moveTo(item: InterventionDto, code: WorkOrderStatusCode): void {
    this.confirmAndSave(item, code, () => {});
  }

  /** Log work without leaving the board; the card's time updates after the reload. */
  addLog(item: InterventionDto): void {
    this.workLogs.add(item.workOrderId, item.requestTitle).subscribe(() => this.loadData());
  }

  private confirmAndSave(item: InterventionDto, code: WorkOrderStatusCode, undo: () => void): void {
    this.dialog
      .open(ConfirmDialogComponent, {
        data: statusConfirmData(item.statusCode, code, item.requestTitle),
        width: '400px'
      })
      .afterClosed()
      .subscribe(confirmed => {
        if (!confirmed) {
          undo();
          return;
        }

        this.changingId = item.workOrderId;
        this.cdr.markForCheck();

        this.api.changeStatus(item.workOrderId, { statusCode: code }).subscribe({
          next: () => {
            this.changingId = null;
            this.toaster.success(`"${item.requestTitle}" moved to ${this.columnName(code)}.`);
            // Reload so the card gets its new allowed moves from the backend.
            this.loadData();
          },
          error: (err: HttpErrorResponse) => {
            this.changingId = null;
            undo();
            this.toaster.error(err.error?.message ?? 'Failed to update the status.');
            // The order may have changed elsewhere (e.g. on another device), so show its real state.
            this.loadData();
          }
        });
      });
  }

  actionLabel(item: InterventionDto, code: WorkOrderStatusCode): string {
    return statusActionLabel(item.statusCode, code);
  }

  actionIcon(code: WorkOrderStatusCode): string {
    return STATUS_ACTIONS[code].icon;
  }

  columnName(code: WorkOrderStatusCode): string {
    return this.columns.find(c => c.code === code)?.name ?? code;
  }

  /** "1 h 30 min" reads better than "90 min" on a small card. */
  formatMinutes(minutes: number): string {
    if (minutes < 60) return `${minutes} min`;
    const h = Math.floor(minutes / 60);
    const m = minutes % 60;
    return m ? `${h} h ${m} min` : `${h} h`;
  }
}

type BoardDrop = CdkDragDrop<BoardColumn, BoardColumn, InterventionDto>;
