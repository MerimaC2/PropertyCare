import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { AbstractControl, FormBuilder, FormGroup, ValidationErrors, Validators } from '@angular/forms';
import { finalize } from 'rxjs';
import { WORK_ORDER_STATUS_OPTIONS } from '../../../api-services/interventions/interventions-api.models';
import { LookupsApiService } from '../../../api-services/lookups/lookups-api.service';
import { ReportsApiService } from '../../../api-services/reports/reports-api.service';
import { FileDownloadService } from '../../../core/services/file-download.service';

/** Same limit as the backend InterventionsReportQueryValidator. */
const MAX_RANGE_DAYS = 366;
const DAY_MS = 24 * 60 * 60 * 1000;

/** The end date has to be on or after the start date, and the range at most a year. */
function validRange(group: AbstractControl): ValidationErrors | null {
  const from: Date | null = group.get('dateFrom')?.value;
  const to: Date | null = group.get('dateTo')?.value;
  if (!from || !to) return null;
  if (to < from) return { endBeforeStart: true };
  const days = Math.round((to.getTime() - from.getTime()) / DAY_MS) + 1;
  return days > MAX_RANGE_DAYS ? { rangeTooLong: true } : null;
}

/** Admin: pick the report parameters and download the interventions report as a PDF. */
@Component({
  selector: 'app-reports',
  templateUrl: './reports.component.html',
  styleUrls: ['./reports.component.scss'],
  standalone: false
})
export class ReportsComponent implements OnInit {
  readonly statusOptions = WORK_ORDER_STATUS_OPTIONS;
  readonly maxRangeDays = MAX_RANGE_DAYS;

  buildings: { id: number; name: string }[] = [];
  form: FormGroup;
  isDownloading = false;

  constructor(
    formBuilder: FormBuilder,
    private lookupsApi: LookupsApiService,
    private reportsApi: ReportsApiService,
    private downloads: FileDownloadService,
    private cdr: ChangeDetectorRef
  ) {
    // Default: this month up to today, the most common question ("what was done this month?").
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    const firstOfMonth = new Date(today.getFullYear(), today.getMonth(), 1);

    this.form = formBuilder.group(
      {
        dateFrom: [firstOfMonth, Validators.required],
        dateTo: [today, Validators.required],
        buildingId: [null],
        statusCode: [null]
      },
      { validators: validRange }
    );
  }

  ngOnInit(): void {
    this.lookupsApi.getTriageLookups().subscribe({
      next: lookups => {
        this.buildings = lookups.buildings;
        this.cdr.markForCheck();
      }
    });
  }

  onDownload(): void {
    if (this.form.invalid || this.isDownloading) {
      this.form.markAllAsTouched();
      return;
    }

    this.isDownloading = true;
    this.cdr.markForCheck();

    this.downloads
      .save(this.reportsApi.interventions(this.form.value), 'interventions.pdf')
      .pipe(
        finalize(() => {
          this.isDownloading = false;
          this.cdr.markForCheck();
        })
      )
      .subscribe({ error: () => {} }); // the download service already showed the message
  }
}
