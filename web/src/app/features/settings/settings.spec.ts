import { describe, it, expect, beforeEach, vi } from 'vitest';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { Settings } from './settings';
import { Api } from '../../core/api.service';
import { AssistantConfig, AssistantStatus } from '../../core/models';

/**
 * Settings screen tests. The component reads the assistant status in its constructor and — because
 * the default dev identity is Admin — loads the assistant connection settings via an effect, so we
 * substitute a stub Api for both. The theme/settings/identity services are providedIn:'root' and
 * resolve against jsdom's localStorage; matchMedia is absent in jsdom but the ThemeService guards it.
 */
describe('Settings', () => {
  const status: AssistantStatus = {
    configured: false,
    provider: 'none',
    model: null,
    message: 'AI assistant is not configured.'
  };

  const config: AssistantConfig = {
    provider: 'none',
    endpoint: null,
    deployment: null,
    apiKeySet: false,
    temperature: 0.2,
    maxOutputTokens: 800,
    appliesOnRestart: false,
    managedExternally: false,
    providers: [
      { id: 'none', label: 'Disabled', defaultEndpoint: null, editableEndpoint: false, keyMode: 'none',
        supportsTemperature: false },
      { id: 'openai', label: 'OpenAI', defaultEndpoint: 'https://api.openai.com/v1',
        editableEndpoint: false, keyMode: 'required', supportsTemperature: false }
    ]
  };

  const listModels = vi.fn<Api['assistantModels']>(() => of({
    models: [{ id: 'example-chat', name: 'Example Chat' }],
    truncated: false
  }));

  beforeEach(async () => {
    listModels.mockClear();
    const apiStub: Partial<Api> = {
      assistantStatus: () => of(status),
      assistantConfig: () => of(config),
      saveAssistantConfig: () => of(config),
      assistantModels: listModels
    };

    await TestBed.configureTestingModule({
      imports: [Settings],
      providers: [provideRouter([]), { provide: Api, useValue: apiStub as Api }]
    }).compileComponents();
  });

  it('creates', () => {
    const fixture = TestBed.createComponent(Settings);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('renders the three configuration sections', () => {
    const fixture = TestBed.createComponent(Settings);
    fixture.detectChanges();
    const headings = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll('h2')
    ).map((h) => h.textContent?.trim());
    expect(headings).toContain('Insights AI agent');
    expect(headings).toContain('Profile');
    expect(headings).toContain('Appearance');
  });

  it('surfaces the offline status from the assistant', () => {
    const fixture = TestBed.createComponent(Settings);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('.banner-warn')?.textContent).toContain('offline mode');
  });

  it('shows the Admin-only assistant connection panel for an Admin identity', () => {
    const fixture = TestBed.createComponent(Settings);
    fixture.detectChanges();
    const headings = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll('h2')
    ).map((h) => h.textContent?.trim());
    expect(headings).toContain('Assistant connection');
  });

  it('lists models with the draft key and fills the selected model ID', () => {
    const fixture = TestBed.createComponent(Settings);
    fixture.detectChanges();
    const root: HTMLElement = fixture.nativeElement;
    const provider = root.querySelector<HTMLSelectElement>('#cfg-provider')!;
    provider.value = 'openai';
    provider.dispatchEvent(new Event('change', { bubbles: true }));
    fixture.detectChanges();
    const key = root.querySelector<HTMLInputElement>('#cfg-key')!;
    key.value = 'test-draft-key';
    key.dispatchEvent(new Event('input', { bubbles: true }));
    expect(listModels).not.toHaveBeenCalled();
    const list = Array.from(root.querySelectorAll('button')).find(button => button.textContent?.trim() === 'List models');
    list!.click();
    fixture.detectChanges();
    expect(listModels).toHaveBeenCalledWith(expect.objectContaining({
      provider: 'openai', apiKey: 'test-draft-key', deployment: ''
    }));
    const models = root.querySelector<HTMLSelectElement>('#cfg-model-choice')!;
    models.value = 'example-chat';
    models.dispatchEvent(new Event('change', { bubbles: true }));
    fixture.detectChanges();
    expect(root.querySelector<HTMLInputElement>('#cfg-deployment')?.value).toBe('example-chat');
    key.value = 'different-draft-key';
    key.dispatchEvent(new Event('input', { bubbles: true }));
    fixture.detectChanges();
    expect(root.querySelector('#cfg-model-choice')).toBeNull();
  });
});
