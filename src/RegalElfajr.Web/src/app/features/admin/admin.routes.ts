import { Routes } from '@angular/router';

export const ADMIN_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./admin.component').then(m => m.AdminComponent),
    children: [
      {
        path: '',
        title: 'نظرة عامة · الأدمن',
        loadComponent: () => import('./overview/overview.component').then(m => m.OverviewComponent),
      },
      {
        path: 'users',
        title: 'المستخدمين · الأدمن',
        loadComponent: () => import('./users/users.component').then(m => m.UsersComponent),
      },
      {
        path: 'users/:id',
        title: 'تقرير مستخدم · الأدمن',
        loadComponent: () => import('./user-report/user-report.component').then(m => m.UserReportComponent),
      },
      {
        path: 'groups',
        title: 'المجموعات · الأدمن',
        loadComponent: () => import('./groups/groups.component').then(m => m.AdminGroupsComponent),
      },
      {
        path: 'messages',
        title: 'الرسائل · الأدمن',
        loadComponent: () => import('./messages/messages.component').then(m => m.AdminMessagesComponent),
      },
      {
        path: 'rankings',
        title: 'لوحة الشرف · الأدمن',
        loadComponent: () => import('./rankings/rankings.component').then(m => m.AdminRankingsComponent),
      },
      {
        path: 'push',
        title: 'حالة الإشعارات · الأدمن',
        loadComponent: () => import('./push-status/push-status.component').then(m => m.AdminPushStatusComponent),
      },
    ],
  },
];
