import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { FormBuilder, FormGroup } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { MatDialog } from '@angular/material/dialog';
import { PageEvent } from '@angular/material/paginator';
import { AssetTypesApiService } from '../../../api-services/asset-types/asset-types-api.service';
import { AssetTypeDto } from '../../../api-services/asset-types/asset-types-api.models';
import { DEFAULT_PAGE_SIZE } from '../../../core/models/paging/page-request';
import { ToasterService } from '../../../core/services/toaster.service';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { AssetTypeDialogComponent } from './asset-type-dialog/asset-type-dialog.component';

/**
 * Admin management of asset types: paged list with create/edit/delete, filtered by
 * search term, default SLA range and whether any asset uses the type.
 */
@Component({
  selector: 'app-asset-types',
  templateUrl: './asset-types.component.html',
  styleUrls: ['./asset-types.component.scss'],
  standalone: false
})
export class AssetTypesComponent implements OnInit {
  readonly displayedColumns = ['name', 'sla', 'assets', 'actions'];

  filterForm: FormGroup;
  items: AssetTypeDto[] = [];
  isLoading = false;
  isSaving = false;

  totalItems = 0;
  pageSize = DEFAULT_PAGE_SIZE;
  currentPage = 1;

  constructor(
    private formBuilder: FormBuilder,
    private assetTypesApi: AssetTypesApiService,
    private dialog: MatDialog,
    private toaster: ToasterService,
    private cdr: ChangeDetectorRef
  ) {
    this.filterForm = this.formBuilder.group({
      search: [''],
      minSlaHours: [null],
      maxSlaHours: [null],
      inUse: [null]
    });
  }

  ngOnInit(): void {
    this.loadData();
  }

  loadData(): void {
    this.isLoading = true;
    const filters = this.filterForm.value;

    this.assetTypesApi
      .list({
        paging: { page: this.currentPage, pageSize: this.pageSize },
        search: filters.search || null,
        minSlaHours: filters.minSlaHours,
        maxSlaHours: filters.maxSlaHours,
        inUse: filters.inUse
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
          this.toaster.error(this.errorMessage(err, 'Failed to load asset types.'));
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
      .open(AssetTypeDialogComponent, { data: { assetType: null }, width: '420px' })
      .afterClosed()
      .subscribe(command => {
        if (!command) {
          return;
        }
        this.isSaving = true;
        this.cdr.markForCheck();
        this.assetTypesApi.create(command).subscribe({
          next: () => {
            this.isSaving = false;
            this.toaster.success('Asset type created.');
            this.loadData();
          },
          error: (err: HttpErrorResponse) => {
            this.isSaving = false;
            this.cdr.markForCheck();
            this.toaster.error(this.errorMessage(err, 'Failed to create asset type.'));
          }
        });
      });
  }

  openEdit(assetType: AssetTypeDto): void {
    this.dialog
      .open(AssetTypeDialogComponent, { data: { assetType }, width: '420px' })
      .afterClosed()
      .subscribe(command => {
        if (!command) {
          return;
        }
        this.isSaving = true;
        this.cdr.markForCheck();
        this.assetTypesApi.update(assetType.id, command).subscribe({
          next: () => {
            this.isSaving = false;
            this.toaster.success('Asset type updated.');
            this.loadData();
          },
          error: (err: HttpErrorResponse) => {
            this.isSaving = false;
            this.cdr.markForCheck();
            this.toaster.error(this.errorMessage(err, 'Failed to update asset type.'));
          }
        });
      });
  }

  confirmDelete(assetType: AssetTypeDto): void {
    const data: ConfirmDialogData = {
      title: 'Delete asset type',
      message: `Delete "${assetType.name}"? This cannot be undone.`,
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
        this.assetTypesApi.delete(assetType.id).subscribe({
          next: () => {
            this.isSaving = false;
            this.toaster.success('Asset type deleted.');
            this.loadData();
          },
          error: (err: HttpErrorResponse) => {
            this.isSaving = false;
            this.cdr.markForCheck();
            this.toaster.error(this.errorMessage(err, 'Failed to delete asset type.'));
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
