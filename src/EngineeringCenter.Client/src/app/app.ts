import { Component, inject } from '@angular/core';
import { AsyncPipe } from '@angular/common';
import { RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from './services/auth.services';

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
  loggedIn$ = this.auth.isLoggedIn();

  get role(): string { return localStorage.getItem('role') ?? ''; }
  get fullName(): string { return localStorage.getItem('fullName') || localStorage.getItem('username') || ''; }
  get orgName(): string { return localStorage.getItem('orgName') ?? ''; }

  get navItems(): NavItem[] {
    if (this.role === 'SuperAdmin') {
      return [{ path: '/organizations', label: 'المؤسسات', icon: '🏢' }];
    }
    const items: NavItem[] = [
      { path: '/dashboard', label: 'الرئيسية', icon: '📊' },
      { path: '/devices', label: 'الأجهزة', icon: '🩺' },
      { path: '/companies', label: 'الشركات', icon: '🏭' }
    ];
    if (this.role === 'Admin') items.push({ path: '/admin', label: 'الإدارة', icon: '⚙️' });
    return items;
  }

  logout() { this.auth.logout(); }
}
