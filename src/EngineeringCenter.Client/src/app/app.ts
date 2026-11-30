import { Component, inject } from '@angular/core';
import { AsyncPipe } from '@angular/common';
import { RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from './services/auth.services';
import { ThemeService } from './services/theme.service';
import { session } from './services/session';

interface NavItem { path: string; label: string; icon: string; }

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, AsyncPipe],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App {
  private auth = inject(AuthService);
  theme = inject(ThemeService);
  loggedIn$ = this.auth.isLoggedIn();

  get role(): string { return session.role; }
  get fullName(): string { return localStorage.getItem('fullName') || localStorage.getItem('username') || ''; }
  get orgName(): string { return localStorage.getItem('orgName') ?? ''; }

  get navItems(): NavItem[] {
    if (this.role === 'SuperAdmin') {
      return [{ path: '/organizations', label: 'المؤسسات', icon: '🏢' }];
    }
    const items: NavItem[] = [
      { path: '/dashboard', label: 'الرئيسية', icon: '📊' },
      { path: '/devices', label: 'الأجهزة', icon: '🩺' },
      { path: '/requests', label: 'الطلبات', icon: '📝' },
      { path: '/companies', label: 'الشركات', icon: '🏭' }
    ];
    if (session.has('overview')) items.push({ path: '/contracts', label: 'العقود', icon: '📑' });
    if (session.has('store')) items.push({ path: '/store', label: 'مخزن الكهنة', icon: '📦' });
    if (session.isAdmin) items.push({ path: '/admin', label: 'الإدارة', icon: '⚙️' });
    return items;
  }

  logout() { this.auth.logout(); }
}
