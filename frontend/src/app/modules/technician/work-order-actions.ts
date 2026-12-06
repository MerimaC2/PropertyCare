import { ConfirmDialogData } from '../../shared/components/confirm-dialog/confirm-dialog.component';
import { WorkOrderStatusCode } from '../../api-services/interventions/interventions-api.models';

export interface StatusAction {
  label: string;
  icon: string;
  confirm: string;
}

/** Button text and confirmation text for each target status, shared by the list and the board. */
export const STATUS_ACTIONS: Record<WorkOrderStatusCode, StatusAction> = {
  ASSIGNED: { label: 'Assign', icon: 'assignment_ind', confirm: 'assign' },
  IN_PROGRESS: { label: 'Start', icon: 'play_arrow', confirm: 'start working on' },
  ON_HOLD: { label: 'Pause', icon: 'pause', confirm: 'put on hold' },
  COMPLETED: { label: 'Complete', icon: 'task_alt', confirm: 'mark as completed' },
  CANCELLED: { label: 'Cancel order', icon: 'block', confirm: 'cancel' }
};

/** Going back to IN_PROGRESS from ON_HOLD reads better as "Resume". */
export function statusActionLabel(from: WorkOrderStatusCode, to: WorkOrderStatusCode): string {
  return to === 'IN_PROGRESS' && from === 'ON_HOLD' ? 'Resume' : STATUS_ACTIONS[to].label;
}

/** The confirmation shown before a work order changes status. */
export function statusConfirmData(
  from: WorkOrderStatusCode,
  to: WorkOrderStatusCode,
  requestTitle: string
): ConfirmDialogData {
  const label = statusActionLabel(from, to);
  return {
    title: `${label} work order`,
    message:
      to === 'IN_PROGRESS' && from === 'ON_HOLD'
        ? `Resume work on "${requestTitle}"?`
        : `Do you want to ${STATUS_ACTIONS[to].confirm} "${requestTitle}"?`,
    confirmLabel: label,
    cancelLabel: 'Back'
  };
}
