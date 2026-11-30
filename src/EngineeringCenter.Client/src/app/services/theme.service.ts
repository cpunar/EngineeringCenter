import { Injectable } from '@angular/core';

// Light / dark mode, remembered per user on this device.
@Injectable({ providedIn: 'root' })
export class ThemeService {
  mode: 'light' | 'dark' = 'light';

  constructor() {
    let saved: string | null = null;
    try { saved = localStorage.getItem('theme'); } catch { /* ignore */ }
    const prefersDark = typeof matchMedia !== 'undefined' && matchMedia('(prefers-color-scheme: dark)').matches;
    this.apply(saved === 'dark' || saved === 'light' ? saved : (prefersDark ? 'dark' : 'light'));
  }

  toggle() { this.apply(this.mode === 'dark' ? 'light' : 'dark'); }

  private apply(m: 'light' | 'dark') {
    this.mode = m;
    document.documentElement.setAttribute('data-theme', m);
    try { localStorage.setItem('theme', m); } catch { /* ignore */ }
    window.dispatchEvent(new Event('themechange'));
  }
}
