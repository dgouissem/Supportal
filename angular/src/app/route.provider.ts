import { RoutesService, eLayoutType } from '@abp/ng.core';
import { NavItemsService } from '@abp/ng.theme.shared';
import { inject, provideAppInitializer } from '@angular/core';
import { ContextSelectorComponent } from './shared/context-selector.component';

const ADMIN = '::Menu:Administration';

export const APP_ROUTE_PROVIDER = [
  provideAppInitializer(() => {
    const routes = inject(RoutesService);
    routes.add([
      { path: '/', name: '::Menu:Dashboard', iconClass: 'fas fa-chart-line', order: 1, layout: eLayoutType.application, requiredPolicy: 'Supportal.Dashboard' },
      { path: '/explorer', name: '::Menu:DataExplorer', iconClass: 'fas fa-table', order: 2, layout: eLayoutType.application, requiredPolicy: 'Supportal.Records.View' },
      { path: '/queries', name: '::Menu:QueryCatalog', iconClass: 'fas fa-search', order: 3, layout: eLayoutType.application, requiredPolicy: 'Supportal.Queries.Execute' },
      { path: '/corrections', name: '::Menu:DataCorrections', iconClass: 'fas fa-pen', order: 4, layout: eLayoutType.application, requiredPolicy: 'Supportal.DataCorrection' },
      { path: '/approvals', name: '::Menu:Approvals', iconClass: 'fas fa-user-check', order: 5, layout: eLayoutType.application, requiredPolicy: 'Supportal.DataCorrection.Approve' },
      { path: '/audit', name: '::Menu:AuditLogs', iconClass: 'fas fa-history', order: 6, layout: eLayoutType.application, requiredPolicy: 'Supportal.AuditLogs' },
      { name: ADMIN, iconClass: 'fas fa-cogs', order: 7, layout: eLayoutType.application },
      { path: '/admin/contexts', name: '::Menu:DatabaseContexts', parentName: ADMIN, order: 1, layout: eLayoutType.application, requiredPolicy: 'Supportal.DatabaseContexts.Manage' },
      { path: '/admin/metadata', name: '::Menu:Metadata', parentName: ADMIN, order: 2, layout: eLayoutType.application, requiredPolicy: 'Supportal.Metadata.Manage' },
      { path: '/admin/queries', name: '::Menu:QueryManagement', parentName: ADMIN, order: 3, layout: eLayoutType.application, requiredPolicy: 'Supportal.Queries.Manage || Supportal.Queries.Approve' },
      { path: '/admin/safety', name: '::Menu:Safety', parentName: ADMIN, order: 4, layout: eLayoutType.application, requiredPolicy: 'Supportal.Configuration.Safety || Supportal.Configuration.RiskPolicies || Supportal.Configuration.Providers' },
    ]);

    inject(NavItemsService).addItems([
      { id: 'Supportal.ContextSelector', component: ContextSelectorComponent, order: 1, requiredPolicy: 'Supportal.DatabaseContexts.Select' },
    ]);
  }),
];
