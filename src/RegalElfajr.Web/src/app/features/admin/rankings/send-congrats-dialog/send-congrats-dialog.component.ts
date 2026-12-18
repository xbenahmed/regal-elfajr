import { Component, ElementRef, afterNextRender, inject, input, output, viewChild } from '@angular/core';
import { Injector } from '@angular/core';
import { ArDigitsPipe } from '../../../../shared/ar-digits.pipe';

@Component({
  selector: 'app-send-congrats-dialog',
  imports: [ArDigitsPipe],
  templateUrl: './send-congrats-dialog.component.html',
  styleUrl: './send-congrats-dialog.component.scss',
})
export class SendCongratsDialogComponent {
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dlg');
  private readonly injector = inject(Injector);

  readonly count = input.required<number>();
  readonly preview = input<string | null>(null);
  readonly busy = input(false);
  readonly error = input<string | null>(null);

  readonly confirmed = output<void>();
  readonly closed = output<void>();

  constructor() {
    afterNextRender(() => {
      const el = this.dialog().nativeElement;
      if (!el.open) {
        el.showModal();
      }
    }, { injector: this.injector });
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }
}
