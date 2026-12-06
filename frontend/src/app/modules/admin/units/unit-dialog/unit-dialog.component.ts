import { Component, Inject } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { BuildingDto } from '../../../../api-services/buildings/buildings-api.models';
import { UnitDto } from '../../../../api-services/units/units-api.models';

export interface UnitDialogData {
  unit: UnitDto | null;
  buildings: BuildingDto[];
  /** Building the dialog starts with (the one picked in the list filter, if any). */
  buildingId: number | null;
}

export interface UnitDialogResult {
  buildingId: number;
  label: string;
}

/** Create/edit form for a unit. The building is chosen on create only; a unit does not move. */
@Component({
  selector: 'app-unit-dialog',
  templateUrl: './unit-dialog.component.html',
  styleUrls: ['./unit-dialog.component.scss'],
  standalone: false
})
export class UnitDialogComponent {
  form: FormGroup;

  constructor(
    public dialogRef: MatDialogRef<UnitDialogComponent, UnitDialogResult>,
    @Inject(MAT_DIALOG_DATA) public data: UnitDialogData,
    formBuilder: FormBuilder
  ) {
    this.form = formBuilder.group({
      buildingId: [
        { value: data.buildingId, disabled: data.unit !== null },
        Validators.required
      ],
      label: [data.unit?.label ?? '', [Validators.required, Validators.maxLength(120)]]
    });
  }

  get isEdit(): boolean {
    return this.data.unit !== null;
  }

  onCancel(): void {
    this.dialogRef.close();
  }

  onSubmit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    // getRawValue also returns the disabled building field in edit mode.
    const v = this.form.getRawValue();
    this.dialogRef.close({ buildingId: v.buildingId, label: v.label });
  }
}
