import { describe, it, expect, beforeEach, vi } from 'vitest';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { Assistant } from './assistant';
import { Api } from '../../core/api.service';
import { RegistryStore } from '../../core/registry.store';
import { AssistantAnswer, AssistantStatus, LintFinding } from '../../core/models';

/**
 * Insights screen tests. The component hits the API in its constructor, so we
 * substitute a stub Api and a stub RegistryStore to keep the test hermetic and
 * focused on the graceful-degradation banner and the tab-triggered lint load.
 */
describe('Assistant', () => {
  const status: AssistantStatus = {
    configured: false,
    provider: 'none',
    model: null,
    message: 'AI assistant is not configured.'
  };

  const findings: LintFinding[] = [
    {
      rule: 'R2-component-no-owner',
      severity: 'Error',
      registerSlug: 'components',
      registerName: 'Components',
      entityId: '11111111-1111-1111-1111-111111111111',
      entityLabel: 'Customer Portal',
      message: 'No accountable owner.',
      hint: 'Assign an owner from the roster.'
    }
  ];

  let lintSpy: ReturnType<typeof vi.fn>;

  beforeEach(async () => {
    lintSpy = vi.fn().mockReturnValue(of(findings));
    const apiStub: Partial<Api> = {
      assistantStatus: () => of(status),
      assistantAsk: () => of<AssistantAnswer>({ answer: 'ok', citations: [], grounded: true }),
      assistantLint: lintSpy as unknown as Api['assistantLint']
    };
    const registryStub: Partial<RegistryStore> = { ensureLoaded: async () => {} };

    await TestBed.configureTestingModule({
      imports: [Assistant],
      providers: [
        provideRouter([]),
        { provide: Api, useValue: apiStub as Api },
        { provide: RegistryStore, useValue: registryStub as RegistryStore }
      ]
    }).compileComponents();
  });

  it('creates', () => {
    const fixture = TestBed.createComponent(Assistant);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('shows the offline banner when no model is configured', () => {
    const fixture = TestBed.createComponent(Assistant);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('.banner-warn')?.textContent).toContain('AI answers are offline');
  });

  it('runs the consistency check when its tab is selected', () => {
    const fixture = TestBed.createComponent(Assistant);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const tab = Array.from(el.querySelectorAll<HTMLButtonElement>('.tab-btn')).find((b) =>
      b.textContent?.includes('Consistency')
    );
    expect(tab).toBeTruthy();
    tab!.click();
    fixture.detectChanges();
    expect(lintSpy).toHaveBeenCalled();
  });
});
