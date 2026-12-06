import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { FormBuilder, FormGroup } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { PageEvent } from '@angular/material/paginator';
import { finalize } from 'rxjs';
import { ScheduledJobsApiService } from '../../../api-services/scheduled-jobs/scheduled-jobs-api.service';
import {
  JOB_RUN_STATUS_OPTIONS,
  JobRunDto,
  JobRunStatus,
  ScheduledJobDto
} from '../../../api-services/scheduled-jobs/scheduled-jobs-api.models';
import { DEFAULT_PAGE_SIZE } from '../../../core/models/paging/page-request';
import { ToasterService } from '../../../core/services/toaster.service';
import { describeCron, explainCron } from '../../../shared/utils/cron-description';

/**
 * Admin status screen for the background jobs: one card per job (schedule, last and next run,
 * "Run now") and the run log below it.
 */
@Component({
  selector: 'app-scheduled-jobs',
  templateUrl: './scheduled-jobs.component.html',
  styleUrls: ['./scheduled-jobs.component.scss'],
  standalone: false
})
export class ScheduledJobsComponent implements OnInit {
  readonly displayedColumns = ['startedAtUtc', 'job', 'trigger', 'duration', 'status', 'message'];
  readonly statusOptions = JOB_RUN_STATUS_OPTIONS;

  jobs: ScheduledJobDto[] = [];
  isLoadingJobs = false;
  /** Id of the job being run right now; every "Run now" stays disabled until it ends. */
  runningJobId: number | null = null;

  filterForm: FormGroup;
  runs: JobRunDto[] = [];
  isLoadingRuns = false;
  totalRuns = 0;
  pageSize = DEFAULT_PAGE_SIZE;
  currentPage = 1;

  constructor(
    private formBuilder: FormBuilder,
    private jobsApi: ScheduledJobsApiService,
    private toaster: ToasterService,
    private cdr: ChangeDetectorRef
  ) {
    this.filterForm = this.formBuilder.group({
      scheduledJobId: [null],
      status: [null]
    });
  }

  ngOnInit(): void {
    this.loadJobs();
    this.loadRuns();
  }

  loadJobs(): void {
    this.isLoadingJobs = true;
    this.jobsApi.list().subscribe({
      next: jobs => {
        this.jobs = jobs;
        this.isLoadingJobs = false;
        this.cdr.markForCheck();
      },
      error: () => {
        this.isLoadingJobs = false;
        this.cdr.markForCheck();
        this.toaster.error('Failed to load the scheduled jobs.');
      }
    });
  }

  loadRuns(): void {
    this.isLoadingRuns = true;
    const filters = this.filterForm.value;
    this.jobsApi
      .listRuns({
        paging: { page: this.currentPage, pageSize: this.pageSize },
        scheduledJobId: filters.scheduledJobId,
        status: filters.status
      })
      .subscribe({
        next: result => {
          this.runs = result.items;
          this.totalRuns = result.totalItems;
          this.currentPage = result.currentPage;
          this.pageSize = result.pageSize;
          this.isLoadingRuns = false;
          this.cdr.markForCheck();
        },
        error: () => {
          this.isLoadingRuns = false;
          this.cdr.markForCheck();
          this.toaster.error('Failed to load the run log.');
        }
      });
  }

  onApplyFilters(): void {
    this.currentPage = 1;
    this.loadRuns();
  }

  onResetFilters(): void {
    this.filterForm.reset();
    this.currentPage = 1;
    this.loadRuns();
  }

  onPageChange(event: PageEvent): void {
    this.currentPage = event.pageIndex + 1;
    this.pageSize = event.pageSize;
    this.loadRuns();
  }

  /** Runs the job now. A failed job is a normal answer (the run says why), not an HTTP error. */
  runNow(job: ScheduledJobDto): void {
    if (this.runningJobId !== null) return;

    this.runningJobId = job.id;
    this.cdr.markForCheck();

    this.jobsApi
      .run(job.id)
      .pipe(
        finalize(() => {
          this.runningJobId = null;
          this.loadJobs();
          this.loadRuns();
        })
      )
      .subscribe({
        next: run => {
          if (run.status === 'Succeeded') {
            this.toaster.success(run.message ?? `${job.jobTypeName} finished.`);
          } else {
            this.toaster.error(`${job.jobTypeName} failed: ${run.message ?? 'unknown error'}`);
          }
        },
        error: (error: HttpErrorResponse) =>
          this.toaster.error(error.error?.message ?? `Failed to run ${job.jobTypeName}.`)
      });
  }

  /** Text for a job in the job filter, e.g. "Inspection – Alpha Business Center". */
  jobLabel(job: { jobTypeName: string; buildingName: string | null }): string {
    return job.buildingName ? `${job.jobTypeName} – ${job.buildingName}` : job.jobTypeName;
  }

  scheduleText(schedule: string): string {
    return describeCron(schedule);
  }

  scheduleDetails(schedule: string): string {
    return explainCron(schedule);
  }

  jobIcon(code: string): string {
    switch (code) {
      case 'INSPECT':
        return 'fact_check';
      case 'PREVENT':
        return 'handyman';
      case 'STALE_REQUESTS':
        return 'notification_important';
      default:
        return 'schedule';
    }
  }

  runClass(status: JobRunStatus): string {
    return `run-chip run-${status.toLowerCase()}`;
  }

  /** "1.2 s" or "350 ms"; empty while the run is still going. */
  duration(run: JobRunDto): string {
    if (!run.finishedAtUtc) return '';
    const ms = new Date(run.finishedAtUtc).getTime() - new Date(run.startedAtUtc).getTime();
    return ms < 1000 ? `${Math.max(ms, 0)} ms` : `${(ms / 1000).toFixed(1)} s`;
  }
}
