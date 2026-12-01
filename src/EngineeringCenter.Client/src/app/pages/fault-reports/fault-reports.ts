import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { API } from '../../api';

@Component({
  selector: 'app-fault-reports',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './fault-reports.html'
})
export class FaultReportsComponent implements OnInit {
  private http = inject(HttpClient);
  handled = false;
  items: any[] = [];
  loaded = false;
  toast = '';
  handling: any = null;
  note = '';

  ngOnInit() { this.load(); }
  load() {
    this.loaded = false;
    this.http.get<any[]>(`${API}/fault-reports`, { params: { handled: this.handled } }).subscribe({
      next: d => { this.items = d; this.loaded = true; }, error: () => this.loaded = true
    });
  }
  setTab(h: boolean) { this.handled = h; this.load(); }
  notify(m: string) { this.toast = m; setTimeout(() => this.toast = '', 3000); }
  start(r: any) { this.handling = r; this.note = ''; }
  confirm() {
    this.http.post(`${API}/fault-reports/${this.handling.id}/handle`, { note: this.note || null }).subscribe({
      next: () => { this.handling = null; this.notify('تم تسجيل المراجعة'); this.load(); },
      error: (e) => this.notify(typeof e?.error === 'string' ? e.error : 'تعذر الحفظ')
    });
  }
}
