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
  catalog: any = null;
  planNames = ['Basic', 'Pro', 'Enterprise'];

  ngOnInit() {
    this.load();
    this.http.get<any>(`${this.api}/catalog`).subscribe({ next: c => this.catalog = c, error: () => {} });
  }

  // module list for the organization type being edited
  get moduleList(): any[] { return !this.catalog || !this.form ? [] : (Number(this.form.type) === 1 ? this.catalog.vendor : this.catalog.hospital); }
  planDefaults(): string[] {
    const p = this.catalog?.plans?.find((x: any) => x.key === Number(this.form.plan));
    return p ? (Number(this.form.type) === 1 ? p.vendor : p.hospital) : [];
  }
  planMax(): number | null { return this.catalog?.plans?.find((x: any) => x.key === Number(this.form.plan))?.maxUsers ?? null; }
  hasMod(k: string): boolean { return this.form.modules.includes(k); }
  toggleMod(k: string) { this.form.modules = this.hasMod(k) ? this.form.modules.filter((m: string) => m !== k) : [...this.form.modules, k]; }
  setCustom(on: boolean) { this.form.custom = on; if (on && this.form.modules.length === 0) this.form.modules = [...this.planDefaults()]; }
  label(o: any, k: string): string { return (o.type === 'Vendor' ? this.catalog?.vendor : this.catalog?.hospital)?.find((m: any) => m.key === k)?.label ?? k; }


  load() {
    this.http.get<any[]>(this.api).subscribe({
      next: d => { this.orgs = d; this.loaded = true; },
      error: () => { this.loaded = true; this.notify('تعذر تحميل المؤسسات'); }
    });
  }

  openNew() {
    this.form = { id: null, name: '', type: 0, contactInfo: '', subscriptionEnd: '', isActive: true,
                  adminUsername: '', adminPassword: '', adminFullName: '',
                  plan: 0, maxUsers: null, custom: false, modules: [], separateDuties: false };
  }
  openEdit(o: any) {
    this.form = { id: o.id, name: o.name, type: o.type === 'Vendor' ? 1 : 0, contactInfo: o.contactInfo ?? '',
                  subscriptionEnd: o.subscriptionEnd ? String(o.subscriptionEnd).slice(0, 10) : '', isActive: o.isActive,
                  plan: o.plan, maxUsers: o.maxUsers ?? null, custom: !!o.customModules, modules: [...(o.modules ?? [])], separateDuties: !!o.separateDuties };
  }
  close() { this.form = null; }

  isExpired(o: any): boolean { return !!o.subscriptionEnd && new Date(o.subscriptionEnd) < new Date(); }
  get canSave(): boolean {
    const f = this.form;
    if (!f || !f.name?.trim()) return false;
    return f.id ? true : !!f.adminUsername?.trim() && (f.adminPassword?.length ?? 0) >= 8;
  }

  private planFields(f: any) {
    return { plan: Number(f.plan), separateDuties: !!f.separateDuties, maxUsers: f.maxUsers === null || f.maxUsers === '' ? null : Number(f.maxUsers), modules: f.custom ? f.modules : null };
  }

  save() {
    if (!this.canSave || this.saving) return;
    const f = this.form;
    this.saving = true;
    const end = f.subscriptionEnd ? f.subscriptionEnd : null;
    const req = f.id
      ? this.http.put(`${this.api}/${f.id}`, { name: f.name, contactInfo: f.contactInfo || null, subscriptionEnd: end, isActive: f.isActive, ...this.planFields(f) })
      : this.http.post(this.api, { name: f.name, type: Number(f.type), contactInfo: f.contactInfo || null, subscriptionEnd: end,
          adminUsername: f.adminUsername, adminPassword: f.adminPassword, adminFullName: f.adminFullName || null, ...this.planFields(f) });
    req.subscribe({
      next: () => { this.saving = false; this.close(); this.notify('تم الحفظ'); this.load(); },
      error: (err) => { this.saving = false; this.notify(typeof err?.error === 'string' && err.error ? err.error : 'تعذر الحفظ'); }
    });
  }

  toggle(o: any) {
    this.http.put(`${this.api}/${o.id}`, { name: o.name, contactInfo: o.contactInfo, subscriptionEnd: o.subscriptionEnd, isActive: !o.isActive,
      ...this.planFields({ plan: o.plan, maxUsers: o.maxUsers, custom: !!o.customModules, modules: o.modules ?? [], separateDuties: o.separateDuties }) })
      .subscribe({ next: () => this.load(), error: () => this.notify('تعذر التغيير') });
  }

  notify(msg: string) { this.toast = msg; setTimeout(() => this.toast = '', 3000); }
}
