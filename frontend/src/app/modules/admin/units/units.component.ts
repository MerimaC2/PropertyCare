import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { FormBuilder, FormGroup } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { MatDialog } from '@angular/material/dialog';
import { PageEvent } from '@angular/material/paginator';
import { BuildingsApiService } from '../../../api-services/buildings/buildings-api.service';
import { BuildingDto } from '../../../api-services/buildings/buildings-api.models';
import { UnitsApiService } from '../../../api-services/units/units-api.service';
import { UnitDto } from '../../../api-services/units/units-api.models';
import { DEFAULT_PAGE_SIZE } from '../../../core/models/paging/page-request';
import { ToasterService } from '../../../core/services/toaster.service';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { UnitDialogComponent } from './unit-dialog/unit-dialog.component';

/**
 * Admin management of units: paged list with create/edit/delete and 5 filter parameters
 * (search term, building, minimum and maximum asset count, and whether the unit has open requests).
 */
@Component({
  selector: 'app-units',
  templateUrl: './units.component.html',
  styleUrls: ['./units.component.scss'],
  standalone: false
})
export class UnitsComponent implements OnInit {
  readonly displayedColumns = ['label', 'building', 'assets', 'openRequests', 'actions'];

  filterForm: FormGroup;
  buildings: BuildingDto[] = [];
  items: UnitDto[] = [];
  isLoading = false;
  // True while a create, update or delete call is running; the buttons are disabled until it ends.
  isSaving = false;

  totalItems = 0;
  pageSize = DEFAULT_PAGE_SIZE;
  currentPage = 1;

  constructor(
    private formBuilder: FormBuilder,
    private buildingsApi: BuildingsApiService,
    private unitsApi: UnitsApiService,
    private dialog: MatDialog,
    private toaster: ToasterService,
    private cdr: ChangeDetectorRef
  ) {
    this.filterForm = this.formBuilder.group({
      search: [''],
      buildingId: [null],
      minAssetCount: [null],
      maxAssetCount: [null],
      hasOpenRequests: [null]
    });
  }

  ngOnInit(): void {
    this.buildingsApi.list({ paging: { page: 1, pageSize: 100 } }).subscribe({
      next: result => {
        this.buildings = result.items;
        this.cdr.markForCheck();
      },
      error: () => this.toaster.error('Failed to load buildings.')
    });
    this.loadData();
  }

  loadData(): void {
    this.isLoading = true;
    const filters = this.filterForm.value;

    this.unitsApi
      .list({
        paging: { page: this.currentPage, pageSize: this.pageSize },
        search: filters.search || null,
        buildingId: filters.buildingId,
        minAssetCount: filters.minAssetCount,
        maxAssetCount: filters.maxAssetCount,
        hasOpenRequests: filters.hasOpenRequests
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
          this.toaster.error(this.errorMessage(err, 'Failed to load units.'));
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

  openCreate(): void {
    this.dialog
      .open(UnitDialogComponent, {
        // The building picked in the filter is the most likely one, so the dialog starts with it.
        data: { unit: null, buildings: this.buildings, buildingId: this.filterForm.value.buildingId },
        width: '420px'
      })
      .afterClosed()
      .subscribe(result => {
        if (!result) {
          return;
        }
        this.isSaving = true;
        this.cdr.markForCheck();
        this.unitsApi.create({ buildingId: result.buildingId, label: result.label }).subscribe({
          next: () => {
            this.isSaving = false;
            this.toaster.success('Unit created.');
            this.loadData();
          },
          error: (err: HttpErrorResponse) => {
            this.isSaving = false;
            this.cdr.markForCheck();
            this.toaster.error(this.errorMessage(err, 'Failed to create unit.'));
          }
        });
      });
  }

  openEdit(unit: UnitDto): void {
    this.dialog
      .open(UnitDialogComponent, {
        data: { unit, buildings: this.buildings, buildingId: unit.buildingId },
        width: '420px'
      })
      .afterClosed()
      .subscribe(result => {
        if (!result) {
          return;
        }
        this.isSaving = true;
        this.cdr.markForCheck();
        this.unitsApi.update(unit.id, { label: result.label }).subscribe({
          next: () => {
            this.isSaving = false;
            this.toaster.success('Unit updated.');
            this.loadData();
          },
          error: (err: HttpErrorResponse) => {
            this.isSaving = false;
            this.cdr.markForCheck();
            this.toaster.error(this.errorMessage(err, 'Failed to update unit.'));
          }
        });
      });
  }

  confirmDelete(unit: UnitDto): void {
    const data: ConfirmDialogData = {
      title: 'Delete unit',
      message: `Delete "${unit.label}"? This cannot be undone.`,
      confirmLabel: 'Delete',
      cancelLabel: 'Cancel'
    };
    this.dialog
      .open(ConfirmDialogComponent, { data, width: '400px' })
      .afterClosed()
      .subscribe(confirmed => {
        if (!confirmed) {
          return;
        }
        this.isSaving = true;
        this.cdr.markForCheck();
        this.unitsApi.delete(unit.id).subscribe({
          next: () => {
            this.isSaving = false;
            this.toaster.success('Unit deleted.');
            this.loadData();
          },
          error: (err: HttpErrorResponse) => {
            this.isSaving = false;
            this.cdr.markForCheck();
            this.toaster.error(this.errorMessage(err, 'Failed to delete unit.'));
          }
        });
      });
  }

  private errorMessage(err: HttpErrorResponse, fallback: string): string {
    const fieldErrors = err.error?.errors as { field: string; message: string }[] | undefined;
    if (fieldErrors?.length) {
      return fieldErrors.map(e => e.message).join(' ');
    }
    return err.error?.message ?? fallback;
  }
}
