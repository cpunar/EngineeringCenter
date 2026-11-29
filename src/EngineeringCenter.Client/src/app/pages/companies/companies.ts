import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-companies',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './companies.html',
  styleUrl: './companies.css'
})
export class CompaniesComponent implements OnInit {
  private http = inject(HttpClient);
  private api = 'http://localhost:5202/api';

  companies: any[] = [];
  search = '';
  loaded = false;
  toast = '';

  editing: any = null;   // company being edited / created
  saving = false;

  get isAdmin(): boolean { return localStorage.getItem('role') === 'Admin'; }

  get filtered(): any[] {
    const q = this.search.trim().toLowerCase();
    if (!q) return this.companies;
    return this.companies.filter(c =>
      (c.name ?? '').toLowerCase().includes(q) || (c.contactInfo ?? '').toLowerCase().includes(q));
  }

  ngOnInit() { this.load(); }

  load() {
    this.http.get<any[]>(`${this.api}/companies`).subscribe({
      next: d => { this.companies = d; this.loaded = true; },
      error: () => { this.loaded = true; this.notify('تعذر تحميل الشركات'); }
    });
  }

  openNew() { this.editing = { id: null, name: '', contactInfo: '', notes: '' }; }
  openEdit(c: any) { this.editing = { id: c.id, name: c.name, contactInfo: c.contactInfo ?? '', notes: c.notes ?? '' }; }
  close() { this.editing = null; }

  save() {
    if (!this.editing || !this.editing.name?.trim() || this.saving) return;
    this.saving = true;
    const body = { name: this.editing.name.trim(), contactInfo: this.editing.contactInfo || null, notes: this.editing.notes || null };
    const req = this.editing.id
      ? this.http.put(`${this.api}/companies/${this.editing.id}`, body)
      : this.http.post(`${this.api}/companies`, body);
    req.subscribe({
      next: () => { this.saving = false; this.close(); this.notify('تم الحفظ'); this.load(); },
      error: (err) => { this.saving = false; this.notify(typeof err?.error === 'string' && err.error ? err.error : 'تعذر الحفظ'); }
    });
  }

  remove(c: any) {
    if (!confirm('هل أنت متأكد من حذف هذه الشركة؟')) return;
    this.http.delete(`${this.api}/lookups/companies/${c.id}`).subscribe({
      next: () => { this.notify('تم الحذف'); this.load(); },
      error: (err) => this.notify(typeof err?.error === 'string' && err.error ? err.error : 'تعذر الحذف')
    });
  }

  notify(msg: string) { this.toast = msg; setTimeout(() => this.toast = '', 3000); }
  phoneOf(info: string | null): string | null {
    const m = (info ?? '').match(/\+?[\d][\d\s\-]{6,}/);
    return m ? m[0].replace(/[\s\-]/g, '') : null;
  }
}
