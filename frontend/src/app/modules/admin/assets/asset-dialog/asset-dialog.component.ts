import { ChangeDetectorRef, Component, Inject, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { AssetDto } from '../../../../api-services/assets/assets-api.models';
import { AssetTypeDto } from '../../../../api-services/asset-types/asset-types-api.models';
import { BuildingDto } from '../../../../api-services/buildings/buildings-api.models';
import { UnitDto } from '../../../../api-services/units/units-api.models';
import { UnitsApiService } from '../../../../api-services/units/units-api.service';

export interface AssetDialogData {
  asset: AssetDto | null;
  assetTypes: AssetTypeDto[];
  buildings: BuildingDto[];
  /** Building and unit the dialog starts with (from the list filter, or the edited asset). */
  buildingId: number | null;
  unitId: number | null;
}

export interface AssetDialogResult {
  unitId: number;
  name: string;
  assetTypeId: number;
}

/**
 * Create/edit form for an asset. Building and unit are chosen on create only;
 * when editing they are shown but locked, because the update command does not move an asset.
 */
@Component({
  selector: 'app-asset-dialog',
  templateUrl: './asset-dialog.component.html',
  styleUrls: ['./asset-dialog.component.scss'],
  standalone: false
})
export class AssetDialogComponent implements OnInit {
  form: FormGroup;
  units: UnitDto[] = [];

  constructor(
    public dialogRef: MatDialogRef<AssetDialogComponent, AssetDialogResult>,
    @Inject(MAT_DIALOG_DATA) public data: AssetDialogData,
    formBuilder: FormBuilder,
    private unitsApi: UnitsApiService,
    private cdr: ChangeDetectorRef
  ) {
    const a = data.asset;
    const locked = a !== null;
    this.form = formBuilder.group({
      buildingId: [{ value: data.buildingId, disabled: locked }, Validators.required],
      unitId: [{ value: data.unitId, disabled: locked }, Validators.required],
      name: [a?.name ?? '', [Validators.required, Validators.maxLength(150)]],
      assetTypeId: [a?.assetTypeId ?? null, Validators.required]
    });
  }

  ngOnInit(): void {
    if (this.data.buildingId) {
      this.loadUnits(this.data.buildingId);
    }
    if (!this.isEdit) {
      this.form.controls['buildingId'].valueChanges.subscribe(buildingId => {
        this.form.controls['unitId'].setValue(null);
        this.units = [];
        if (buildingId) {
          this.loadUnits(buildingId);
        }
      });
    }
  }

  get isEdit(): boolean {
    return this.data.asset !== null;
  }

  private loadUnits(buildingId: number): void {
    this.unitsApi.listByBuilding(buildingId).subscribe(units => {
      this.units = units;
      this.cdr.markForCheck();
    });
  }

  onCancel(): void {
    this.dialogRef.close();
  }

  onSubmit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    // getRawValue also returns the locked unit field in edit mode.
    const v = this.form.getRawValue();
    this.dialogRef.close({ unitId: v.unitId, name: v.name, assetTypeId: v.assetTypeId });
  }
}
