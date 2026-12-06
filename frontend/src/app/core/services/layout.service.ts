import { inject, Injectable, Signal } from '@angular/core';
import { BreakpointObserver } from '@angular/cdk/layout';
import { toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';

/** Responsive breakpoint state, read as a signal in layout templates (zoneless-friendly). */
@Injectable({ providedIn: 'root' })
export class LayoutService {
  private readonly breakpointObserver = inject(BreakpointObserver);

  /** True on phones / narrow tablets, where the inline toolbar nav collapses into a menu. */
  readonly isHandset: Signal<boolean> = this.below(820);

  /**
   * The admin toolbar has nine links, more than the others: below this width they go into the
   * menu as on a phone, and below `isCompactToolbar` they show only their icons.
   */
  readonly isAdminMenuOnly: Signal<boolean> = this.below(1100);
  readonly isCompactToolbar: Signal<boolean> = this.below(1440);

  private below(maxWidth: number): Signal<boolean> {
    return toSignal(
      this.breakpointObserver
        .observe(`(max-width: ${maxWidth}px)`)
        .pipe(map((result) => result.matches)),
      { initialValue: false },
    );
  }
}
