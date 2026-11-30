import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { API, HOST } from '../../api';
import { session } from '../../services/session';

@Component({
  selector: 'app-store',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './store.html'
})
export class StoreComponent implements OnInit {
  private http = inject(HttpClient);
  items: any[] = [];
  search = '';
  loaded = false;
  editing: any = null;
  toast = '';
  get isAdmin() { return session.isAdmin; }

  ngOnInit() { this.load(); }
  load() {
    this.http.get<any[]>(`${API}/store`, { params: { search: this.search } }).subscribe({
      next: d => { this.items = d; this.loaded = true; }, error: () => { this.loaded = true; this.notify('لا تملك صلاحية'); }
    });
  }
  notify(m: string) { this.toast = m; setTimeout(() => this.toast = '', 3000); }
  err(e: any, fb: string) { return typeof e?.error === 'string' && e.error ? e.error : fb; }
  url(p: string) { return HOST + p; }

  openNew() { this.editing = { id: null, name: '', quantity: 1, sourceLabel: '', notes: '', documents: [] }; }
  openEdit(i: any) { this.editing = { ...i, documents: i.documents ?? [] }; }
  close() { this.editing = null; }
  save() {
    const e = this.editing;
    if (!e.name?.trim()) return;
    const body = { name: e.name.trim(), quantity: Number(e.quantity) || 1, sourceLabel: e.sourceLabel || null, notes: e.notes || null };
    const req = e.id ? this.http.put(`${API}/store/${e.id}`, body) : this.http.post<any>(`${API}/store`, body);
    req.subscribe({
      next: (r: any) => { this.notify('تم الحفظ'); if (!e.id) { this.load(); this.editing = null; } else { this.load(); } },
      error: (er) => this.notify(this.err(er, 'تعذر الحفظ'))
    });
  }
  remove(i: any) {
    if (!confirm(`حذف «${i.name}» من المخزن؟`)) return;
    this.http.delete(`${API}/store/${i.id}`).subscribe({ next: () => { this.close(); this.load(); }, error: (e) => this.notify(this.err(e, 'تعذر الحذف')) });
  }
  restore(i: any) {
    if (!confirm('إعادة الجهاز إلى الخدمة وإزالته من المخزن؟')) return;
    this.http.post(`${API}/store/${i.id}/restore-device`, {}).subscribe({
      next: () => { this.notify('أُعيد الجهاز للخدمة'); this.close(); this.load(); }, error: (e) => this.notify(this.err(e, 'تعذر الاسترجاع'))
    });
  }
  upload(ev: any) {
    const f: File | undefined = ev.target.files?.[0];
    if (!f || !this.editing?.id) return;
    const fd = new FormData(); fd.append('file', f);
    this.http.post(`${API}/store/${this.editing.id}/documents`, fd).subscribe({
      next: () => { this.notify('تم الرفع'); this.refreshEditing(); ev.target.value = ''; }, error: (e) => this.notify(this.err(e, 'تعذر الرفع'))
    });
  }
  delDoc(d: any) {
    this.http.delete(`${API}/store/documents/${d.id}`).subscribe(() => this.refreshEditing());
  }
  private refreshEditing() {
    const id = this.editing.id;
    this.http.get<any[]>(`${API}/store`).subscribe(d => { this.items = d; const i = d.find(x => x.id === id); if (i) this.editing = { ...i }; });
  }
}
