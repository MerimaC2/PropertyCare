import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

/** Same minimum as the backend ChangePasswordCommandValidator. */
export const PASSWORD_MIN_LENGTH = 8;

export interface PasswordRule {
  key: string;
  label: string;
  test: (value: string) => boolean;
}

/**
 * The rules the backend enforces (ChangePasswordCommandValidator), checked live in the form.
 * The backend stays the authority; this list only lets the user see what is missing while typing.
 */
export const PASSWORD_RULES: PasswordRule[] = [
  { key: 'length', label: `At least ${PASSWORD_MIN_LENGTH} characters`, test: v => v.length >= PASSWORD_MIN_LENGTH },
  { key: 'upper', label: 'An uppercase letter', test: v => /[A-Z]/.test(v) },
  { key: 'lower', label: 'A lowercase letter', test: v => /[a-z]/.test(v) },
  { key: 'digit', label: 'A digit', test: v => /[0-9]/.test(v) }
];

export type StrengthLevel = 'empty' | 'weak' | 'fair' | 'good' | 'strong';

export interface PasswordStrength {
  /** 0-100, for the meter bar. */
  percent: number;
  level: StrengthLevel;
  label: string;
}

/**
 * Scores a password for the strength meter. One point each for: the minimum length, 12+ characters,
 * an uppercase letter, a lowercase letter, a digit and a symbol (6 points in total).
 * The meter is a hint for the user; whether the password is accepted is decided by the rules above.
 */
export function measurePasswordStrength(value: string | null | undefined): PasswordStrength {
  const v = value ?? '';
  if (!v) {
    return { percent: 0, level: 'empty', label: '' };
  }

  const points = [
    v.length >= PASSWORD_MIN_LENGTH,
    v.length >= 12,
    /[A-Z]/.test(v),
    /[a-z]/.test(v),
    /[0-9]/.test(v),
    /[^A-Za-z0-9]/.test(v)
  ].filter(Boolean).length;

  const percent = Math.round((points / 6) * 100);
  if (points <= 2) return { percent, level: 'weak', label: 'Weak' };
  if (points <= 3) return { percent, level: 'fair', label: 'Fair' };
  if (points <= 4) return { percent, level: 'good', label: 'Good' };
  return { percent, level: 'strong', label: 'Strong' };
}

/** Form validator: fails with { passwordRules: [missing rule keys] } until every rule passes. */
export const passwordRulesValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = (control.value as string) ?? '';
  if (!value) {
    return null; // "required" reports an empty field
  }
  const missing = PASSWORD_RULES.filter(r => !r.test(value)).map(r => r.key);
  return missing.length ? { passwordRules: missing } : null;
};
