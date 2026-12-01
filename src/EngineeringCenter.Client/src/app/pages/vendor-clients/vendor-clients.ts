import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { API } from '../../api';
import { session } from '../../services/session';

@Component({
  selector: 'app-vendor-clients',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './vendor-clients.html'
})
export class VendorClientsComponent implements OnInit {
  private http = inject(HttpClient);
  tab: 'clients' | 'jobs' | 'hours' = 'clients';
  clients: any[] = []; jobs: any[] = [];
  editing: any = null; jobEdit: any = null; redeem: any = null;
  hours = { start: '08:00', end: '16:00', days: 31, offsetHours: 2 };
  toast = '';
  readonly ruleText = ['تلقائي', 'يحتاج خطابًا من العميل', 'يحتاج موافقة المدير'];
  readonly kindText = ['عقد', 'عند الطلب', 'خارج المنصة'];
  readonly dayNames = ['الأحد', 'الاثنين', 'الثلاثاء', 'الأربعاء', 'الخميس', 'الجمعة', 'السبت'];

  get canHours() { return session.role === 'VendorIT'; }

  ngOnInit() { this.loadClients(); this.loadJobs(); this.loadHours(); }
  notify(m: string) { this.toast = m; setTimeout(() => this.toast = '', 3000); }
  err(e: any, fb: string) { return typeof e?.error === 'string' && e.error ? e.error : fb; }

  loadClients() { this.http.get<any[]>(`${API}/vendor-clients`).subscribe(c => this.clients = c); }
  loadJobs() { this.http.get<any[]>(`${API}/job-types`).subscribe(j => this.jobs = j); }
  loadHours() {
    this.http.get<any>(`${API}/vendor-settings`).subscribe(s => {
      const f = (m: number) => `${String(Math.floor(m / 60)).padStart(2, '0')}:${String(m % 60).padStart(2, '0')}`;
      this.hours = { start: f(s.workStartMinute), end: f(s.workEndMinute), days: s.workDays, offsetHours: s.utcOffsetMinutes / 60 };
    });
  }

  // ---- clients ----
  newClient() { this.editing = { id: null, name: '', activationRule: 0, letterExpiryDays: 14, defaultJobTypeId: null, notes: '', isActive: true }; }
  editClient(c: any) { this.editing = { id: c.id, name: c.name, activationRule: c.rule, letterExpiryDays: c.letterExpiryDays, defaultJobTypeId: c.defaultJobTypeId, notes: c.notes, isActive: c.isActive }; }
  saveClient() {
    const e = this.editing; if (!e.name?.trim()) return;
    const body = { name: e.name, activationRule: +e.activationRule, letterExpiryDays: +e.letterExpiryDays, defaultJobTypeId: e.defaultJobTypeId, notes: e.notes, isActive: e.isActive };
    const req = e.id ? this.http.put(`${API}/vendor-clients/${e.id}`, body) : this.http.post(`${API}/vendor-clients`, body);
    req.subscribe({ next: () => { this.editing = null; this.notify('تم الحفظ'); this.loadClients(); }, error: er => this.notify(this.err(er, 'تعذر الحفظ')) });
  }
  openRedeem() { this.redeem = { code: '', vendorClientId: null, newClientName: '' }; }
  doRedeem() {
    const r = this.redeem; if (!r.code?.trim()) return;
    this.http.post(`${API}/vendor-clients/redeem`, { code: r.code, vendorClientId: r.vendorClientId, newClientName: r.newClientName }).subscribe({
      next: () => { this.redeem = null; this.notify('تم الربط بالمستشفى'); this.loadClients(); }, error: er => this.notify(this.err(er, 'تعذر الربط')) });
  }
  unlink(c: any) {
    if (!confirm(`إنهاء الربط مع المستشفى «${c.hospitalName}»؟`)) return;
    this.http.post(`${API}/vendor-clients/${c.id}/unlink`, {}).subscribe({ next: () => this.loadClients(), error: er => this.notify(this.err(er, 'تعذر الإنهاء')) });
  }

  // ---- job types ----
  newJob() { this.jobEdit = { id: null, name: '', hours: 8, isActive: true }; }
  editJob(j: any) { this.jobEdit = { id: j.id, name: j.name, hours: j.timeLimitMinutes / 60, isActive: j.isActive }; }
  saveJob() {
    const e = this.jobEdit; if (!e.name?.trim() || !(+e.hours > 0)) return;
    const body = { name: e.name, timeLimitMinutes: Math.round(+e.hours * 60), isActive: e.isActive };
    const req = e.id ? this.http.put(`${API}/job-types/${e.id}`, body) : this.http.post(`${API}/job-types`, body);
    req.subscribe({ next: () => { this.jobEdit = null; this.notify('تم الحفظ'); this.loadJobs(); }, error: er => this.notify(this.err(er, 'تعذر الحفظ')) });
  }

  // ---- working hours ----
  hasDay(i: number) { return (this.hours.days & (1 << i)) !== 0; }
  toggleDay(i: number) { this.hours.days ^= (1 << i); }
  saveHours() {
    const m = (t: string) => { const [h, mm] = t.split(':').map(Number); return h * 60 + mm; };
    this.http.put(`${API}/vendor-settings`, { workStartMinute: m(this.hours.start), workEndMinute: m(this.hours.end), workDays: this.hours.days, utcOffsetMinutes: Math.round(+this.hours.offsetHours * 60) })
      .subscribe({ next: () => this.notify('تم حفظ ساعات العمل (تسري على التذاكر الجديدة)'), error: er => this.notify(this.err(er, 'تعذر الحفظ')) });
  }
}
