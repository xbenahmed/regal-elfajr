import { Routes, UrlSegment } from '@angular/router';
import { adminOnly, guestOnly, landingRedirect, passwordChange, signedIn } from './core/auth.guards';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: 'رجال الفجر',
    canActivate: [landingRedirect],
    loadComponent: () => import('./features/landing/landing.component').then(m => m.LandingComponent),
  },
  {
    path: 'welcome',
    title: 'رجال الفجر',
    loadComponent: () => import('./features/landing/landing.component').then(m => m.LandingComponent),
  },
  {
    path: 'start',
    title: 'يلا نبدأ · رجال الفجر',
    loadComponent: () => import('./features/onboarding/onboarding.component').then(m => m.OnboardingComponent),
  },
  {
    path: 'about',
    title: 'عن التطبيق · رجال الفجر',
    loadComponent: () => import('./features/about/about.component').then(m => m.AboutComponent),
  },
  {
    path: 'accepted',
    title: 'تقبّل الله · رجال الفجر',
    loadComponent: () => import('./features/accepted/accepted.component').then(m => m.AcceptedComponent),
  },
  {
    path: 'login',
    title: 'دخول · رجال الفجر',
    canActivate: [guestOnly],
    loadComponent: () => import('./features/auth/login/login.component').then(m => m.LoginComponent),
  },
  {
    path: 'register',
    title: 'احفظ تقدّمك · رجال الفجر',
    canActivate: [guestOnly],
    loadComponent: () => import('./features/auth/register/register.component').then(m => m.RegisterComponent),
  },
  {
    path: 'recover',
    title: 'نسيت كلمة السر · رجال الفجر',
    canActivate: [guestOnly],
    loadComponent: () => import('./features/auth/recover/recover.component').then(m => m.RecoverComponent),
  },
  {
    path: 'account/password',
    title: 'غيّر كلمة السر · رجال الفجر',
    canActivate: [signedIn],
    loadComponent: () =>
      import('./features/account/change-password/change-password.component').then(m => m.ChangePasswordComponent),
  },
  {
    path: 'account/delete',
    title: 'حذف الحساب · رجال الفجر',
    canActivate: [signedIn],
    loadComponent: () =>
      import('./features/account/delete-account/delete-account.component').then(m => m.DeleteAccountComponent),
  },
  {
    path: 'messages',
    title: 'الرسائل · رجال الفجر',
    canActivate: [signedIn],
    loadComponent: () => import('./features/messages/messages.component').then(m => m.MessagesComponent),
  },
  {
    path: 'join/:code',
    title: 'انضم لمجموعة · رجال الفجر',
    loadComponent: () => import('./features/groups/join-link/join-link.component').then(m => m.JoinLinkComponent),
  },
  {
    path: 'admin',
    canActivate: [adminOnly],
    loadChildren: () => import('./features/admin/admin.routes').then(m => m.ADMIN_ROUTES),
  },
  {
    path: '',
    loadComponent: () => import('./shared/tab-layout/tab-layout.component').then(m => m.TabLayoutComponent),
    canActivateChild: [passwordChange],
    children: [
      {
        path: 'today',
        title: 'اليوم · رجال الفجر',
        loadComponent: () => import('./features/today/today.component').then(m => m.TodayComponent),
      },
      {
        path: 'azkar',
        title: 'الأذكار · رجال الفجر',
        loadComponent: () => import('./features/azkar/azkar.component').then(m => m.AzkarComponent),
      },
      {
        path: 'azkar/:period',
        title: 'الأذكار · رجال الفجر',
        canMatch: [(_route: unknown, segments: UrlSegment[]) => ['am', 'pm'].includes(segments[1]?.path ?? '')],
        loadComponent: () => import('./features/azkar/azkar.component').then(m => m.AzkarComponent),
      },
      {
        path: 'progress',
        title: 'تقدّمي · رجال الفجر',
        loadComponent: () => import('./features/progress/progress.component').then(m => m.ProgressComponent),
      },
      {
        path: 'groups',
        title: 'مجموعتي · رجال الفجر',
        loadComponent: () => import('./features/groups/groups.component').then(m => m.GroupsComponent),
      },
      {
        path: 'groups/honor',
        title: 'لوحة الشرف · رجال الفجر',
        loadComponent: () => import('./features/honor/honor.component').then(m => m.HonorComponent),
      },
      {
        path: 'honor',
        pathMatch: 'full',
        redirectTo: 'groups/honor',
      },
      {
        path: 'account',
        title: 'حسابي · رجال الفجر',
        loadComponent: () => import('./features/account/account.component').then(m => m.AccountComponent),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
