import { Pipe, PipeTransform, inject } from '@angular/core';
import { toArabicDigits } from '../core/digits';
import { LocalStore } from '../core/local-store.service';

/**
 * Shows digits as ١٢٣ (default) or 123, following the `digits` setting.
 * Impure so a settings change re-renders; the work is a single regex replace.
 */
@Pipe({ name: 'arDigits', pure: false })
export class ArDigitsPipe implements PipeTransform {
  private readonly store = inject(LocalStore);

  transform(value: string | number | null | undefined): string {
    const text = value === null || value === undefined ? '' : String(value);
    return this.store.settings().digits === 'latn' ? text : toArabicDigits(text);
  }
}
