import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { DatePipe } from '@angular/common';
import { API } from '../../api';
import { session } from '../../services/session';

// The hospital's view of the maintenance vendors: their tickets, requesting service, and the link itself.
@Component({
  selector: 'app-vendor-tickets',
  standalone: true,
  imports: [FormsModule, DatePipe],
  templateUrl: './vendor-tickets.html'
})
export class VendorTicketsComponent implements OnInit {
  private http = inject(HttpClient);
  tab: 'tickets' | 'plans' | 'links' = 'tickets';
  plans: any[] = [];
  tickets: any[] = []; vendors: any[] = []; links: any[] = []; history: any = null; histFor: any = null;
  requesting: any = null; inviting: any = null; toast = ''; loaded = false;
  readonly statusText = ['بانتظار الخطاب', 'بانتظار الموافقة', 'تم الاستلام', 'تم تعيين مهندس', 'تم الفحص', 'بانتظار قطعة', 'تم الإصلاح', 'تم التركيب والتشغيل', 'مغلق', 'مرفوض', 'منتهي'];
  readonly kindText = ['عقد', 'عند الطلب'];
  readonly linkText = ['دعوة بانتظار الشركة', 'فعّال', 'منتهي'];

  get isAdmin() { return session.isAdmin; }

  ngOnInit() { this.load(); }
  notify(m: string) { this.toast = m; setTimeout(() => this.toast = '', 3000); }
  err(e: any, fb: string) { return typeof e?.error === 'string' && e.error ? e.error : fb; }

  load() {
    this.http.get<any[]>(`${API}/hospital-service/tickets`).subscribe({ next: t => { this.tickets = t; this.loaded = true; }, error: () => this.loaded = true });
    this.http.get<any[]>(`${API}/hospital-service/vendors`).subscribe(v => this.vendors = v);
    this.http.get<any[]>(`${API}/hospital-service/plans`).subscribe(p => this.plans = p);
    if (this.isAdmin) this.http.get<any[]>(`${API}/hospital-links`).subscribe(l => this.links = l);
  }

  showHistory(t: any) {
    this.histFor = t;
    this.http.get<any[]>(`${API}/hospital-service/tickets/${t.id}/history`).subscribe(h => this.history = h);
  }

  // ---- request service ----
  newRequest() { this.requesting = { linkId: this.vendors[0]?.linkId ?? null, query: '', results: [] as any[], device: null as any, title: '', description: '' }; }
  searchDevice() {
    const r = this.requesting;
    if (!r.query?.trim()) { r.results = []; return; }
    this.http.get<any>(`${API}/devices`, { params: { search: r.query, page: 1, pageSize: 8 } }).subscribe(d => r.results = d.devices || d.Devices || []);
  }
  pick(d: any) { this.requesting.device = d; this.requesting.results = []; }
  sendRequest() {
    const r = this.requesting;
    if (!r.linkId || !r.device || !r.title?.trim()) return;
    this.http.post<any>(`${API}/hospital-service/tickets`, { linkId: r.linkId, deviceId: r.device.id, title: r.title, description: r.description }).subscribe({
      next: x => { this.requesting = null; this.notify(`تم إرسال الطلب ${x.number}`); this.load(); }, error: e => this.notify(this.err(e, 'تعذر إرسال الطلب')) });
  }

  // ---- the link ----
  newInvite() { this.inviting = { kind: 1, start: '', end: '', code: '' }; }
  createInvite() {
    const i = this.inviting;
    this.http.post<any>(`${API}/hospital-links`, { kind: +i.kind, contractStart: i.start || null, contractEnd: i.end || null }).subscribe({
      next: r => { i.code = r.code; this.load(); }, error: e => this.notify(this.err(e, 'تعذر إنشاء الدعوة')) });
  }
  endLink(l: any) {
    if (!confirm('إنهاء الربط مع الشركة؟')) return;
    this.http.post(`${API}/hospital-links/${l.id}/end`, {}).subscribe({ next: () => this.load(), error: e => this.notify(this.err(e, 'تعذر الإنهاء')) });
  }
}
