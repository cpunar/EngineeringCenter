import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';

@Component({
  selector: 'app-organizations',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './organizations.html',
  styleUrl: './organizations.css'
})
export class OrganizationsComponent implements OnInit {
  private http = inject(HttpClient);
  private api = 'http://localhost:5202/api/organizations';

  orgs: any[] = [];
  loaded = false;
  toast = '';
  saving = false;
  form: any = null;   // create or edit form

  ngOnInit() { this.load(); }

  load() {
    this.http.get<any[]>(this.api).subscribe({
      next: d => { this.orgs = d; this.loaded = true; },
      error: () => { this.loaded = true; this.notify('تعذر تحميل المؤسسات'); }
    });
  }

  openNew() {
    this.form = { id: null, name: '', type: 0, contactInfo: '', subscriptionEnd: '', isActive: true,
                  adminUsername: '', adminPassword: '', adminFullName: '' };
  }
  openEdit(o: any) {
    this.form = { id: o.id, name: o.name, type: o.type, contactInfo: o.contactInfo ?? '',
                  subscriptionEnd: o.subscriptionEnd ? String(o.subscriptionEnd).slice(0, 10) : '', isActive: o.isActive };
  }
  close() { this.form = null; }

  isExpired(o: any): boolean { return !!o.subscriptionEnd && new Date(o.subscriptionEnd) < new Date(); }
  get canSave(): boolean {
    const f = this.form;
    if (!f || !f.name?.trim()) return false;
    return f.id ? true : !!f.adminUsername?.trim() && (f.adminPassword?.length ?? 0) >= 8;
  }

  save() {
    if (!this.canSave || this.saving) return;
    const f = this.form;
    this.saving = true;
    const end = f.subscriptionEnd ? f.subscriptionEnd : null;
    const req = f.id
      ? this.http.put(`${this.api}/${f.id}`, { name: f.name, contactInfo: f.contactInfo || null, subscriptionEnd: end, isActive: f.isActive })
      : this.http.post(this.api, { name: f.name, type: Number(f.type), contactInfo: f.contactInfo || null, subscriptionEnd: end,
          adminUsername: f.adminUsername, adminPassword: f.adminPassword, adminFullName: f.adminFullName || null });
    req.subscribe({
      next: () => { this.saving = false; this.close(); this.notify('تم الحفظ'); this.load(); },
      error: (err) => { this.saving = false; this.notify(typeof err?.error === 'string' && err.error ? err.error : 'تعذر الحفظ'); }
    });
  }

  toggle(o: any) {
    this.http.put(`${this.api}/${o.id}`, { name: o.name, contactInfo: o.contactInfo, subscriptionEnd: o.subscriptionEnd, isActive: !o.isActive })
      .subscribe({ next: () => this.load(), error: () => this.notify('تعذر التغيير') });
  }

  notify(msg: string) { this.toast = msg; setTimeout(() => this.toast = '', 3000); }
}
