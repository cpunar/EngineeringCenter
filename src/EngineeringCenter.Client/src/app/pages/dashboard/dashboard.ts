import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { RouterModule } from '@angular/router';
import { API } from '../../api';
import { ChartComponent } from '../../shared/chart';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [RouterModule, ChartComponent],
  templateUrl: './dashboard.html'
})
export class DashboardComponent implements OnInit {
  private http = inject(HttpClient);
  d: any = null;
  ext: any = null;      // summary of outside maintenance (only when a vendor is linked)
  failed = false;

  states = ['في الخدمة', 'عطلان', 'تحت التقييم', 'خارج المستشفى - صيانة', 'خارج الخدمة'];
  stateColors = ['#248A3D', '#D70015', '#C77700', '#0071E3', '#8E8E93'];
  actions = ['صيانة وقائية', 'إصلاح', 'تبديل قطعة', 'معايرة', 'فحص'];
  stages = ['طلب إمداد', 'قيد التقييم', 'أمر توريد', 'تم التسليم', 'ملغي'];

  ngOnInit() {
    this.http.get<any>(`${API}/dashboard`).subscribe({ next: x => this.d = x, error: () => this.failed = true });
    this.http.get<any>(`${API}/hospital-service/summary`).subscribe({ next: x => this.ext = x.linked > 0 ? x : null, error: () => {} });
  }

  names(a: any[]) { return (a ?? []).map(x => x.name ?? x.month); }
  counts(a: any[]) { return (a ?? []).map(x => x.count); }
  stateLabels() { return (this.d?.byStatus ?? []).map((x: any) => this.states[x.state]); }
  stateCols() { return (this.d?.byStatus ?? []).map((x: any) => this.stateColors[x.state]); }
  actionLabels() { return (this.d?.maintenance.byAction ?? []).map((x: any) => this.actions[x.action]); }
  stageCount(i: number) { return this.d?.requests.find((x: any) => x.stage === i)?.count ?? 0; }
  get openRequests() { return [0, 1, 2].reduce((n, i) => n + this.stageCount(i), 0); }

  get buildings(): string[] { return [...new Set<string>((this.d?.matrix ?? []).map((x: any) => x.building))]; }
  get brands(): string[] { return [...new Set<string>((this.d?.matrix ?? []).map((x: any) => x.brand))]; }
  cell(b: string, bl: string): number { return this.d.matrix.find((x: any) => x.brand === b && x.building === bl)?.count ?? 0; }
  get maxCell(): number { return Math.max(1, ...(this.d?.matrix ?? []).map((x: any) => x.count)); }
  heat(n: number) { return n ? `color-mix(in srgb, var(--primary) ${Math.round(15 + 70 * n / this.maxCell)}%, transparent)` : 'transparent'; }
}
