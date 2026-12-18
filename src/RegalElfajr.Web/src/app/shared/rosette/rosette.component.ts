import { Component, input } from '@angular/core';

/**
 * The faint 8-point rosette watermark for the top corner of screens (regal-ui: «Zad-style details»).
 * Position it from the parent, e.g. `app-rosette { position: absolute; inset-block-start: -70px; inset-inline-end: -80px; }`.
 */
@Component({
  selector: 'app-rosette',
  styleUrl: './rosette.component.scss',
  templateUrl: './rosette.component.html',
})
export class RosetteComponent {
  readonly size = input<number>(300);
}
