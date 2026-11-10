import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';
import { RegistryStore, LayerGroup } from './core/registry.store';
import { WorkspaceStore } from './core/workspace.store';
import { Workspace } from './core/models';

/**
 * Smoke test for the application shell. The real shell's constructor kicks off
 * RegistryStore.ensureLoaded() and WorkspaceStore.ensureLoaded() (which hit the API), so we
 * substitute stub stores to keep the component test hermetic and focused on shell rendering.
 */
describe('App', () => {
  const workspaces = signal<Workspace[]>([]);
  const activeWorkspaceId = signal<string | null>(null);

  beforeEach(async () => {
    workspaces.set([]);
    activeWorkspaceId.set(null);
    const registryStub: Partial<RegistryStore> = {
      groupedByLayer: signal<LayerGroup[]>([]),
      loaded: signal(true),
      failed: signal(false),
      ensureLoaded: async () => {},
    };

    const workspaceStub: Partial<WorkspaceStore> = {
      workspaces,
      activeWorkspaceId,
      active: signal<Workspace | null>(null),
      ensureLoaded: async () => {},
    };

    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([]),
        { provide: RegistryStore, useValue: registryStub as RegistryStore },
        { provide: WorkspaceStore, useValue: workspaceStub as WorkspaceStore },
      ],
    }).compileComponents();
  });

  it('creates the shell', () => {
    const fixture = TestBed.createComponent(App);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('renders the product brand', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('.brand-text')?.textContent).toContain('Product OS');
  });

  it('shows the persisted workspace when its options finish loading', () => {
    activeWorkspaceId.set('demo');
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    workspaces.set([{
      id: 'demo',
      name: 'Aurora demo',
      status: 'Active',
      isDeleted: false,
      createdAt: '2026-11-10T00:00:00Z'
    }]);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector<HTMLSelectElement>('[aria-label="Active workspace"]')?.value).toBe('demo');
  });
});
