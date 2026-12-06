import { PageRequest } from '../../core/models/paging/page-request';

export type JobRunStatus = 'Running' | 'Succeeded' | 'Failed';
export type JobRunTrigger = 'Schedule' | 'Manual';

export const JOB_RUN_STATUS_OPTIONS: JobRunStatus[] = ['Succeeded', 'Failed', 'Running'];

export interface ScheduledJobDto {
  id: number;
  jobTypeCode: string;
  jobTypeName: string;
  buildingName: string | null;
  /** Five-field cron expression, read in local time. */
  schedule: string;
  lastRunAtUtc: string | null;
  nextRunAtUtc: string | null;
  lastRunStatus: JobRunStatus | null;
  lastRunMessage: string | null;
}

export interface JobRunDto {
  id: number;
  scheduledJobId: number;
  jobTypeName: string;
  buildingName: string | null;
  trigger: JobRunTrigger;
  /** The administrator who pressed "Run now"; null for scheduled runs. */
  triggeredByName: string | null;
  startedAtUtc: string;
  finishedAtUtc: string | null;
  status: JobRunStatus;
  message: string | null;
}

export interface ListJobRunsQuery {
  paging: PageRequest;
  scheduledJobId?: number | null;
  status?: JobRunStatus | null;
}
