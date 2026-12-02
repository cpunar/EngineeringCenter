import { Component, OnInit, inject } from '@angular/core';
import { AsyncPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { API } from './api';
import { Router, RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';
import { DatePipe } from '@angular/common';
import { AuthService } from './services/auth.services';
import { ThemeService } from './services/theme.service';
import { session, roleLabel } from './services/session';
import { OfflineService } from './services/offline.service';

interface NavItem { path: string; label: string; icon: string; module?: string; management?: boolean; }

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, AsyncPipe, DatePipe],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App implements OnInit {
  private auth = inject(AuthService);
  private http = inject(HttpClient);
  private router = inject(Router);
  offline = inject(OfflineService);
  unread = 0;
  notifOpen = false;
  notifs: any[] = [];
  theme = inject(ThemeService);
  loggedIn$ = this.auth.isLoggedIn();

  get role(): string { return session.role; }
  get fullName(): string { return localStorage.getItem('fullName') || localStorage.getItem('username') || ''; }
  get orgName(): string { return localStorage.getItem('orgName') ?? ''; }

  // only what the platform owner switched on for this organization
  get navItems(): NavItem[] {
    return this.rawNav.filter(i => (!i.module || session.hasModule(i.module)) && !(i.management && session.isRestrictedIT));
  }

  private get rawNav(): NavItem[] {
    if (this.role === 'SuperAdmin') {
      return [{ path: '/organizations', label: 'المؤسسات', icon: '🏢' }];
    }
    if (session.isTechnician) {
      return [{ path: '/my-devices', label: 'أجهزتي', icon: '🛠️' }];
    }
    if (session.isVendor) {
      const v: NavItem[] = [{ path: '/vendor-home', label: 'الرئيسية', icon: '📊' }];
      if (['VendorIT', 'VendorManagement'].includes(this.role)) v.push({ path: '/admin', label: 'المستخدمون', icon: '👥' });
      if (['VendorIT', 'VendorManagement', 'TeamLead', 'FieldEngineer'].includes(this.role)) v.push({ path: '/tickets', label: 'التذاكر', icon: '🎫', module: 'tickets' });
      if (['VendorIT', 'VendorManagement', 'TeamLead'].includes(this.role)) v.push({ path: '/plans', label: 'الصيانة الدورية', icon: '🗓️', module: 'plans' });
      if (['VendorIT', 'VendorManagement'].includes(this.role)) v.push({ path: '/vendor-clients', label: 'العملاء', icon: '🤝', module: 'tickets' });
      if (['VendorIT', 'VendorManagement', 'TeamLead'].includes(this.role)) v.push({ path: '/teams', label: 'الفرق', icon: '🧑‍🔧', module: 'teams' });
      if (['VendorIT', 'VendorManagement'].includes(this.role)) v.push({ path: '/audit', label: 'سجل التدقيق', icon: '🧾', management: true });
      v.push({ path: '/inventory', label: 'المخزون', icon: '📦', module: 'inventory' });
      return v;
    }
    const items: NavItem[] = [
      { path: '/dashboard', label: 'الرئيسية', icon: '📊', module: 'dashboard', management: true },
      { path: '/devices', label: 'الأجهزة', icon: '🩺' },
      { path: '/requests', label: 'الطلبات', icon: '📝', module: 'requests', management: true },
      { path: '/fault-reports', label: 'البلاغات', icon: '🚨' },
      { path: '/technicians', label: 'الفنيون', icon: '👷' },
      { path: '/companies', label: 'الشركات', icon: '🏭', module: 'companies' },
      { path: '/vendor-tickets', label: 'الصيانة الخارجية', icon: '🔧', module: 'externalService', management: true }
    ];
    if (session.has('overview')) items.push({ path: '/contracts', label: 'العقود', icon: '📑', module: 'contracts', management: true });
    if (session.has('store')) items.push({ path: '/store', label: 'مخزن الكهنة', icon: '📦', module: 'store', management: true });
    if (session.canManageUsers) items.push({ path: '/admin', label: 'الإدارة', icon: '⚙️' });
    if (session.canSeeAudit) items.push({ path: '/audit', label: 'سجل التدقيق', icon: '🧾', management: true });
    return items;
  }

  get showBell(): boolean { return session.isHospitalStaff || ['VendorInventory', 'VendorManagement', 'TeamLead', 'FieldEngineer'].includes(session.role); }
  get roleName(): string { return roleLabel(this.role); }

  ngOnInit() {
    this.refreshModules();
    this.refreshUnread();
    setInterval(() => this.refreshUnread(), 60000);
  }
  // so a change by the platform owner shows up without logging in again
  refreshModules() {
    if (!localStorage.getItem('token') || session.role === 'SuperAdmin') return;
    this.http.get<any>(`${API}/account/modules`).subscribe({ next: r => { localStorage.setItem('modules', JSON.stringify(r.modules ?? r.Modules ?? [])); localStorage.setItem('separate', (r.separateDuties ?? r.SeparateDuties) ? '1' : '0'); }, error: () => {} });
  }
  refreshUnread() {
    if (!localStorage.getItem('token') || !this.showBell) { this.unread = 0; return; }
    this.http.get<any>(`${API}/notifications/unread-count`).subscribe({ next: r => this.unread = r.count ?? r.Count ?? 0, error: () => {} });
  }

  // the bell opens the latest notifications; clicking one goes to its page
  toggleNotifs() {
    this.notifOpen = !this.notifOpen;
    if (this.notifOpen) this.http.get<any[]>(`${API}/notifications`).subscribe({ next: n => this.notifs = n, error: () => {} });
  }
  openNotif(n: any) { this.notifOpen = false; if (n.linkPath) this.router.navigateByUrl(n.linkPath); }
  readAll() { this.http.post(`${API}/notifications/read-all`, {}).subscribe(() => { this.unread = 0; this.notifs = this.notifs.map(n => ({ ...n, isRead: true })); }); }

  logout() { this.auth.logout(); }
}
