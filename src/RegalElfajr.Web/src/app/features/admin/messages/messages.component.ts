import { Component, computed, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { authErrorText } from '../../../core/auth-errors';
import { relativeDay } from '../../../core/relative-day';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { AdminApiService } from '../admin-api.service';
import { AdminScopeStore } from '../admin-scope.store';
import type { AdminScopeValue, ComposeTarget, Paged, SentMessage } from '../admin.models';
import { ComposeMessageComponent } from '../compose-message/compose-message.component';
import { ScopeBarComponent } from '../scope-bar/scope-bar.component';

/** Sent messages of the admin's scope, newest first, with the compose dialog. */
@Component({
  selector: 'app-admin-messages',
  imports: [ArDigitsPipe, ComposeMessageComponent, ScopeBarComponent],
  styleUrl: './messages.component.scss',
  templateUrl: './messages.component.html',
})
export class AdminMessagesComponent {
  private readonly api = inject(AdminApiService);
  readonly store = inject(AdminScopeStore);

  /** Back to page 1 whenever the scope changes. */
  readonly page = linkedSignal<AdminScopeValue, number>({ source: this.store.scope, computation: () => 1 });
  readonly data = signal<Paged<SentMessage> | null>(null);
  readonly error = signal<string | null>(null);
  readonly loading = signal(false);
  readonly composeTarget = signal<ComposeTarget | null>(null);

  readonly pages = computed(() => {
    const result = this.data();
    return result !== null && result.pageSize > 0 ? Math.ceil(result.total / result.pageSize) : 0;
  });

  /** Bumped after a send, so the list reloads even when the page is already 1. */
  private readonly version = signal(0);
  private requestId = 0;

  constructor() {
    effect(() => {
      const scope = this.store.scope();
      const page = this.page();
      this.version(); // dependency only: a send reloads the list
      untracked(() => void this.load(scope, page));
    });
  }

  go(delta: number): void {
    this.page.set(this.page() + delta);
  }

  /** The scope bar's «رسالة للكل» and the «رسالة جديدة» button share this. */
  newMessage(): void {
    const scope = this.store.scope();
    const me = this.store.me();
    if (scope === 'none' || me === null) {
      return;
    }
    if (scope === 'all') {
      this.composeTarget.set(this.store.isSuperAdmin() ? { kind: 'all' } : { kind: 'pick-group', groups: me.groups });
      return;
    }
    const group = me.groups.find(g => g.id === scope);
    if (group !== undefined) {
      this.composeTarget.set({ kind: 'group', id: group.id, name: group.name });
    }
  }

  onSent(): void {
    this.page.set(1);
    this.version.update(v => v + 1);
  }

  targetLabel(message: SentMessage): string {
    switch (message.target) {
      case 'user':
        return `لـ ${message.toName ?? ''}`;
      case 'group':
        return `كل أعضاء «${message.groupName ?? ''}»`;
      case 'all':
        return 'كل المستخدمين';
    }
  }

  dayLabel(message: SentMessage): string {
    return relativeDay(message.createdAt, this.store.today());
  }

  /** Answers for an older request are dropped, so a slow page never overwrites a newer one. */
  private async load(scope: AdminScopeValue, page: number): Promise<void> {
    const id = ++this.requestId;
    this.loading.set(true);
    const result = await this.api.sentMessages(scope, page);
    if (id !== this.requestId) {
      return;
    }
    this.loading.set(false);
    if (result.ok) {
      this.data.set(result.value);
      this.error.set(null);
    } else {
      this.data.set(null);
      this.error.set(authErrorText(result.error));
    }
  }
}
