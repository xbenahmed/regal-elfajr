import { TestBed } from '@angular/core/testing';
import { ThemeService } from '../../core/theme.service';
import { ThemeToggleComponent } from './theme-toggle.component';

describe('ThemeToggleComponent', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  it('starts in light by default and toggles light <-> dark with aria-pressed', () => {
    TestBed.configureTestingModule({ imports: [ThemeToggleComponent] });
    const theme = TestBed.inject(ThemeService);

    const fixture = TestBed.createComponent(ThemeToggleComponent);
    fixture.detectChanges();
    const button = fixture.nativeElement.querySelector('button') as HTMLButtonElement;
    expect(theme.setting()).toBe('light');
    expect(button.getAttribute('aria-pressed')).toBe('true');

    button.click();
    fixture.detectChanges();
    expect(theme.setting()).toBe('dark');
    expect(button.getAttribute('aria-pressed')).toBe('false');

    button.click();
    fixture.detectChanges();
    expect(theme.setting()).toBe('light');
    expect(button.getAttribute('aria-pressed')).toBe('true');
  });
});
