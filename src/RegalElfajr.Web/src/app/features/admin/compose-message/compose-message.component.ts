import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { authErrorText } from '../../../core/auth-errors';
import { validateMaxLength, validateRequiredText } from '../../../core/validators';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { AdminApiService } from '../admin-api.service';
import type { AdminGroupRef, ComposeTarget, SendMessageRequest } from '../admin.models';

/** How long the «اتبعتت الرسالة.» line stays on screen before the dialog closes. */
const CLOSE_DELAY_MS = 1200;
const BODY_MAX = 500;
const TITLE_MAX = 80;

/** Compose dialog for one admin message. A native `<dialog>`: Esc and «إلغاء» both end in `closed`. */
@Component({
  selector: 'app-compose-message',
  imports: [ArDigitsPipe],
  styleUrl: './compose-message.component.scss',
  templateUrl: './compose-message.component.html',
})
export class ComposeMessageComponent {
  private readonly api = inject(AdminApiService);
  private readonly injector = inject(Injector);
  private readonly dialogRef = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  readonly target = input<ComposeTarget | null>(null);
  readonly kind = input<'admin' | 'encouragement'>('admin');
  readonly prefill = input('');
  readonly sent = output<void>();
  readonly closed = output<void>();

  readonly titleMax = TITLE_MAX;
  readonly bodyMax = BODY_MAX;

  readonly title = signal('');
  /** Starts from `prefill` and follows it when the parent changes it. */
  readonly body = linkedSignal(() => this.prefill());
  readonly selectedGroup = signal('');
  readonly busy = signal(false);
  readonly done = signal(false);
  readonly error = signal<string | null>(null);
  readonly groupTouched = signal(false);
  readonly titleTouched = signal(false);
  readonly bodyTouched = signal(false);
  readonly submitted = signal(false);

  readonly groupError = computed(() =>
    this.isPickGroup() && (this.groupTouched() || this.submitted()) && this.selectedGroup() === ''
      ? 'اختار المجموعة الأول.'
      : null,
  );
  readonly titleError = computed(() =>
    this.titleTouched() || this.submitted()
      ? validateMaxLength(this.title(), TITLE_MAX, 'العنوان لازم يكون ٨٠ حرف بالكتير.')
      : null,
  );
  readonly bodyError = computed(() =>
    this.bodyTouched() || this.submitted()
      ? validateRequiredText(this.body(), 'اكتب الرسالة الأول.', BODY_MAX, 'الرسالة لازم تكون ٥٠٠ حرف بالكتير.')
      : null,
  );

  readonly bodyLength = computed(() => this.body().length);
  readonly isPickGroup = computed(() => this.target()?.kind === 'pick-group');
  readonly groups = computed<AdminGroupRef[]>(() => {
    const t = this.target();
    return t?.kind === 'pick-group' ? t.groups : [];
  });

  /** The recipients line. `pick-group` has its own select instead. */
  readonly recipient = computed<string | null>(() => {
    const t = this.target();
    if (t === null || t.kind === 'pick-group') {
      return null;
    }
    switch (t.kind) {
      case 'user':
        return `لـ: ${t.name}`;
      case 'users':
        return `لـ: ${t.label}`;
      case 'group':
        return `لـ: كل أعضاء «${t.name}»`;
      case 'all':
        return 'لـ: كل المستخدمين';
    }
  });

  readonly canSend = computed(() => {
    const t = this.target();
    if (t === null || this.busy() || this.done() || this.body().trim() === '') {
      return false;
    }
    return t.kind !== 'pick-group' || this.selectedGroup() !== '';
  });

  private closeTimer: number | undefined;
  private destroyed = false;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
      window.clearTimeout(this.closeTimer);
    });

    // Opens after the dialog is rendered, each time a target is set.
    effect(() => {
      if (this.target() !== null) {
        afterNextRender(() => this.openDialog(), { injector: this.injector });
      }
    });
  }

  fieldValue(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  /** Called by the `close` event: Esc, «إلغاء» and the timer after a send all end here. */
  onClose(): void {
    window.clearTimeout(this.closeTimer);
    this.closed.emit();
  }

  cancel(): void {
    this.dialogRef().nativeElement.close();
  }

  async send(event: Event): Promise<void> {
    event.preventDefault();
    this.submitted.set(true);
    const request = this.buildRequest();
    if (request === null || this.busy() || this.done() || validateMaxLength(this.title(), TITLE_MAX, 'x') !== null) {
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    try {
      const result = await this.api.sendMessage(request);
      if (!result.ok) {
        this.error.set(authErrorText(result.error));
        return;
      }
      this.done.set(true);
      this.sent.emit();
      if (!this.destroyed) {
        this.closeTimer = window.setTimeout(() => this.dialogRef().nativeElement.close(), CLOSE_DELAY_MS);
      }
    } finally {
      this.busy.set(false);
    }
  }

  private openDialog(): void {
    const dialog = this.dialogRef().nativeElement;
    if (!dialog.open) {
      dialog.showModal();
    }
  }

  private buildRequest(): SendMessageRequest | null {
    const t = this.target();
    const body = this.body().trim();
    if (t === null || body === '') {
      return null;
    }
    const title = this.title().trim();
    const common = { kind: this.kind(), title: title === '' ? null : title, body };

    switch (t.kind) {
      case 'user':
        return { ...common, target: 'users', userIds: [t.id] };
      case 'users':
        return { ...common, target: 'users', userIds: t.ids };
      case 'group':
        return { ...common, target: 'group', groupId: t.id };
      case 'all':
        return { ...common, target: 'all' };
      case 'pick-group':
        return this.selectedGroup() === '' ? null : { ...common, target: 'group', groupId: this.selectedGroup() };
    }
  }
}
