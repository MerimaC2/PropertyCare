import { ChangeDetectorRef, Component } from '@angular/core';
import { AbstractControl, FormBuilder, FormGroup, ValidationErrors, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { AuthApiService } from '../../../api-services/auth/auth-api.service';
import { AuthFacadeService, CurrentUser } from '../../../core/services/auth-facade.service';
import { ThemeService } from '../../../core/services/theme.service';
import { ToasterService } from '../../../core/services/toaster.service';
import {
  PASSWORD_RULES,
  PasswordStrength,
  measurePasswordStrength,
  passwordRulesValidator
} from '../../utils/password-strength';

/** The confirmation has to repeat the new password. Set on the group, shown on the confirm field. */
function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  const newPassword = group.get('newPassword')?.value;
  const confirm = group.get('confirmNewPassword')?.value;
  return confirm && newPassword !== confirm ? { mismatch: true } : null;
}

/**
 * User settings for every role: account info, password change with a strength meter, and the theme.
 */
@Component({
  selector: 'app-settings',
  templateUrl: './settings.component.html',
  styleUrls: ['./settings.component.scss'],
  standalone: false
})
export class SettingsComponent {
  readonly rules = PASSWORD_RULES;

  form: FormGroup;
  isSaving = false;
  hidePasswords = true;

  constructor(
    formBuilder: FormBuilder,
    private authApi: AuthApiService,
    private authFacade: AuthFacadeService,
    public theme: ThemeService,
    private toaster: ToasterService,
    private cdr: ChangeDetectorRef
  ) {
    this.form = formBuilder.group(
      {
        currentPassword: ['', Validators.required],
        newPassword: ['', [Validators.required, Validators.maxLength(100), passwordRulesValidator]],
        confirmNewPassword: ['', Validators.required]
      },
      { validators: passwordsMatch }
    );
  }

  get user(): CurrentUser | null {
    return this.authFacade.getCurrentUser();
  }

  get strength(): PasswordStrength {
    return measurePasswordStrength(this.form.value.newPassword);
  }

  rulePassed(test: (value: string) => boolean): boolean {
    return test(this.form.value.newPassword ?? '');
  }

  get showMismatch(): boolean {
    return this.form.hasError('mismatch') && !!this.form.get('confirmNewPassword')?.touched;
  }

  onChangePassword(): void {
    if (this.form.invalid || this.isSaving) {
      this.form.markAllAsTouched();
      return;
    }

    this.isSaving = true;
    this.cdr.markForCheck();

    this.authApi.changePassword(this.form.value).subscribe({
      next: () => {
        this.isSaving = false;
        // The backend revoked every session, this one included, so the user signs in again.
        this.toaster.success('Password changed. Please sign in with your new password.');
        this.authFacade.logout();
      },
      error: (err: HttpErrorResponse) => {
        this.isSaving = false;
        this.showServerErrors(err);
        this.cdr.markForCheck();
      }
    });
  }

  /** Puts each backend field error on the matching control, e.g. a wrong current password. */
  private showServerErrors(err: HttpErrorResponse): void {
    const fieldErrors = err.error?.errors as { field: string; message: string }[] | undefined;
    if (!fieldErrors?.length) {
      this.toaster.error(err.error?.message ?? 'Failed to change the password.');
      return;
    }
    for (const fieldError of fieldErrors) {
      // The backend sends PascalCase names (CurrentPassword), the form uses camelCase.
      const name = fieldError.field.charAt(0).toLowerCase() + fieldError.field.slice(1);
      const control = this.form.get(name);
      if (control) {
        control.setErrors({ server: fieldError.message });
        control.markAsTouched();
      } else {
        this.toaster.error(fieldError.message);
      }
    }
  }

  onThemeChange(dark: boolean): void {
    this.theme.setDark(dark);
  }
}
