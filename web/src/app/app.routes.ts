import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  {
    path: 'dashboard',
    title: 'Dashboard · Product OS',
    loadComponent: () =>
      import('./features/dashboard/dashboard').then((m) => m.Dashboard)
  },
  {
    path: 'gaps',
    title: 'Gaps & Ownership · Product OS',
    loadComponent: () => import('./features/gaps/gaps').then((m) => m.Gaps)
  },
  {
    path: 'assistant',
    title: 'Insights · Product OS',
    loadComponent: () =>
      import('./features/assistant/assistant').then((m) => m.Assistant)
  },
  {
    path: 'people',
    title: 'People · Product OS',
    loadComponent: () => import('./features/people/people').then((m) => m.People)
  },
  {
    path: 'okrs',
    title: 'OKRs · Product OS',
    loadComponent: () => import('./features/okrs/okrs').then((m) => m.Okrs)
  },
  {
    path: 'search',
    title: 'Search · Product OS',
    loadComponent: () => import('./features/search/search').then((m) => m.Search)
  },
  {
    path: 'import',
    title: 'Import Workbook · Product OS',
    loadComponent: () => import('./features/import/import').then((m) => m.Import)
  },
  {
    path: 'r/:slug',
    title: 'Register · Product OS',
    loadComponent: () =>
      import('./features/registers/register-grid').then((m) => m.RegisterGrid)
  },
  {
    path: 'r/:slug/:id',
    title: 'Record · Product OS',
    loadComponent: () =>
      import('./features/registers/record-detail').then((m) => m.RecordDetail)
  },
  {
    path: 'workspaces',
    title: 'Workspaces · Product OS',
    loadComponent: () =>
      import('./features/workspaces/workspaces').then((m) => m.Workspaces)
  },
  {
    path: 'settings',
    title: 'Settings · Product OS',
    loadComponent: () => import('./features/settings/settings').then((m) => m.Settings)
  },
  {
    path: 'help',
    title: 'User guide · Product OS',
    loadComponent: () => import('./features/help/help').then((m) => m.Help)
  },
  { path: '**', redirectTo: 'dashboard' }
];
