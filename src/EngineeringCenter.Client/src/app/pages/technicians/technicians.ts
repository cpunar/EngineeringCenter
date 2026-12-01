import { Component, OnInit, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { API } from '../../api';

@Component({
  selector: 'app-technicians',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './technicians.html'
})
export class TechniciansComponent implements OnInit {
  private http = inject(HttpClient);

  tab: 'technicians' | 'needs' = 'technicians';
  technicians: any[] = [];
  needs: any[] = [];
  loaded = false;
  toast = '';

  // assign devices to one technician
  editing: any = null;           // the technician
  chosen: any[] = [];            // { id, label }
  search = '';
  results: any[] = [];
  saving = false;

  // pick a technician for a device that needs one
  fixing: any = null;
  fixTechIds: number[] = [];

  ngOnInit() { this.load(); }
  load() {
    this.http.get<any[]>(`${API}/technicians`).subscribe({ next: t => { this.technicians = t; this.loaded = true; }, error: () => this.loaded = true });
    this.http.get<any[]>(`${API}/technicians/needs-technician`).subscribe(n => this.needs = n);
  }
  notify(m: string) { this.toast = m; setTimeout(() => this.toast = '', 3000); }
  err(e: any, fb: string) { return typeof e?.error === 'string' && e.error ? e.error : fb; }

  open(t: any) {
    this.editing = t; this.search = ''; this.results = [];
    this.http.get<any[]>(`${API}/technicians/${t.id}/devices`).subscribe(d => this.chosen = d.map(x => ({ id: x.id, label: `${x.internalId} ${x.name}` })));
  }
  find() {
    if (this.search.trim().length < 2) { this.results = []; return; }
    const params = new HttpParams().set('search', this.search.trim()).set('pageSize', 15);
    this.http.get<any>(`${API}/devices`, { params }).subscribe(r =>
      this.results = (r.devices ?? r.Devices ?? []).filter((d: any) => !this.chosen.some(c => c.id === d.id)));
  }
  add(d: any) { this.chosen.push({ id: d.id, label: `${d.internalId} ${d.deviceTypeName} ${d.brandName} ${d.model}` }); this.results = this.results.filter(x => x.id !== d.id); }
  remove(id: number) { this.chosen = this.chosen.filter(c => c.id !== id); }
  save() {
    this.saving = true;
    this.http.put(`${API}/technicians/${this.editing.id}/devices`, { deviceIds: this.chosen.map(c => c.id) }).subscribe({
      next: () => { this.saving = false; this.editing = null; this.notify('تم الحفظ'); this.load(); },
      error: (e) => { this.saving = false; this.notify(this.err(e, 'تعذر الحفظ')); }
    });
  }

  startFix(d: any) { this.fixing = d; this.fixTechIds = []; }
  toggleFix(id: number) { const i = this.fixTechIds.indexOf(id); if (i >= 0) this.fixTechIds.splice(i, 1); else this.fixTechIds.push(id); }
  saveFix() {
    this.http.put(`${API}/technicians/device/${this.fixing.id}`, { technicianIds: this.fixTechIds }).subscribe({
      next: () => { this.fixing = null; this.notify('تم تعيين الفني'); this.load(); },
      error: (e) => this.notify(this.err(e, 'تعذر الحفظ'))
    });
  }
}
