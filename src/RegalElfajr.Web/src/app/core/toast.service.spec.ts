import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { ToastService } from './toast.service';

describe('ToastService', () => {
  afterEach(() => vi.useRealTimers());

  it('shows and auto-dismisses a message', () => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({});
    const toast = TestBed.inject(ToastService);

    toast.show('رسالة تجريبية', 2000);
    expect(toast.message()).toBe('رسالة تجريبية');

    vi.advanceTimersByTime(2000);
    expect(toast.message()).toBeNull();
  });

  it('dismisses manually', () => {
    TestBed.configureTestingModule({});
    const toast = TestBed.inject(ToastService);
    toast.show('خطأ', 0);
    expect(toast.message()).toBe('خطأ');
    toast.dismiss();
    expect(toast.message()).toBeNull();
  });

  it('triggers optional action and clears toast', () => {
    TestBed.configureTestingModule({});
    const toast = TestBed.inject(ToastService);
    const onAction = vi.fn();

    toast.show('يوجد تحديث جديد', 0, { label: 'تحديث', onAction });
    expect(toast.action()?.label).toBe('تحديث');

    toast.triggerAction();
    expect(onAction).toHaveBeenCalledTimes(1);
    expect(toast.message()).toBeNull();
    expect(toast.action()).toBeNull();
  });
});
