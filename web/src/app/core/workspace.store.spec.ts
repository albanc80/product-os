import { describe, it, expect, beforeEach, vi } from 'vitest';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { WorkspaceStore } from './workspace.store';
import { Api } from './api.service';
import { Workspace } from './models';

/**
 * Unit tests for the WorkspaceStore. The store loads the active-workspace list from the Api and
 * persists the selected id to localStorage (read back by the HTTP interceptor). We substitute a stub
 * Api and clear localStorage between tests so persistence assertions stay isolated.
 */
describe('WorkspaceStore', () => {
  const STORAGE_KEY = 'productos.workspace';

  const ws = (id: string, name: string): Workspace => ({
    id,
    name,
    status: 'Active',
    isDeleted: false,
    createdAt: '2026-01-01T00:00:00Z'
  });

  const list: Workspace[] = [ws('a', 'Alpha'), ws('b', 'Bravo')];

  function make(apiOverrides: Partial<Api> = {}): WorkspaceStore {
    const apiStub: Partial<Api> = {
      workspaces: () => of(list),
      ...apiOverrides
    };
    TestBed.configureTestingModule({
      providers: [WorkspaceStore, { provide: Api, useValue: apiStub as Api }]
    });
    return TestBed.inject(WorkspaceStore);
  }

  beforeEach(() => {
    localStorage.clear();
    TestBed.resetTestingModule();
  });

  it('loads workspaces once and exposes them', async () => {
    const workspaces = vi.fn(() => of(list));
    const store = make({ workspaces });

    await store.ensureLoaded();
    await store.ensureLoaded();

    expect(store.workspaces()).toEqual(list);
    expect(store.loaded()).toBe(true);
    expect(store.hasMultiple()).toBe(true);
    expect(workspaces).toHaveBeenCalledTimes(1);
  });

  it('persists the active id to localStorage and resolves the active workspace', async () => {
    const store = make();
    await store.ensureLoaded();

    store.setActive('a');

    expect(localStorage.getItem(STORAGE_KEY)).toBe('a');
    expect(store.activeWorkspaceId()).toBe('a');
    expect(store.active()?.name).toBe('Alpha');
  });

  it('clears the persisted id when switching to the all-workspaces view', async () => {
    localStorage.setItem(STORAGE_KEY, 'a');
    const store = make();
    await store.ensureLoaded();

    store.setActive(null);

    expect(localStorage.getItem(STORAGE_KEY)).toBeNull();
    expect(store.activeWorkspaceId()).toBeNull();
    expect(store.active()).toBeNull();
  });

  it('drops a stale persisted id that no longer exists on load', async () => {
    localStorage.setItem(STORAGE_KEY, 'gone');
    const store = make();

    await store.ensureLoaded();

    expect(store.activeWorkspaceId()).toBeNull();
    expect(localStorage.getItem(STORAGE_KEY)).toBeNull();
  });
});
