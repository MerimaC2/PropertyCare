import { CommonModule } from '@angular/common';
import { NgModule } from '@angular/core';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { MaterialModule } from './material-module';
import { ConfirmDialogComponent } from './components/confirm-dialog/confirm-dialog.component';
import { NotificationsComponent } from './components/notifications/notifications.component';
import { RequestPhotosDialogComponent } from './components/request-photos-dialog/request-photos-dialog.component';
import { RequestDetailsComponent } from './components/request-details/request-details.component';
import { SettingsComponent } from './components/settings/settings.component';

/** Common building blocks shared by all feature modules. */
@NgModule({
  declarations: [
    ConfirmDialogComponent,
    NotificationsComponent,
    RequestPhotosDialogComponent,
    RequestDetailsComponent,
    SettingsComponent
  ],
  imports: [CommonModule, FormsModule, ReactiveFormsModule, RouterModule, MaterialModule],
  exports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    RouterModule,
    MaterialModule,
    ConfirmDialogComponent,
    NotificationsComponent,
    RequestPhotosDialogComponent,
    RequestDetailsComponent,
    SettingsComponent
  ]
})
export class SharedModule {}
