import { TestBed } from '@angular/core/testing';
import { GroupsService } from '../../../core/groups.service';
import type { MyGroup } from '../../../core/models';
import { CreateGroupDialogComponent } from './create-group-dialog.component';

function createdGroup(name = 'شلة الفجر'): MyGroup {
  return {
    id: 'g1',
    name,
    kind: 'friends',
    place: 'المعادي',
    inviteCode: 'FJR-7K2MQ',
    memberCount: 1,
    admins: ['أحمد'],
    fajrMosqueToday: 0,
    joinedAt: '2026-12-18T12:00:00Z',
    isAdmin: true,
  };
}

describe('CreateGroupDialogComponent', () => {
  let groups: { create: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    groups = { create: vi.fn() };
    HTMLDialogElement.prototype.showModal = function () {
      this.setAttribute('open', '');
    };
    HTMLDialogElement.prototype.close = function () {
      this.removeAttribute('open');
      this.dispatchEvent(new Event('close'));
    };

    TestBed.configureTestingModule({
      imports: [CreateGroupDialogComponent],
      providers: [{ provide: GroupsService, useValue: groups }],
    });
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('validates empty/short name before calling GroupsService.create', () => {
    const fixture = TestBed.createComponent(CreateGroupDialogComponent);
    fixture.detectChanges();
    fixture.componentInstance.open();
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    expect(groups.create).not.toHaveBeenCalled();
    expect(fixture.nativeElement.querySelector('#create-group-name-error')?.textContent).toContain('اكتب اسم المجموعة.');
  });

  it('renders success state with invite link, WhatsApp link, copy, and share fallback', async () => {
    groups.create.mockResolvedValue({ ok: true, value: createdGroup() });
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    Object.defineProperty(navigator, 'share', { value: undefined, configurable: true });

    const fixture = TestBed.createComponent(CreateGroupDialogComponent);
    fixture.detectChanges();
    const emitted: MyGroup[] = [];
    fixture.componentInstance.createdGroup.subscribe(g => emitted.push(g));
    fixture.componentInstance.open();
    fixture.detectChanges();

    const nameInput = fixture.nativeElement.querySelector('#create-group-name') as HTMLInputElement;
    nameInput.value = 'شلة الفجر';
    nameInput.dispatchEvent(new Event('input'));
    (fixture.nativeElement.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));

    await fixture.whenStable();
    fixture.detectChanges();

    expect(groups.create).toHaveBeenCalledWith({ name: 'شلة الفجر', kind: 'friends', place: null });
    expect(emitted).toHaveLength(1);
    expect(fixture.nativeElement.querySelector('.link-box')?.textContent).toContain('/join/FJR-7K2MQ');

    const wa = fixture.nativeElement.querySelector('a.btn-wa') as HTMLAnchorElement;
    expect(wa.href).toContain('https://wa.me/?text=');

    const buttons = Array.from(fixture.nativeElement.querySelectorAll('.share-actions button')) as HTMLButtonElement[];
    buttons[1].click(); // Share -> falls back to clipboard when navigator.share is missing
    await fixture.whenStable();
    fixture.detectChanges();

    expect(writeText).toHaveBeenCalledWith(`${window.location.origin}/join/FJR-7K2MQ`);
    expect(fixture.nativeElement.querySelector('.copied')?.textContent).toContain('اتنسخ اللينك');
  });
});
