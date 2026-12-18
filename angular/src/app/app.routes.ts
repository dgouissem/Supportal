import { authGuard, permissionGuard } from '@abp/ng.core';
import { Routes } from '@angular/router';

const secured = [authGuard, permissionGuard];

export const appRoutes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    canActivate: secured,
    data: { requiredPolicy: 'Supportal.Dashboard' },
    loadComponent: () => import('./features/dashboard/dashboard.component').then(m => m.DashboardComponent),
  },
  {
    path: 'explorer',
    canActivate: secured,
    data: { requiredPolicy: 'Supportal.Records.View' },
    loadComponent: () => import('./features/explorer/explorer.component').then(m => m.ExplorerComponent),
  },
  {
    path: 'queries',
    canActivate: secured,
    data: { requiredPolicy: 'Supportal.Queries.Execute' },
    loadComponent: () => import('./features/queries/query-catalog.component').then(m => m.QueryCatalogComponent),
  },
  {
    path: 'corrections',
    canActivate: secured,
    data: { requiredPolicy: 'Supportal.DataCorrection' },
    loadComponent: () => import('./features/corrections/corrections.component').then(m => m.CorrectionsComponent),
  },
  {
    path: 'approvals',
    canActivate: secured,
    data: { requiredPolicy: 'Supportal.DataCorrection.Approve' },
    loadComponent: () => import('./features/approvals/approvals.component').then(m => m.ApprovalsComponent),
  },
  {
    path: 'audit',
    canActivate: secured,
    data: { requiredPolicy: 'Supportal.AuditLogs' },
    loadComponent: () => import('./features/audit/audit-logs.component').then(m => m.AuditLogsComponent),
  },
  {
    path: 'admin/contexts',
    canActivate: secured,
    data: { requiredPolicy: 'Supportal.DatabaseContexts.Manage' },
    loadComponent: () => import('./features/admin/contexts.component').then(m => m.ContextsComponent),
  },
  {
    path: 'admin/contexts/:id',
    canActivate: secured,
    data: { requiredPolicy: 'Supportal.DatabaseContexts.Manage' },
    loadComponent: () => import('./features/admin/context-detail.component').then(m => m.ContextDetailComponent),
  },
  {
    path: 'admin/metadata',
    canActivate: secured,
    data: { requiredPolicy: 'Supportal.Metadata.Manage' },
    loadComponent: () => import('./features/admin/metadata.component').then(m => m.MetadataComponent),
  },
  {
    path: 'admin/queries',
    canActivate: secured,
    data: { requiredPolicy: 'Supportal.Queries.Manage || Supportal.Queries.Approve' },
    loadComponent: () => import('./features/admin/query-admin.component').then(m => m.QueryAdminComponent),
  },
  {
    path: 'admin/safety',
    canActivate: secured,
    data: { requiredPolicy: 'Supportal.Configuration.Safety || Supportal.Configuration.RiskPolicies || Supportal.Configuration.Providers' },
    loadComponent: () => import('./features/admin/safety.component').then(m => m.SafetyComponent),
  },
  {
    path: 'account',
    loadChildren: () => import('@abp/ng.account').then(m => m.createRoutes()),
  },
  {
    path: 'identity',
    loadChildren: () => import('@abp/ng.identity').then(m => m.createRoutes()),
  },
  {
    path: 'setting-management',
    loadChildren: () => import('@abp/ng.setting-management').then(m => m.createRoutes()),
  },
];
