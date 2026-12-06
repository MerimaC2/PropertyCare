import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { TechnicianLayoutComponent } from './layout/technician-layout.component';
import { InterventionsComponent } from './interventions/interventions.component';
import { TechnicianBoardComponent } from './board/technician-board.component';
import { NotificationsComponent } from '../../shared/components/notifications/notifications.component';
import { SettingsComponent } from '../../shared/components/settings/settings.component';
import { RequestDetailsComponent } from '../../shared/components/request-details/request-details.component';

const routes: Routes = [
  {
    path: '',
    component: TechnicianLayoutComponent,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'interventions' },
      { path: 'interventions', component: InterventionsComponent },
      { path: 'board', component: TechnicianBoardComponent },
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
export class TechnicianRoutingModule {}
