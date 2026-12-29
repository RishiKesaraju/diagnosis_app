import { Routes } from '@angular/router';
import { authGuard, consentGuard, guestGuard } from './core/guards';
import { ShellComponent } from './layout/shell';

export const routes: Routes = [
  { path: 'login', canActivate: [guestGuard], title: 'Sign in · Wound AI',
    loadComponent: () => import('./pages/login/login').then(m => m.LoginPage) },
  { path: 'consent', canActivate: [consentGuard], title: 'Before you start · Wound AI',
    loadComponent: () => import('./pages/consent/consent').then(m => m.ConsentPage) },
  {
    path: '', component: ShellComponent, canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', title: 'Home · Wound AI', loadComponent: () => import('./pages/dashboard/dashboard').then(m => m.DashboardPage) },
      { path: 'check', title: 'New check · Wound AI', loadComponent: () => import('./pages/check/check').then(m => m.CheckPage) },
      { path: 'wound/:id', title: 'Wound · Wound AI', loadComponent: () => import('./pages/wound/wound').then(m => m.WoundPage) },
      { path: 'wound/:id/entry/:entryId', title: 'Result · Wound AI', loadComponent: () => import('./pages/result/result').then(m => m.ResultPage) },
      { path: 'wound/:id/chat', title: 'Assistant · Wound AI', loadComponent: () => import('./pages/chat/chat').then(m => m.ChatPage) },
      { path: 'account', title: 'Account · Wound AI', loadComponent: () => import('./pages/account/account').then(m => m.AccountPage) },
    ],
  },
  { path: '**', title: 'Not found · Wound AI', loadComponent: () => import('./pages/not-found/not-found').then(m => m.NotFoundPage) },
];
