import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';
import { HttpErrorResponse, HttpResponse } from '@angular/common/http';
import { Observable, catchError, from, map, switchMap, throwError } from 'rxjs';
import { ToasterService } from './toaster.service';

/**
 * Saves a file the API returned (e.g. a PDF report) and turns a failed download into a readable toast.
 */
@Injectable({ providedIn: 'root' })
export class FileDownloadService {
  private readonly document = inject(DOCUMENT);
  private readonly toaster = inject(ToasterService);

  /**
   * Subscribes the caller to the download: on success the browser saves the file, on error the
   * backend message is shown. Completes either way, so a spinner can stop in `finalize`.
   */
  save(request: Observable<HttpResponse<Blob>>, fallbackName: string): Observable<void> {
    return request.pipe(
      map(response => {
        this.saveBlob(response.body!, this.fileName(response) ?? fallbackName);
        this.toaster.success('Report downloaded.');
      }),
      catchError((err: HttpErrorResponse) =>
        from(this.errorMessage(err)).pipe(
          switchMap(message => {
            this.toaster.error(message);
            return throwError(() => err);
          })
        )
      )
    );
  }

  private saveBlob(blob: Blob, fileName: string): void {
    const url = URL.createObjectURL(blob);
    const link = this.document.createElement('a');
    link.href = url;
    link.download = fileName;
    link.click();
    // Free the memory once the browser has started the download.
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  /** Reads `filename="..."` from Content-Disposition (the API exposes the header through CORS). */
  private fileName(response: HttpResponse<Blob>): string | null {
    const header = response.headers.get('Content-Disposition');
    const match = header?.match(/filename="?([^";]+)"?/i);
    return match ? match[1] : null;
  }

  /** With responseType 'blob' the error body is a Blob too, so the JSON message has to be read from it. */
  private async errorMessage(err: HttpErrorResponse): Promise<string> {
    const fallback = 'Failed to create the report.';
    if (!(err.error instanceof Blob)) {
      return err.error?.message ?? fallback;
    }
    try {
      const body = JSON.parse(await err.error.text());
      return body.errors?.[0]?.message ?? body.message ?? fallback;
    } catch {
      return fallback;
    }
  }
}
