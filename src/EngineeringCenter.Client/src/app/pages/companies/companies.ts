import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { API } from '../../api';
import { session } from '../../services/session';

@Component({
  selector: 'app-companies',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './companies.html',
  styleUrl: './companies.css'
})
export class CompaniesComponent implements OnInit {
  private http = inject(HttpClient);

  companies: any[] = [];
  search = '';
  kind: 'all' | 'maint' | 'manuf' = 'all';
  loaded = false;
  toast = '';
  saving = false;

  editing: any = null;      // company being edited / created
  newContact: any = null;   // contact being added/edited inside the open company

  get isAdmin(): boolean { return session.isAdmin; }

  get filtered(): any[] {
    const q = this.search.trim().toLowerCase();
    return this.companies.filter(c => {
      if (this.kind === 'maint' && !c.isMaintenance) return false;
      if (this.kind === 'manuf' && !c.isManufacturer) return false;
      if (!q) return true;
      return (c.name ?? '').toLowerCase().includes(q) || (c.contactInfo ?? '').toLowerCase().includes(q) ||
        (c.contacts ?? []).some((x: any) => (x.name ?? '').toLowerCase().includes(q) || (x.phone ?? '').includes(q));
    });
  }

  ngOnInit() { this.load(); }

  load(reopenId?: number) {
    this.http.get<any[]>(`${API}/companies`).subscribe({
      next: d => {
        this.companies = d; this.loaded = true;
        if (reopenId) { const c = d.find(x => x.id === reopenId); if (c) this.openEdit(c); }
      },
      error: () => { this.loaded = true; this.notify('تعذر تحميل الشركات'); }
    });
  }

  notify(msg: string) { this.toast = msg; setTimeout(() => this.toast = '', 3000); }
  err(e: any, fb: string) { return typeof e?.error === 'string' && e.error ? e.error : fb; }

  openNew() { this.editing = { id: null, name: '', contactInfo: '', notes: '', isManufacturer: false, isMaintenance: true, contacts: [] }; this.newContact = null; }
  openEdit(c: any) {
    this.editing = { id: c.id, name: c.name, contactInfo: c.contactInfo ?? '', notes: c.notes ?? '',
      isManufacturer: !!c.isManufacturer, isMaintenance: !!c.isMaintenance, contacts: c.contacts ?? [] };
    this.newContact = null;
  }
  close() { this.editing = null; this.newContact = null; }

  save() {
    if (!this.editing || !this.editing.name?.trim() || this.saving) return;
    this.saving = true;
    const e = this.editing;
    const body = { name: e.name.trim(), contactInfo: e.contactInfo || null, notes: e.notes || null,
      isManufacturer: e.isManufacturer, isMaintenance: e.isMaintenance };
    const req = e.id ? this.http.put(`${API}/companies/${e.id}`, body) : this.http.post<any>(`${API}/companies`, body);
    req.subscribe({
      next: (r: any) => {
        this.saving = false; this.notify('تم الحفظ');
        // after creating, stay open so contacts can be added right away
        this.load(e.id ? undefined : (r?.id ?? r?.Id));
        if (e.id) this.close();
      },
      error: (err) => { this.saving = false; this.notify(this.err(err, 'تعذر الحفظ')); }
    });
  }

  remove(c: any) {
    if (!confirm(`حذف الشركة "${c.name}"؟`)) return;
    this.http.delete(`${API}/lookups/companies/${c.id}`).subscribe({
      next: () => { this.notify('تم الحذف'); this.load(); },
      error: (err) => this.notify(this.err(err, 'تعذر الحذف'))
    });
  }

  // ----- contacts -----
  startContact(c?: any) { this.newContact = c ? { ...c } : { id: null, name: '', role: '', phone: '', email: '' }; }
  saveContact() {
    const k = this.newContact;
    if (!k?.name?.trim() || !this.editing?.id) return;
    const body = { name: k.name.trim(), role: k.role || null, phone: k.phone || null, email: k.email || null };
    const req = k.id ? this.http.put(`${API}/companies/contacts/${k.id}`, body) : this.http.post(`${API}/companies/${this.editing.id}/contacts`, body);
    req.subscribe({
      next: () => { this.newContact = null; this.load(this.editing.id); },
      error: (err) => this.notify(this.err(err, 'تعذر حفظ جهة الاتصال'))
    });
  }
  removeContact(k: any) {
    if (!confirm('حذف جهة الاتصال؟')) return;
    this.http.delete(`${API}/companies/contacts/${k.id}`).subscribe({
      next: () => this.load(this.editing.id),
      error: (err) => this.notify(this.err(err, 'تعذر الحذف'))
    });
  }
  copy(text: string) {
    navigator.clipboard?.writeText(text).then(() => this.notify('تم النسخ'), () => this.notify(text));
  }
}
