import { Component, OnInit } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter, map, startWith } from 'rxjs';
import { AuthFacadeService, CurrentUser } from '../../../core/services/auth-facade.service';
import { ThemeService } from '../../../core/services/theme.service';
import { LayoutService } from '../../../core/services/layout.service';
import { NotificationsStateService } from '../../../core/services/notifications-state.service';

/** Toolbar + router outlet shell for the administrator area. */
@Component({
  selector: 'app-admin-layout',
  templateUrl: './admin-layout.component.html',
  styleUrls: ['./admin-layout.component.scss'],
  standalone: false
})
export class AdminLayoutComponent implements OnInit {
  /** Pages under the "System" menu; the menu button is highlighted while one of them is open. */
  private static readonly systemPages = ['/admin/audit-log', '/admin/jobs'];

  readonly isSystemPage;

  constructor(
    private authFacade: AuthFacadeService,
    public notifications: NotificationsStateService,
    public theme: ThemeService,
    public layout: LayoutService,
    router: Router
  ) {
    const onSystemPage = () =>
      AdminLayoutComponent.systemPages.some(page => router.url.startsWith(page));
    this.isSystemPage = toSignal(
      router.events.pipe(
        filter(event => event instanceof NavigationEnd),
        map(onSystemPage),
        startWith(onSystemPage())
      ),
      { initialValue: false }
    );
  }

  ngOnInit(): void {
    this.notifications.refresh();
  }

  get user(): CurrentUser | null {
    return this.authFacade.getCurrentUser();
  }

  onLogout(): void {
    this.authFacade.logout();
  }
}
