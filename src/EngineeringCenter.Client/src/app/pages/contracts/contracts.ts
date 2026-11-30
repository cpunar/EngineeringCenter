import { Component, OnInit, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { API } from '../../api';
import { session } from '../../services/session';

@Component({
  selector: 'app-contracts',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './contracts.html'
})
export class ContractsComponent implements OnInit {
  private http = inject(HttpClient);

  contracts: any[] = [];
  expiring: any = { contracts: [], warranties: [] };
  companies: any[] = [];
  loaded = false;
  filter: 'all' | 'active' | 'expiring' | 'expired' = 'all';
  toast = '';

  editing: any = null;
  deviceSearch = '';
  deviceResults: any[] = [];
  chosen: { id: number; label: string }[] = [];

  get isAdmin() { return session.isAdmin; }
  get shown() { return this.filter === 'all' ? this.contracts : this.contracts.filter(c => c.status === this.filter); }
  statusLabel(s: string) { return ({ active: 'ساري', expiring: 'ينتهي قريبًا', expired: 'منتهي' } as any)[s] ?? s; }
  statusClass(s: string) { return ({ active: 'success', expiring: 'warn', expired: 'danger' } as any)[s] ?? 'neutral'; }

  ngOnInit() {
    this.load();
    this.http.get<any[]>(`${API}/companies`).subscribe(c => this.companies = c);
  }

  load() {
    this.http.get<any[]>(`${API}/contracts`).subscribe({
      next: d => { this.contracts = d; this.loaded = true; },
      error: () => { this.loaded = true; this.notify('لا تملك صلاحية عرض العقود'); }
    });
    this.http.get<any>(`${API}/contracts/expiring?days=90`).subscribe(x => this.expiring = x);
  }

  notify(m: string) { this.toast = m; setTimeout(() => this.toast = '', 3000); }
  err(e: any, fb: string) { return typeof e?.error === 'string' && e.error ? e.error : fb; }

  openNew() {
    this.editing = { id: null, number: '', companyId: null, type: 'صيانة', startDate: '', endDate: '', notes: '' };
    this.chosen = []; this.deviceResults = []; this.deviceSearch = '';
  }
  openEdit(c: any) {
    this.http.get<any>(`${API}/contracts/${c.id}`).subscribe(d => {
      this.editing = { id: d.id, number: d.number, companyId: d.companyId, type: d.type, startDate: d.startDate, endDate: d.endDate, notes: d.notes ?? '' };
      this.chosen = d.devices.map((x: any) => ({ id: x.deviceId, label: `${x.internalId} ${x.name}` }));
      this.deviceResults = []; this.deviceSearch = '';
    });
  }
  close() { this.editing = null; }

  searchDevices() {
    if (this.deviceSearch.trim().length < 2) { this.deviceResults = []; return; }
    const params = new HttpParams().set('search', this.deviceSearch.trim()).set('pageSize', 15);
    this.http.get<any>(`${API}/devices`, { params }).subscribe(r =>
      this.deviceResults = (r.devices || r.Devices || []).filter((d: any) => !this.chosen.some(c => c.id === d.id)));
  }
  addDevice(d: any) {
    this.chosen.push({ id: d.id, label: `${d.internalId} ${d.deviceTypeName} ${d.brandName} ${d.model}` });
    this.deviceResults = this.deviceResults.filter(x => x.id !== d.id);
  }
  removeDevice(id: number) { this.chosen = this.chosen.filter(c => c.id !== id); }

  save() {
    const e = this.editing;
    if (!e.number?.trim() || !e.companyId || !e.startDate || !e.endDate) { this.notify('أكمل الحقول المطلوبة'); return; }
    const body = { number: e.number.trim(), companyId: e.companyId, type: e.type || null, startDate: e.startDate, endDate: e.endDate,
      notes: e.notes || null, deviceIds: this.chosen.map(c => c.id) };
    const req = e.id ? this.http.put(`${API}/contracts/${e.id}`, body) : this.http.post(`${API}/contracts`, body);
    req.subscribe({
      next: () => { this.notify('تم الحفظ'); this.close(); this.load(); },
      error: (err) => this.notify(this.err(err, 'تعذر الحفظ'))
    });
  }
  remove(c: any) {
    if (!confirm(`حذف العقد ${c.number}؟`)) return;
    this.http.delete(`${API}/contracts/${c.id}`).subscribe({ next: () => this.load(), error: (err) => this.notify(this.err(err, 'تعذر الحذف')) });
  }
}
