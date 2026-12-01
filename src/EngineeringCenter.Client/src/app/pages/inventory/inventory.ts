import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { DatePipe } from '@angular/common';
import { API } from '../../api';
import { session } from '../../services/session';

type Tab = 'parts' | 'requests' | 'faulty' | 'purchases' | 'ledger';

@Component({
  selector: 'app-inventory',
  standalone: true,
  imports: [FormsModule, DatePipe],
  templateUrl: './inventory.html'
})
export class InventoryComponent implements OnInit {
  private http = inject(HttpClient);
  tab: Tab = 'parts';
  parts: any[] = []; requests: any[] = []; faulty: any[] = []; purchases: any[] = []; moves: any[] = []; people: any[] = [];
  q = ''; lowOnly = false; loaded = false; toast = '';
  partEdit: any = null;       // create / edit a part
  action: any = null;         // in / out / return / adjust sheet
  issuing: any = null;        // issue a part request (serials for tracked parts)
  asking: any = null;         // engineer asks for a part
  importing = false;

  get canWrite() { return session.role === 'VendorInventory'; }
  get isEngineer() { return session.role === 'FieldEngineer'; }
  get canSeePurchases() { return ['VendorInventory', 'VendorIT', 'VendorManagement'].includes(session.role); }

  readonly requestStatus = ['بانتظار القرار', 'تم الصرف', 'مرفوض', 'ملغي', 'غير متوفر'];
  readonly purchaseStatus = ['مفتوح', 'تم الطلب', 'تم الاستلام', 'ملغي'];
  readonly moveType = ['إدخال', 'صرف', 'إرجاع', 'تسوية'];

  ngOnInit() {
    this.loadParts();
    if (this.canWrite) this.http.get<any[]>(`${API}/inventory/people`).subscribe({ next: u => this.people = u, error: () => {} });
  }
  notify(m: string) { this.toast = m; setTimeout(() => this.toast = '', 3000); }
  err(e: any, fb: string) { return typeof e?.error === 'string' && e.error ? e.error : fb; }
  lines(t: string): string[] { return (t ?? '').split('\n').map(s => s.trim()).filter(s => s); }

  go(t: Tab) {
    this.tab = t;
    if (t === 'parts') this.loadParts();
    if (t === 'requests') this.http.get<any[]>(`${API}/partrequests`).subscribe(r => this.requests = r);
    if (t === 'faulty') this.http.get<any[]>(`${API}/inventory/faulty`).subscribe(r => this.faulty = r);
    if (t === 'purchases') this.http.get<any[]>(`${API}/purchaserequests`).subscribe(r => this.purchases = r);
    if (t === 'ledger') this.http.get<any[]>(`${API}/inventory/movements`).subscribe(r => this.moves = r);
  }
  loadParts() {
    const params: any = {}; if (this.q) params.q = this.q; if (this.lowOnly) params.lowOnly = true;
    this.http.get<any[]>(`${API}/inventory/parts`, { params }).subscribe({ next: p => { this.parts = p; this.loaded = true; }, error: () => this.loaded = true });
  }
  get lowCount() { return this.parts.filter(p => p.isLow).length; }

  // ---- parts ----
  newPart() { this.partEdit = { id: null, partNumber: '', name: '', description: '', minimumQuantity: 0, tracksSerials: false, isActive: true }; }
  editPart(p: any) { this.partEdit = { ...p }; }
  savePart() {
    const e = this.partEdit;
    if (!e.partNumber?.trim() || !e.name?.trim()) return;
    const body = { partNumber: e.partNumber, name: e.name, description: e.description, minimumQuantity: +e.minimumQuantity || 0, tracksSerials: e.tracksSerials, isActive: e.isActive };
    const req = e.id ? this.http.put(`${API}/inventory/parts/${e.id}`, body) : this.http.post(`${API}/inventory/parts`, body);
    req.subscribe({ next: () => { this.partEdit = null; this.notify('تم الحفظ'); this.loadParts(); }, error: er => this.notify(this.err(er, 'تعذر الحفظ')) });
  }

  // ---- stock actions ----
  openAction(kind: 'in' | 'out' | 'return' | 'adjust', p: any) {
    this.action = { kind, part: p, quantity: 1, serials: '', takenBy: '', ticket: '', note: '', unused: 0, faulty: 0, unusedSerials: '', faultySerials: '', change: 0, reason: '' };
  }
  get actionTitle() {
    const k = this.action?.kind;
    return k === 'in' ? 'إدخال للمخزون' : k === 'out' ? 'صرف قطعة' : k === 'return' ? 'إرجاع قطعة' : 'تسوية الجرد';
  }
  saveAction() {
    const a = this.action; const id = a.part.id; let url = ''; let body: any = {};
    if (a.kind === 'in') { url = 'in'; body = { partId: id, quantity: +a.quantity, serials: this.lines(a.serials), note: a.note }; }
    if (a.kind === 'out') { url = 'out'; body = { partId: id, quantity: +a.quantity, serials: this.lines(a.serials), takenBy: a.takenBy, ticketNumber: a.ticket }; }
    if (a.kind === 'return') { url = 'return'; body = { partId: id, unusedQuantity: +a.unused, faultyQuantity: +a.faulty, unusedSerials: this.lines(a.unusedSerials), faultySerials: this.lines(a.faultySerials), returnedBy: a.takenBy, ticketNumber: a.ticket, note: a.note }; }
    if (a.kind === 'adjust') { url = 'adjust'; body = { partId: id, change: +a.change, reason: a.reason }; }
    this.http.post(`${API}/inventory/${url}`, body).subscribe({ next: () => { this.action = null; this.notify('تم التسجيل'); this.loadParts(); }, error: er => this.notify(this.err(er, 'تعذر التسجيل')) });
  }

  // ---- part requests ----
  ask(p: any) { this.asking = { part: p, quantity: 1, ticket: '', note: '' }; }
  sendAsk() {
    const a = this.asking;
    this.http.post<any>(`${API}/partrequests`, { partId: a.part.id, quantity: +a.quantity, ticketNumber: a.ticket, note: a.note }).subscribe({
      next: r => { this.asking = null; this.notify(r.status === 4 ? 'غير متوفر حاليًا: تم رفع طلب شراء' : 'تم إرسال الطلب'); this.go('requests'); },
      error: er => this.notify(this.err(er, 'تعذر إرسال الطلب')) });
  }
  openIssue(r: any) { this.issuing = { req: r, serials: '', note: '' }; }
  issue() {
    const i = this.issuing;
    this.http.post(`${API}/partrequests/${i.req.id}/issue`, { serials: this.lines(i.serials), note: i.note }).subscribe({
      next: () => { this.issuing = null; this.notify('تم الصرف'); this.go('requests'); }, error: er => this.notify(this.err(er, 'تعذر الصرف')) });
  }
  reject(r: any) {
    const note = prompt('سبب الرفض؟'); if (!note) return;
    this.http.post(`${API}/partrequests/${r.id}/reject`, { note }).subscribe({ next: () => this.go('requests'), error: er => this.notify(this.err(er, 'تعذر الرفض')) });
  }
  cancel(r: any) {
    this.http.post(`${API}/partrequests/${r.id}/cancel`, {}).subscribe({ next: () => this.go('requests'), error: er => this.notify(this.err(er, 'تعذر الإلغاء')) });
  }
  isOpen(r: any) { return r.status === 0 || r.status === 4; }

  // ---- faulty / purchases ----
  dispose(f: any) {
    if (!confirm('تأكيد إتلاف القطعة التالفة؟')) return;
    this.http.post(`${API}/inventory/faulty/${f.id}/dispose`, {}).subscribe({ next: () => this.go('faulty'), error: er => this.notify(this.err(er, 'تعذر التنفيذ')) });
  }
  setPurchase(p: any, status: number) {
    this.http.post(`${API}/purchaserequests/${p.id}/status`, { status }).subscribe({ next: () => this.go('purchases'), error: er => this.notify(this.err(er, 'تعذر التحديث')) });
  }

  // ---- Excel import ----
  onFile(ev: Event) {
    const f = (ev.target as HTMLInputElement).files?.[0]; if (!f) return;
    const fd = new FormData(); fd.append('file', f);
    this.importing = true;
    this.http.post<any>(`${API}/inventory/import`, fd).subscribe({
      next: r => { this.importing = false; this.notify(`قطع جديدة: ${r.created} · إدخال: ${r.received}` + (r.errors?.length ? ` · أخطاء: ${r.errors.length}` : '')); if (r.errors?.length) alert(r.errors.join('\n')); this.loadParts(); },
      error: er => { this.importing = false; this.notify(this.err(er, 'تعذر الاستيراد')); } });
    (ev.target as HTMLInputElement).value = '';
  }
}
