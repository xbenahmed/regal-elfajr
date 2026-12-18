import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { version } from '../../../../package.json';
import { sacred } from '../../core/sacred-texts';
import { ArDigitsPipe } from '../../shared/ar-digits.pipe';
import { CreditComponent } from '../../shared/credit/credit.component';
import { RosetteComponent } from '../../shared/rosette/rosette.component';
import { ThemeToggleComponent } from '../../shared/theme-toggle/theme-toggle.component';

@Component({
  imports: [ArDigitsPipe, CreditComponent, RosetteComponent, RouterLink, ThemeToggleComponent],
  selector: 'app-about',
  styleUrl: './about.component.scss',
  templateUrl: './about.component.html',
})
export class AboutComponent {
  protected readonly appVersion = version;
  protected readonly hadith = sacred('hadith-mashaain');
}
