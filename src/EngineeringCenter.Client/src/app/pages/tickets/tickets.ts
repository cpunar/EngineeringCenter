import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { API } from '../../api';
import { session } from '../../services/session';

@Component({
  selector: 'app-tickets',
  standalone: true,
  imports: [FormsModule, DatePipe, RouterLink],
  templateUrl: './tickets.html'
})
export class TicketsComponent implements OnInit {
  private http = inject(HttpClient);
  tickets: any[] = []; loaded = false; toast = '';
  status: number | '' = ''; overdueOnly = false; q = '';
  detail: any = null;                 // opened ticket
  creating: any = null;               // new ticket sheet
  sheet: any = null;                  // a small action sheet: { kind, ... }
  clients: any[] = []; jobTypes: any[] = []; engineers: any[] = [];

  readonly statusText = ['بانتظار الخطاب', 'بانتظار الموافقة', 'مطلوبة', 'مُسندة', 'تم الفحص', 'بانتظار قطعة', 'تم الإصلاح', 'تم التركيب والتشغيل', 'مغلقة', 'مرفوضة', 'منتهية'];
  readonly statusClass = ['warning', 'warning', 'primary', 'primary', 'primary', 'danger', 'primary', 'success', 'neutral', 'neutral', 'neutral'];
  readonly coverageText = ['خارج العقد', 'ضمان', 'تحت العقد'];

  get role() { return session.role; }
  get isMgmt() { return this.role === 'VendorManagement'; }
  get isLead() { return this.role === 'TeamLead'; }
  get isEng() { return this.role === 'FieldEngineer'; }
  get canCreate() { return this.isMgmt || this.isLead; }
  get canAssign() { return this.isMgmt || this.isLead; }
  get canWork() { return !!this.detail && (!this.isEng || this.detail.ticket.assignedToUsername === localStorage.getItem('username')) && this.role !== 'VendorIT'; }

  ngOnInit() {
    this.load();
    if (this.canCreate) {
      this.http.get<any[]>(`${API}/vendor-clients`).subscribe({ next: c => this.clients = c.filter(x => x.isActive), error: () => {} });
      this.http.get<any[]>(`${API}/job-types`).subscribe({ next: j => this.jobTypes = j.filter(x => x.isActive), error: () => {} });
      this.http.get<any[]>(`${API}/tickets/engineers`).subscribe({ next: e => this.engineers = e, error: () => {} });
    }
  }
  notify(m: string) { this.toast = m; setTimeout(() => this.toast = '', 3000); }
  err(e: any, fb: string) { return typeof e?.error === 'string' && e.error ? e.error : fb; }

  load() {
    const params: any = {};
    if (this.status !== '') params.status = this.status;
    if (this.overdueOnly) params.overdueOnly = true;
    if (this.q) params.q = this.q;
    this.http.get<any[]>(`${API}/tickets`, { params }).subscribe({ next: t => { this.tickets = t; this.loaded = true; }, error: () => this.loaded = true });
  }
  open(t: any) { this.http.get<any>(`${API}/tickets/${t.id}`).subscribe(d => this.detail = d); }
  refreshDetail() { if (this.detail) this.open(this.detail.ticket); this.load(); }

  // one helper for every action: post, then refresh
  act(path: string, body: any, ok = 'تم') {
    const id = this.detail.ticket.id;
    this.http.post(`${API}/tickets/${id}/${path}`, body).subscribe({ next: () => { this.sheet = null; this.notify(ok); this.refreshDetail(); }, error: e => this.notify(this.err(e, 'تعذر التنفيذ')) });
  }

  // ---- create ----
  newTicket() { this.creating = { vendorClientId: null, jobTypeId: null, title: '', description: '', deviceQuery: '', results: [] as any[], hospitalDeviceId: null, deviceLabel: '', deviceDescription: '', deviceSerial: '', deviceLocation: '' }; }
  get pickedClient() { return this.clients.find(c => c.id === this.creating?.vendorClientId); }
  createTicket() {
    const c = this.creating;
    if (!c.vendorClientId || !c.title?.trim()) return;
    this.http.post<any>(`${API}/tickets`, { vendorClientId: c.vendorClientId, jobTypeId: c.jobTypeId, title: c.title, description: c.description,
      deviceDescription: c.deviceDescription, deviceSerial: c.deviceSerial, deviceLocation: c.deviceLocation }).subscribe({
      next: r => { this.creating = null; this.notify(`تم إنشاء التذكرة ${r.number}`); this.load(); }, error: e => this.notify(this.err(e, 'تعذر الإنشاء')) });
  }

  // ---- action sheets ----
  ask(kind: string) { this.sheet = { kind, text: '', number: '', date: '', file: null as File | null, username: '', note: '' }; }
  onFile(ev: Event) { this.sheet.file = (ev.target as HTMLInputElement).files?.[0] ?? null; }
  submitSheet() {
    const s = this.sheet;
    if (s.kind === 'inspection') this.act('inspection', { text: s.text }, 'تم حفظ محضر الفحص');
    if (s.kind === 'installation') this.act('installation', { text: s.text }, 'تم حفظ محضر التركيب والتشغيل');
    if (s.kind === 'assign') this.act('assign', { username: s.username }, 'تم الإسناد');
    if (s.kind === 'decline') this.act('decline', { reason: s.text }, 'تم الرفض');
    if (s.kind === 'delay') this.act('delay-note', { text: s.text }, 'تم الحفظ');
    if (s.kind === 'letter') {
      const fd = new FormData(); fd.append('number', s.number); if (s.date) fd.append('date', s.date); if (s.file) fd.append('file', s.file);
      this.http.post(`${API}/tickets/${this.detail.ticket.id}/letter`, fd).subscribe({ next: () => { this.sheet = null; this.notify('تم تسجيل الخطاب'); this.refreshDetail(); }, error: e => this.notify(this.err(e, 'تعذر التسجيل')) });
    }
  }
  get sheetTitle() {
    return ({ inspection: 'محضر فحص', installation: 'محضر تركيب وتشغيل', assign: 'إسناد إلى مهندس', decline: 'سبب الرفض', delay: 'ملاحظة التأخير (تظهر للمستشفى)', letter: 'تسجيل الخطاب' } as any)[this.sheet?.kind] ?? '';
  }
  move(status: number) { this.act('status', { status }); }
  toggleClientWait() { this.act('client-wait', { waiting: !this.detail.ticket.isWaitingForClient }); }

  actionText(a: string) {
    return ({ created: 'إنشاء', activated: 'تفعيل', approved: 'موافقة', declined: 'رفض', expired: 'انتهاء المهلة', assigned: 'إسناد', status: 'تغيير الحالة', 'awaiting-letter': 'بانتظار الخطاب',
      'waiting-for-client': 'بانتظار العميل', 'client-replied': 'رد العميل', 'delay-note': 'ملاحظة تأخير' } as any)[a] ?? a;
  }
  minutesText(m: number) { const h = Math.floor(m / 60); return h ? `${h} س ${m % 60} د` : `${m} د`; }
}
