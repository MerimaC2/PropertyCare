import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { ReporterLayoutComponent } from './layout/reporter-layout.component';
import { MyRequestsComponent } from './my-requests/my-requests.component';
import { RequestCreateComponent } from './request-create/request-create.component';
import { NotificationsComponent } from '../../shared/components/notifications/notifications.component';
import { SettingsComponent } from '../../shared/components/settings/settings.component';
import { RequestDetailsComponent } from '../../shared/components/request-details/request-details.component';

const routes: Routes = [
  {
    path: '',
    component: ReporterLayoutComponent,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'my-requests' },
      { path: 'my-requests', component: MyRequestsComponent },
      { path: 'new-request', component: RequestCreateComponent },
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
export class ReporterRoutingModule {}
