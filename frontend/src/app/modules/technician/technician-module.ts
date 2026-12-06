import { NgModule } from '@angular/core';
import { DragDropModule } from '@angular/cdk/drag-drop';
import { SharedModule } from '../../shared/shared-module';
import { TechnicianRoutingModule } from './technician-routing-module';
import { TechnicianLayoutComponent } from './layout/technician-layout.component';
import { InterventionsComponent } from './interventions/interventions.component';
import { TechnicianBoardComponent } from './board/technician-board.component';

@NgModule({
  declarations: [
    TechnicianLayoutComponent,
    InterventionsComponent,
    TechnicianBoardComponent
  ],
  imports: [SharedModule, TechnicianRoutingModule, DragDropModule]
})
export class TechnicianModule {}
