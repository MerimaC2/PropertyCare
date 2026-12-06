import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { AdminLayoutComponent } from './layout/admin-layout.component';
import { TriageComponent } from './triage/triage.component';
import { BuildingsComponent } from './buildings/buildings.component';
import { BuildingsMapComponent } from './map/buildings-map.component';
import { DashboardComponent } from './dashboard/dashboard.component';
import { UnitsComponent } from './units/units.component';
import { AssetTypesComponent } from './asset-types/asset-types.component';
import { AssetsComponent } from './assets/assets.component';
import { ReportsComponent } from './reports/reports.component';
import { AuditLogComponent } from './audit-log/audit-log.component';
import { ScheduledJobsComponent } from './scheduled-jobs/scheduled-jobs.component';
import { NotificationsComponent } from '../../shared/components/notifications/notifications.component';
import { SettingsComponent } from '../../shared/components/settings/settings.component';
import { RequestDetailsComponent } from '../../shared/components/request-details/request-details.component';

const routes: Routes = [
  {
    path: '',
    component: AdminLayoutComponent,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'triage' },
      { path: 'dashboard', component: DashboardComponent },
      { path: 'triage', component: TriageComponent },
      { path: 'buildings', component: BuildingsComponent },
      { path: 'units', component: UnitsComponent },
      { path: 'assets', component: AssetsComponent },
      { path: 'asset-types', component: AssetTypesComponent },
      { path: 'map', component: BuildingsMapComponent },
      { path: 'reports', component: ReportsComponent },
      { path: 'audit-log', component: AuditLogComponent },
      { path: 'jobs', component: ScheduledJobsComponent },
      { path: 'notifications', component: NotificationsComponent },
      { path: 'settings', component: SettingsComponent },
      { path: 'requests/:id', component: RequestDetailsComponent }
    ]
  }
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class AdminRoutingModule {}
