import { ApplicationConfig, provideBrowserGlobalErrorListeners, provideZonelessChangeDetection } from '@angular/core';
import { provideRouter, withComponentInputBinding, withInMemoryScrolling } from '@angular/router';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { providePrimeNG } from 'primeng/config';
import Aura from '@primeuix/themes/aura';
import { definePreset } from '@primeuix/themes';

import { routes } from './app.routes';
import { devAuthInterceptor } from './core/dev-auth.interceptor';
import { workspaceInterceptor } from './core/workspace.interceptor';

const workspaceColors = {
  primary: {
    color: 'var(--pf-action)',
    contrastColor: 'var(--pf-on-action)',
    hoverColor: 'var(--pf-action-hover)',
    activeColor: 'var(--pf-action-pressed)'
  },
  highlight: {
    background: 'var(--pf-selection)',
    focusBackground: 'var(--pf-selection)',
    color: 'var(--pf-action)',
    focusColor: 'var(--pf-action)'
  },
  text: {
    color: 'var(--pf-text)',
    hoverColor: 'var(--pf-text)',
    mutedColor: 'var(--pf-muted)',
    hoverMutedColor: 'var(--pf-text)'
  },
  content: {
    background: 'var(--pf-surface)',
    hoverBackground: 'var(--pf-elevated)',
    borderColor: 'var(--pf-border)',
    color: 'var(--pf-text)',
    hoverColor: 'var(--pf-text)'
  },
  formField: {
    background: 'var(--pf-surface)',
    borderColor: 'var(--pf-control-border)',
    hoverBorderColor: 'var(--pf-text)',
    focusBorderColor: 'var(--pf-focus)',
    color: 'var(--pf-text)',
    placeholderColor: 'var(--pf-muted)'
  }
};

const ProductOsPreset = definePreset(Aura, {
  primitive: {
    borderRadius: { md: 'var(--pf-radius-control)', lg: 'var(--pf-radius-panel)' }
  },
  semantic: {
    focusRing: {
      width: '2px',
      style: 'solid',
      color: 'var(--pf-focus)',
      offset: '3px',
      shadow: 'none'
    },
    colorScheme: { light: workspaceColors, dark: workspaceColors }
  }
});

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZonelessChangeDetection(),
    provideRouter(
      routes,
      withComponentInputBinding(),
      withInMemoryScrolling({ scrollPositionRestoration: 'top', anchorScrolling: 'enabled' })
    ),
    provideHttpClient(withFetch(), withInterceptors([devAuthInterceptor, workspaceInterceptor])),
    providePrimeNG({
      theme: {
        preset: ProductOsPreset,
        options: {
          darkModeSelector: '.app-dark',
          cssLayer: { name: 'primeng', order: 'theme, base, primeng' }
        }
      },
      ripple: false
    })
  ]
};
