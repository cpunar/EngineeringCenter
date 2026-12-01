import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { API } from '../../api';
import { ChartComponent } from '../../shared/chart';
import { session, roleLabel } from '../../services/session';

// The vendor's home: what each role needs to see first.
@Component({
  selector: 'app-vendor-home',
  standalone: true,
  imports: [RouterLink, ChartComponent],
  templateUrl: './vendor-home.html'
})
export class VendorHomeComponent implements OnInit {
  private http = inject(HttpClient);
  d: any = null; failed = false;
  name = localStorage.getItem('fullName') || localStorage.getItem('username') || '';
  role = roleLabel(session.role);

  readonly statusText = ['بانتظار الخطاب', 'بانتظار الموافقة', 'مطلوبة', 'مُسندة', 'تم الفحص', 'بانتظار قطعة', 'تم الإصلاح', 'تم التركيب والتشغيل'];
  readonly statusColors = ['#b45309', '#b45309', '#1d4ed8', '#0e7490', '#7c3aed', '#b91c1c', '#15803d', '#65a30d'];
  readonly coverageText = ['خارج العقد', 'ضمان', 'تحت العقد'];
  readonly coverageColors = ['#6b7280', '#15803d', '#1d4ed8'];
  readonly months = ['يناير', 'فبراير', 'مارس', 'أبريل', 'مايو', 'يونيو', 'يوليو', 'أغسطس', 'سبتمبر', 'أكتوبر', 'نوفمبر', 'ديسمبر'];

  ngOnInit() { this.http.get<any>(`${API}/vendor-dashboard`).subscribe({ next: x => this.d = x, error: () => this.failed = true }); }

  get stats() { return this.d?.tickets ?? this.d?.mine; }
  get isEngineer() { return !!this.d?.mine; }
  names(a: any[]) { return (a ?? []).map(x => x.name); }
  counts(a: any[]) { return (a ?? []).map(x => x.count); }
  statusLabels(a: any[]) { return (a ?? []).map(x => this.statusText[x.status]); }
  statusCols(a: any[]) { return (a ?? []).map(x => this.statusColors[x.status]); }
  coverageLabels(a: any[]) { return (a ?? []).map(x => this.coverageText[x.status]); }
  coverageCols(a: any[]) { return (a ?? []).map(x => this.coverageColors[x.status]); }
  monthLabels(a: any[]) { return (a ?? []).map(x => this.months[+x.name.slice(5, 7) - 1]); }
  get hours() { const h = this.stats?.avgResolutionHours; return h == null ? '—' : h; }
  get onTime() { const p = this.stats?.onTimePercent; return p == null ? '—' : p + '%'; }
}
