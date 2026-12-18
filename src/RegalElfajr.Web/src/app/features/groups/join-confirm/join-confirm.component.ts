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
  readonly reported = output<void>();

  private readonly heading = viewChild.required<ElementRef<HTMLHeadingElement>>('heading');

  protected readonly kindLabel = computed(() => GROUP_KIND_LABELS[this.preview().kind]);
  /** Never expose admin names to members. */
  protected readonly adminsLine = computed<string>(() => 'مشرف المجموعة');

  constructor() {
    // Move focus to the heading so screen readers announce the group name.
    afterNextRender(() => this.heading().nativeElement.focus());
  }
}
