import { ChangeDetectorRef, Component, OnDestroy, OnInit } from '@angular/core';
import { Location } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { FormControl, NgForm, Validators } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { finalize, forkJoin, of } from 'rxjs';
import { map } from 'rxjs/operators';
import QRCode from 'qrcode';
import { MaintenanceRequestsApiService } from '../../../api-services/maintenance-requests/maintenance-requests-api.service';
import {
  RequestDetailsDto,
  RequestImageDto
} from '../../../api-services/maintenance-requests/maintenance-requests-api.models';
import { ToasterService } from '../../../core/services/toaster.service';
import { APP_ROLES } from '../../../api-services/auth/auth-api.model';
import { ReportsApiService } from '../../../api-services/reports/reports-api.service';
import { AuthFacadeService } from '../../../core/services/auth-facade.service';
import { FileDownloadService } from '../../../core/services/file-download.service';
import { WorkLogService } from '../work-log-dialog/work-log.service';

interface LoadedPhoto {
  image: RequestImageDto;
  objectUrl: string;
}

/** Max comment length, same as RequestCommentEntity.Constraints.TextMaxLength on the backend. */
const COMMENT_MAX_LENGTH = 1000;

/**
 * Full view of one maintenance request, shared by the reporter, administrator and technician
 * routes (`/<role>/requests/:id`). The backend decides whether the current user may see it.
 */
@Component({
  selector: 'app-request-details',
  templateUrl: './request-details.component.html',
  styleUrls: ['./request-details.component.scss'],
  standalone: false
})
export class RequestDetailsComponent implements OnInit, OnDestroy {
  readonly commentMaxLength = COMMENT_MAX_LENGTH;

  details: RequestDetailsDto | null = null;
  photos: LoadedPhoto[] = [];
  qrDataUrl: string | null = null;
  isLoading = false;
  notFound = false;
  isSavingComment = false;
  isDownloadingPdf = false;

  commentControl = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.maxLength(COMMENT_MAX_LENGTH)]
  });

  constructor(
    private route: ActivatedRoute,
    private location: Location,
    private api: MaintenanceRequestsApiService,
    private toaster: ToasterService,
    private authFacade: AuthFacadeService,
    private reportsApi: ReportsApiService,
    private downloads: FileDownloadService,
    private workLogs: WorkLogService,
    private cdr: ChangeDetectorRef
  ) {}

  /** Every change to this request and its work order, on the admin audit log screen. */
  get isAdmin(): boolean {
    return this.authFacade.getCurrentUser()?.role === APP_ROLES.administrator;
  }

  /** The work order PDF is for the people doing and managing the work; the backend checks it too. */
  get canDownloadPdf(): boolean {
    return this.authFacade.getCurrentUser()?.role !== APP_ROLES.reporter;
  }

  downloadWorkOrderPdf(workOrderId: number): void {
    if (this.isDownloadingPdf) return;

    this.isDownloadingPdf = true;
    this.cdr.markForCheck();

    this.downloads
      .save(this.reportsApi.workOrder(workOrderId), `work-order-${workOrderId}.pdf`)
      .pipe(
        finalize(() => {
          this.isDownloadingPdf = false;
          this.cdr.markForCheck();
        })
      )
      .subscribe({ error: () => {} }); // the download service already showed the message
  }

  ngOnInit(): void {
    const id = Number(this.route.snapshot.paramMap.get('id'));
    this.load(id);
  }

  load(id: number): void {
    this.isLoading = true;
    this.api.getDetails(id).subscribe({
      next: details => {
        this.details = details;
        this.isLoading = false;
        this.cdr.markForCheck();
        this.loadPhotos(details);
        this.buildQrCode();
      },
      error: (err: HttpErrorResponse) => {
        this.isLoading = false;
        this.notFound = err.status === 404;
        this.cdr.markForCheck();
        if (!this.notFound) {
          this.toaster.error('Failed to load the request.');
        }
      }
    });
  }

  back(): void {
    this.location.back();
  }

  addComment(form: NgForm): void {
    const text = this.commentControl.value.trim();
    if (!this.details || !text || this.commentControl.invalid || this.isSavingComment) {
      return;
    }

    this.isSavingComment = true;
    this.api.addComment(this.details.id, { text }).subscribe({
      next: comment => {
        this.details?.comments.push(comment);
        // resetForm also clears the "submitted" flag, so the empty box is not shown as an error.
        form.resetForm();
        this.commentControl.reset();
        this.isSavingComment = false;
        this.cdr.markForCheck();
      },
      error: (err: HttpErrorResponse) => {
        this.isSavingComment = false;
        this.cdr.markForCheck();
        this.toaster.error(err.error?.message ?? 'Failed to add the comment.');
      }
    });
  }

  /** The assigned technician logs work right here; the details reload with the new entry and total. */
  addWorkLog(): void {
    const workOrder = this.details?.workOrder;
    if (!this.details || !workOrder) return;

    const requestId = this.details.id;
    this.workLogs.add(workOrder.id, this.details.title).subscribe(() => this.reloadDetails(requestId));
  }

  openPhoto(photo: LoadedPhoto): void {
    window.open(photo.objectUrl, '_blank');
  }

  statusClass(statusAbrv: string): string {
    return `status-chip status-${statusAbrv.toLowerCase()}`;
  }

  priorityClass(priorityAbrv: string): string {
    return `priority-chip priority-${priorityAbrv.toLowerCase()}`;
  }

  ngOnDestroy(): void {
    this.photos.forEach(photo => URL.revokeObjectURL(photo.objectUrl));
  }

  /** Fresh details without the full-page reload (photos and QR code stay as they are). */
  private reloadDetails(id: number): void {
    this.api.getDetails(id).subscribe({
      next: details => {
        this.details = details;
        this.cdr.markForCheck();
      },
      error: () => this.toaster.error('Failed to refresh the request.')
    });
  }

  /** Attachments need the bearer token, so each one is fetched as a blob first. */
  private loadPhotos(details: RequestDetailsDto): void {
    if (details.images.length === 0) {
      return;
    }

    forkJoin(
      details.images.map(image =>
        this.api
          .getImageContent(details.id, image.id)
          .pipe(map(blob => ({ image, objectUrl: URL.createObjectURL(blob) }) as LoadedPhoto))
      )
    ).subscribe({
      next: photos => {
        this.photos = photos;
        this.cdr.markForCheck();
      },
      error: () => this.toaster.error('Failed to load the photos of this request.')
    });
  }

  /** QR code with the link to this page, e.g. to stick on the broken asset. */
  private buildQrCode(): void {
    QRCode.toDataURL(window.location.href, { width: 160, margin: 1 })
      .then(url => {
        this.qrDataUrl = url;
        this.cdr.markForCheck();
      })
      .catch(() => (this.qrDataUrl = null));
  }
}
