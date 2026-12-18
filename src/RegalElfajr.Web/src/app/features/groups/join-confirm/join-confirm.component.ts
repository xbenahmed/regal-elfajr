import { Component, ElementRef, afterNextRender, computed, input, output, viewChild } from '@angular/core';
import { GROUP_KIND_LABELS } from '../../../core/group-kinds';
import type { GroupPreview } from '../../../core/models';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';

/** The consent step before joining (PRD §5). Shows the preview; the parent runs the join. */
@Component({
  imports: [ArDigitsPipe],
  selector: 'app-join-confirm',
  styleUrl: './join-confirm.component.scss',
  templateUrl: './join-confirm.component.html',
})
export class JoinConfirmComponent {
  readonly preview = input.required<GroupPreview>();
  readonly busy = input(false);
  /** Arabic error line, or null. */
  readonly error = input<string | null>(null);
  readonly confirmed = output<void>();
  readonly cancelled = output<void>();

  private readonly heading = viewChild.required<ElementRef<HTMLHeadingElement>>('heading');

  protected readonly kindLabel = computed(() => GROUP_KIND_LABELS[this.preview().kind]);
  /** «المشرف: {name}» for one admin, «المشرفين: {a}، {b}» for more, null for none. */
  protected readonly adminsLine = computed<string | null>(() => {
    const admins = this.preview().admins;
    if (admins.length === 0) {
      return null;
    }
    const label = admins.length === 1 ? 'المشرف' : 'المشرفين';
    return `${label}: ${admins.join('، ')}`;
  });

  constructor() {
    // Move focus to the heading so screen readers announce the group name.
    afterNextRender(() => this.heading().nativeElement.focus());
  }
}
