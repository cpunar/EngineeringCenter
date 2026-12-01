import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { API, HOST } from '../../api';

@Component({
  selector: 'app-my-devices',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './my-devices.html'
})
export class MyDevicesComponent implements OnInit {
  private http = inject(HttpClient);

  devices: any[] = [];
  search = '';
  loaded = false;
  toast = '';
  tab: 'devices' | 'reports' = 'devices';
  reports: any[] = [];

  stateOptions = ['في الخدمة', 'عطلان', 'تحت التقييم', 'خارج المستشفى - صيانة', 'خارج الخدمة'];
  stateClass(s: number) { return ['success', 'danger', 'warn', 'info', 'neutral'][s] ?? 'neutral'; }

  // report fault
  reporting: any = null;
  reportText = '';
  sending = false;

  // documents of one device (own uploads only)
  open: any = null;
  docs: any[] = [];
  docTypes: any[] = [];
  docType = '';
  file: File | null = null;

  get shown() {
    const q = this.search.trim().toLowerCase();
    return !q ? this.devices : this.devices.filter(d =>
      `${d.internalId} ${d.typeName} ${d.brandName} ${d.model} ${d.serial ?? ''}`.toLowerCase().includes(q));
  }

  ngOnInit() {
    this.load();
    this.http.get<any[]>(`${API}/lookups/doctypes`).subscribe(t => this.docTypes = t);
  }

  load() {
    this.http.get<any[]>(`${API}/my/devices`).subscribe({ next: d => { this.devices = d; this.loaded = true; }, error: () => this.loaded = true });
    this.http.get<any[]>(`${API}/my/fault-reports`).subscribe(r => this.reports = r);
  }
  notify(m: string) { this.toast = m; setTimeout(() => this.toast = '', 3000); }
  err(e: any, fb: string) { return typeof e?.error === 'string' && e.error ? e.error : fb; }

  startReport(d: any) { this.reporting = d; this.reportText = ''; }
  sendReport() {
    if (!this.reportText.trim() || this.sending) return;
    this.sending = true;
    this.http.post<any>(`${API}/my/devices/${this.reporting.id}/fault-reports`, { description: this.reportText.trim() }).subscribe({
      next: () => { this.sending = false; this.reporting = null; this.notify('تم إرسال البلاغ إلى مهندسي القسم'); this.load(); },
      error: (e) => { this.sending = false; this.notify(this.err(e, 'تعذر إرسال البلاغ')); }
    });
  }

  openDocs(d: any) { this.open = d; this.docs = []; this.file = null; this.docType = ''; this.loadDocs(); }
  loadDocs() {
    this.http.get<any>(`${API}/devices/${this.open.id}`).subscribe(r => this.docs = r.documents ?? r.Documents ?? []);
  }
  url(p: string) { return HOST + p; }
  pick(ev: any) { this.file = ev.target.files?.[0] ?? null; }
  upload() {
    if (!this.file || !this.docType) return;
    const fd = new FormData();
    fd.append('file', this.file); fd.append('deviceId', String(this.open.id)); fd.append('documentTypeName', this.docType);
    this.http.post(`${API}/documents/upload`, fd).subscribe({
      next: () => { this.notify('تم الرفع'); this.file = null; this.docType = ''; this.loadDocs(); },
      error: (e) => this.notify(this.err(e, 'تعذر الرفع'))
    });
  }
  removeDoc(d: any) {
    if (!confirm('حذف هذا المستند؟')) return;
    this.http.delete(`${API}/documents/${d.id}`).subscribe({ next: () => this.loadDocs(), error: (e) => this.notify(this.err(e, 'تعذر الحذف')) });
  }
}
