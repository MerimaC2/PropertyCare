import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { FormBuilder, FormGroup } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { MatDialog } from '@angular/material/dialog';
import { PageEvent } from '@angular/material/paginator';
import { BuildingsApiService } from '../../../api-services/buildings/buildings-api.service';
import { BuildingDto } from '../../../api-services/buildings/buildings-api.models';
import { UnitsApiService } from '../../../api-services/units/units-api.service';
import { UnitDto } from '../../../api-services/units/units-api.models';
import { AssetsApiService } from '../../../api-services/assets/assets-api.service';
import { AssetDto } from '../../../api-services/assets/assets-api.models';
import { AssetTypesApiService } from '../../../api-services/asset-types/asset-types-api.service';
import { AssetTypeDto } from '../../../api-services/asset-types/asset-types-api.models';
import { DEFAULT_PAGE_SIZE } from '../../../core/models/paging/page-request';
import { ToasterService } from '../../../core/services/toaster.service';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { AssetDialogComponent } from './asset-dialog/asset-dialog.component';

/**
 * Admin management of assets: paged list with create/edit/delete and 5 filter parameters
 * (search term, building, unit, asset type, and whether the asset has open requests).
 */
@Component({
  selector: 'app-assets',
  templateUrl: './assets.component.html',
  styleUrls: ['./assets.component.scss'],
  standalone: false
})
export class AssetsComponent implements OnInit {
  readonly displayedColumns = ['name', 'type', 'location', 'openRequests', 'actions'];

  filterForm: FormGroup;
  buildings: BuildingDto[] = [];
  /** Units of the building picked in the filter; empty until a building is picked. */
  filterUnits: UnitDto[] = [];
  assetTypes: AssetTypeDto[] = [];
  items: AssetDto[] = [];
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
    private assetsApi: AssetsApiService,
    private assetTypesApi: AssetTypesApiService,
    private dialog: MatDialog,
    private toaster: ToasterService,
    private cdr: ChangeDetectorRef
  ) {
    this.filterForm = this.formBuilder.group({
      search: [''],
      buildingId: [null],
      unitId: [{ value: null, disabled: true }],
      assetTypeId: [null],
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

    this.assetTypesApi.all().subscribe({
      next: types => {
        this.assetTypes = types;
        this.cdr.markForCheck();
      },
      error: () => this.toaster.error('Failed to load asset types.')
    });

    // The unit filter only makes sense inside one building, so it follows the building filter.
    this.filterForm.controls['buildingId'].valueChanges.subscribe(buildingId =>
      this.onFilterBuildingChange(buildingId)
    );

    this.loadData();
  }

  private onFilterBuildingChange(buildingId: number | null): void {
    const unitControl = this.filterForm.controls['unitId'];
    unitControl.setValue(null);
    this.filterUnits = [];

    if (!buildingId) {
      unitControl.disable();
      this.cdr.markForCheck();
      return;
    }

    this.unitsApi.listByBuilding(buildingId).subscribe({
      next: units => {
        this.filterUnits = units;
        unitControl.enable();
        this.cdr.markForCheck();
      },
      error: () => this.toaster.error('Failed to load units.')
    });
  }

  loadData(): void {
    this.isLoading = true;
    // getRawValue includes the unit filter even while it is disabled (it is null then).
    const filters = this.filterForm.getRawValue();

    this.assetsApi
      .list({
        paging: { page: this.currentPage, pageSize: this.pageSize },
        search: filters.search || null,
        buildingId: filters.buildingId,
        unitId: filters.unitId,
        assetTypeId: filters.assetTypeId,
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
          this.toaster.error(this.errorMessage(err, 'Failed to load assets.'));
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
    const filters = this.filterForm.getRawValue();
    this.dialog
      .open(AssetDialogComponent, {
        // The building and unit picked in the filter are the most likely ones, so the dialog starts with them.
        data: {
          asset: null,
          assetTypes: this.assetTypes,
          buildings: this.buildings,
          buildingId: filters.buildingId,
          unitId: filters.unitId
        },
        width: '440px'
      })
      .afterClosed()
      .subscribe(result => {
        if (!result) {
          return;
        }
        this.isSaving = true;
        this.cdr.markForCheck();
        this.assetsApi
          .create({ unitId: result.unitId, name: result.name, assetTypeId: result.assetTypeId })
          .subscribe({
            next: () => {
              this.isSaving = false;
              this.toaster.success('Asset created.');
              this.loadData();
            },
            error: (err: HttpErrorResponse) => {
              this.isSaving = false;
              this.cdr.markForCheck();
              this.toaster.error(this.errorMessage(err, 'Failed to create asset.'));
            }
          });
      });
  }

  openEdit(asset: AssetDto): void {
    this.dialog
      .open(AssetDialogComponent, {
        data: {
          asset,
          assetTypes: this.assetTypes,
          buildings: this.buildings,
          buildingId: asset.buildingId,
          unitId: asset.unitId
        },
        width: '440px'
      })
      .afterClosed()
      .subscribe(result => {
        if (!result) {
          return;
        }
        this.isSaving = true;
        this.cdr.markForCheck();
        this.assetsApi
          .update(asset.id, { name: result.name, assetTypeId: result.assetTypeId })
          .subscribe({
            next: () => {
              this.isSaving = false;
              this.toaster.success('Asset updated.');
              this.loadData();
            },
            error: (err: HttpErrorResponse) => {
              this.isSaving = false;
              this.cdr.markForCheck();
              this.toaster.error(this.errorMessage(err, 'Failed to update asset.'));
            }
          });
      });
  }

  confirmDelete(asset: AssetDto): void {
    const data: ConfirmDialogData = {
      title: 'Delete asset',
      message: `Delete "${asset.name}"? This cannot be undone.`,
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
        this.assetsApi.delete(asset.id).subscribe({
          next: () => {
            this.isSaving = false;
            this.toaster.success('Asset deleted.');
            this.loadData();
          },
          error: (err: HttpErrorResponse) => {
            this.isSaving = false;
            this.cdr.markForCheck();
            this.toaster.error(this.errorMessage(err, 'Failed to delete asset.'));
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
