import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { API } from '../../api';
import { session } from '../../services/session';
import { OcrScanComponent } from '../../shared/ocr-scan';

@Component({
  selector: 'app-plans',
  standalone: true,
  imports: [FormsModule, DatePipe, RouterLink, OcrScanComponent],
  templateUrl: './plans.html'
})
export class PlansComponent implements OnInit {
  private http = inject(HttpClient);
  plans: any[] = []; clients: any[] = []; loaded = false; toast = '';
  filter: '' | 'late' | 'soon' = '';
  editing: any = null;

  get canEdit() { return session.role === 'VendorManagement'; }
  get canVisit() { return session.role === 'VendorManagement' || session.role === 'TeamLead'; }
  get pickedClient() { return this.clients.find(c => c.id === this.editing?.vendorClientId); }
  readonly statusText = ['بانتظار الخطاب', 'بانتظار الموافقة', 'مطلوبة', 'مُسندة', 'تم الفحص', 'بانتظار قطعة', 'تم الإصلاح', 'تم التركيب والتشغيل'];

  ngOnInit() {
    this.load();
    this.http.get<any[]>(`${API}/vendor-clients`).subscribe({ next: c => this.clients = c.filter(x => x.isActive), error: () => {} });
  }
  notify(m: string) { this.toast = m; setTimeout(() => this.toast = '', 3000); }
  err(e: any, fb: string) { return typeof e?.error === 'string' && e.error ? e.error : fb; }

  load() {
    const params: any = {}; if (this.filter) params.filter = this.filter;
    this.http.get<any[]>(`${API}/maintenance-plans`, { params }).subscribe({ next: p => { this.plans = p; this.loaded = true; }, error: () => this.loaded = true });
  }
  get lateCount() { return this.plans.filter(p => p.isLate).length; }

  newPlan() {
    const d = new Date(); d.setMonth(d.getMonth() + 3);
    this.editing = { id: null, vendorClientId: null, deviceInternalId: '', deviceDescription: '', deviceSerial: '', deviceLocation: '', intervalMonths: 3,
      nextDueDate: d.toISOString().slice(0, 10), reminderLeadDays: 14, notes: '', isActive: true, linked: false };
  }
  edit(p: any) {
    this.editing = { id: p.id, vendorClientId: p.vendorClientId, deviceInternalId: '', deviceDescription: p.deviceDescription, deviceSerial: p.deviceSerial, deviceLocation: p.deviceLocation,
      intervalMonths: p.intervalMonths, nextDueDate: p.nextDueDate, reminderLeadDays: p.reminderLeadDays, notes: p.notes, isActive: p.isActive, linked: p.linked };
  }
  save() {
    const e = this.editing;
    if (!e.vendorClientId || !(+e.intervalMonths > 0) || !e.nextDueDate) return;
    const body = { vendorClientId: e.vendorClientId, deviceInternalId: e.deviceInternalId || null, deviceDescription: e.deviceDescription, deviceSerial: e.deviceSerial,
      deviceLocation: e.deviceLocation, intervalMonths: +e.intervalMonths, nextDueDate: e.nextDueDate, reminderLeadDays: +e.reminderLeadDays, notes: e.notes, isActive: e.isActive };
    const req = e.id ? this.http.put(`${API}/maintenance-plans/${e.id}`, body) : this.http.post(`${API}/maintenance-plans`, body);
    req.subscribe({ next: () => { this.editing = null; this.notify('تم الحفظ'); this.load(); }, error: er => this.notify(this.err(er, 'تعذر الحفظ')) });
  }
  scanned(v: { model: string; serial: string }) {
    if (v.model) this.editing.deviceDescription = v.model;
    if (v.serial) this.editing.deviceSerial = v.serial;
  }
  openVisit(p: any) {
    this.http.post<any>(`${API}/maintenance-plans/${p.id}/open-visit`, {}).subscribe({
      next: r => { this.notify(`تم فتح الزيارة ${r.number}`); this.load(); }, error: er => this.notify(this.err(er, 'تعذر فتح الزيارة')) });
  }
}
