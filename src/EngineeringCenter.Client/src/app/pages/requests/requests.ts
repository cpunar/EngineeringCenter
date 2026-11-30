import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { API } from '../../api';

@Component({
  selector: 'app-requests',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './requests.html'
})
export class RequestsComponent implements OnInit {
  private http = inject(HttpClient);

  items: any[] = [];
  counts: Record<number, number> = {};
  canManage = false;
  loaded = false;
  stage = 0;
  search = '';
  departments: any[] = [];
  toast = '';

  tabs = [
    { v: 0, l: 'طلب إمداد' }, { v: 1, l: 'قيد التقييم' }, { v: 2, l: 'أمر توريد / استيراد' },
    { v: 3, l: 'تم التسليم' }, { v: 4, l: 'ملغي' }
  ];
  kinds = [{ v: 0, l: 'مستلزمات / قطع' }, { v: 1, l: 'أجهزة' }];
  kindLabel(k: number) { return this.kinds.find(x => x.v === k)?.l ?? ''; }

  form: any = null;     // new request
  moving: any = null;   // { item, to, orderNo, reason }
  logFor: any = null;
  logs: any[] = [];

  ngOnInit() {
    this.http.get<any[]>(`${API}/devices/allowed-departments`).subscribe(d => this.departments = d);
    this.load();
  }

  load() {
    this.http.get<any>(`${API}/requests`, { params: { stage: this.stage, search: this.search } }).subscribe({
      next: r => { this.items = r.items ?? r.Items ?? []; this.canManage = r.canManage ?? r.CanManage; this.loaded = true; },
      error: () => this.loaded = true
    });
    this.http.get<any[]>(`${API}/requests/counts`).subscribe(c => {
      this.counts = {}; c.forEach((x: any) => this.counts[x.stage] = x.count);
    });
  }
  setStage(v: number) { this.stage = v; this.load(); }
  notify(m: string) { this.toast = m; setTimeout(() => this.toast = '', 3000); }
  err(e: any, fb: string) { return typeof e?.error === 'string' && e.error ? e.error : fb; }

  openNew(redoOf?: any) {
    this.form = { departmentId: redoOf?.departmentId ?? (this.departments.length === 1 ? this.departments[0].id : null),
      requestNumber: '', kind: redoOf?.kind ?? 0, itemName: redoOf?.itemName ?? '', quantity: redoOf?.quantity ?? 1,
      notes: redoOf?.notes ?? '', redoOfId: redoOf?.id ?? null, redoOfNumber: redoOf?.requestNumber ?? null };
  }
  saveNew() {
    const f = this.form;
    if (!f.departmentId || !f.requestNumber?.trim() || !f.itemName?.trim()) { this.notify('أكمل الحقول المطلوبة'); return; }
    this.http.post(`${API}/requests`, { departmentId: f.departmentId, requestNumber: f.requestNumber.trim(), kind: Number(f.kind),
      itemName: f.itemName.trim(), quantity: Number(f.quantity) || 1, notes: f.notes || null, redoOfId: f.redoOfId }).subscribe({
      next: () => { this.form = null; this.stage = 0; this.notify('تم إنشاء الطلب'); this.load(); },
      error: (e) => this.notify(this.err(e, 'تعذر الحفظ'))
    });
  }

  startMove(item: any, to: number) { this.moving = { item, to, orderNo: '', reason: '' }; }
  confirmMove() {
    const m = this.moving;
    this.http.post(`${API}/requests/${m.item.id}/move`, { toStage: m.to, supplyOrderNumber: m.orderNo || null, reason: m.reason || null }).subscribe({
      next: () => { this.moving = null; this.notify('تم التحديث'); this.load(); },
      error: (e) => this.notify(this.err(e, 'تعذر التحديث'))
    });
  }
  archive(item: any) {
    if (!confirm('حذف الطلب بعد التسليم؟ سيبقى الرقم في السجل.')) return;
    this.http.delete(`${API}/requests/${item.id}`).subscribe({ next: () => this.load(), error: (e) => this.notify(this.err(e, 'تعذر الحذف')) });
  }
  openLog(item: any) {
    this.logFor = item; this.logs = [];
    this.http.get<any[]>(`${API}/requests/${item.id}/log`).subscribe(l => this.logs = l);
  }
  stageLabel(s: number | null) { return this.tabs.find(t => t.v === s)?.l ?? ''; }
}
