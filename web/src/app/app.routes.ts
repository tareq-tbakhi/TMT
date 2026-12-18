import { Routes } from '@angular/router';
import { autoLoginPartialRoutesGuard } from 'angular-auth-oidc-client';
import { Roles, organizationManagers, staffRoles } from './core/auth/roles';
import { roleGuard } from './core/auth/role.guard';

const staff = [autoLoginPartialRoutesGuard, roleGuard(staffRoles)];

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  {
    path: 'dashboard',
    canActivate: staff,
    loadComponent: () => import('./features/dashboard/dashboard-page').then((m) => m.DashboardPage),
  },
  {
    path: 'organizations',
    canActivate: staff,
    loadComponent: () => import('./features/organizations/organizations-page').then((m) => m.OrganizationsPage),
  },
  {
    path: 'organizations/new',
    canActivate: [autoLoginPartialRoutesGuard, roleGuard(organizationManagers)],
    loadComponent: () => import('./features/organizations/register-organization-page').then((m) => m.RegisterOrganizationPage),
  },
  {
    path: 'approvals',
    canActivate: [autoLoginPartialRoutesGuard, roleGuard([Roles.eocSupervisor])],
    loadComponent: () => import('./features/organizations/approvals-page').then((m) => m.ApprovalsPage),
  },
  {
    path: 'profile',
    canActivate: staff,
    loadComponent: () => import('./features/profile/profile-page').then((m) => m.ProfilePage),
  },
  {
    path: 'users',
    canActivate: staff,
    data: { message: 'common.comingSoon' },
    loadComponent: () => import('./features/message-page').then((m) => m.MessagePage),
  },
  { path: 'incidents', redirectTo: 'dashboard' },
  {
    path: 'forbidden',
    data: { message: 'common.forbidden' },
    loadComponent: () => import('./features/message-page').then((m) => m.MessagePage),
  },
  { path: '**', redirectTo: 'dashboard' },
];
