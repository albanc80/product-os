import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { WorkspaceStore } from './workspace.store';

/**
 * Attaches the active workspace id as the `X-Workspace-Id` header on same-origin API calls, so the
 * server scopes register data to the workspace the product manager is currently in. When no
 * workspace is active ("All workspaces"), the header is omitted and the server returns data across
 * every workspace.
 *
 * Workspace-management calls (`/api/workspaces`) are intentionally left unscoped — the header is
 * harmless there but the list must never be filtered by the active workspace.
 */
export const workspaceInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api') || req.url.startsWith('/api/workspaces')) {
    return next(req);
  }
  const activeId = inject(WorkspaceStore).activeWorkspaceId();
  if (!activeId) {
    return next(req);
  }
  return next(req.clone({ setHeaders: { 'X-Workspace-Id': activeId } }));
};
