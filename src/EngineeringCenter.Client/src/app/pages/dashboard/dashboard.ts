import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { API } from '../../api';
import { StatCardComponent } from '../../shared/stat-card';
import { ChartCardComponent } from '../../shared/chart-card';
import { CardSheetComponent } from '../../shared/card-sheet';
import { ChartSheetComponent } from '../../shared/chart-sheet';
import { CardVM, ChartVM, monthName } from '../../shared/dashboard-kit';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [StatCardComponent, ChartCardComponent, CardSheetComponent, ChartSheetComponent],
  templateUrl: './dashboard.html'
})
export class DashboardComponent implements OnInit {
  private http = inject(HttpClient);
  d: any = null;
  ext: any = null;      // summary of outside maintenance (only when a vendor is linked)
  failed = false;

  // what the page shows; rebuilt once whenever data arrives
  months: string[] = [];
  cards: CardVM[] = [];
  maintCards: CardVM[] = [];
  charts: ChartVM[] = [];
  maintCharts: ChartVM[] = [];
  sheetCard: CardVM | null = null;
  sheetChart: ChartVM | null = null;

  states = ['في الخدمة', 'عطلان', 'تحت التقييم', 'خارج المستشفى - صيانة', 'خارج الخدمة'];
  stateColors = ['#15803d', '#b91c1c', '#b45309', '#1d4ed8', '#6b7280'];
  actions = ['صيانة وقائية', 'إصلاح', 'تبديل قطعة', 'معايرة', 'فحص'];

  ngOnInit() {
    this.http.get<any>(`${API}/dashboard`).subscribe({ next: x => { this.d = x; this.build(); }, error: () => this.failed = true });
    this.http.get<any>(`${API}/hospital-service/summary`).subscribe({ next: x => { this.ext = x.linked > 0 ? x : null; this.build(); }, error: () => {} });
  }

  private stageCount(i: number) { return this.d.requests.find((x: any) => x.stage === i)?.count ?? 0; }

  private build() {
    const d = this.d;
    if (!d) return;
    const m = d.maintenance;
    const timeline: any[] = m.timeline ?? [];
    const t = d.trends ?? {};          // optional: monthly history per card, see the backend notes
    const nm = (a: any[]) => (a ?? []).map(x => x.name ?? x.month);

    this.months = (d.trendMonths ?? nm(timeline)).map(monthName);

    const card = (key: string, label: string, value: string | number, tone: CardVM['tone'],
                  link?: string, progress?: CardVM['progress'], fallback?: number[]): CardVM =>
      ({ key, label, value, tone, link, progress, trend: t[key] ?? fallback ?? null });

    const open = [0, 1, 2].reduce((n, i) => n + this.stageCount(i), 0);
    const scheduled = m.overdue + m.upcoming30;
    const cards: CardVM[] = [
      card('devices', 'أجهزة قيد التشغيل', d.devices.total, '', '/devices'),
      card('underWarranty', 'تحت الضمان', d.devices.underWarranty, 'success'),
      card('warrantyExpiring', 'ضمان ينتهي خلال 90 يومًا', d.devices.warrantyExpiring, 'warn', undefined,
        { label: 'من الأجهزة تحت الضمان', value: d.devices.warrantyExpiring, total: d.devices.underWarranty }),
      card('overdue', 'صيانة متأخرة', m.overdue, 'danger', undefined,
        { label: 'من الصيانة المجدولة (متأخرة وقادمة)', value: m.overdue, total: scheduled }),
      card('upcoming30', 'صيانة خلال 30 يومًا', m.upcoming30, 'info', undefined,
        { label: 'من الصيانة المجدولة (متأخرة وقادمة)', value: m.upcoming30, total: scheduled }),
      card('openRequests', 'طلبات مفتوحة', open, '', '/requests',
        { label: 'طلبات تم تسليمها من الطلبات النشطة', value: this.stageCount(3), total: open + this.stageCount(3) }),
    ];
    if (d.contracts) {
      cards.push(card('contracts', 'عقود سارية', d.contracts.active, '', '/contracts',
        { label: 'عقود تنتهي قريبًا', value: d.contracts.expiring, total: d.contracts.active }));
    }
    if (this.ext) {
      cards.push(card('extOpen', 'طلبات صيانة خارجية مفتوحة', this.ext.open, '', '/vendor-tickets',
        { label: 'متأخرة لدى شركة الصيانة', value: this.ext.overdue + this.ext.lateVisits, total: this.ext.open }));
      cards.push(card('extOverdue', 'متأخرة لدى شركة الصيانة', this.ext.overdue + this.ext.lateVisits, 'danger', '/vendor-tickets'));
    }
    if (d.storeCount != null) cards.push(card('storeCount', 'أصناف في المخزن', d.storeCount, '', '/store'));
    this.cards = cards;

    this.maintCards = [
      card('totalEvents', 'إجمالي السجلات', m.totalEvents, '', undefined, undefined, timeline.map(x => x.count)),
      card('totalCost', 'إجمالي التكلفة', m.totalCost, ''),
      card('meanDaysBetween', 'متوسط الأيام بين الصيانات', m.meanDaysBetween ?? '—', ''),
      card('perDevice', 'سجلات لكل جهاز', m.perDevice, ''),
    ];

    // one chart; `tlKey` names its history in d.timelines when the backend provides it
    const mk = (id: string, title: string, type: ChartVM['type'], horizontal: boolean, rows: any[],
                labels: string[], colors: string[] | null, tlKey?: string): ChartVM => {
      const raw: any[] | null = tlKey ? d.timelines?.[tlKey] ?? null : null;
      const tl = raw?.length ? raw.map(s => ({ name: s.name ?? this.states[s.state] ?? '', values: s.values })) : null;
      const tlColors = raw?.length && raw.every(s => s.state != null) ? raw.map(s => this.stateColors[s.state]) : null;
      return { id, title, type, horizontal, labels, data: (rows ?? []).map(x => x.count), colors, timeline: tl, timelineColors: tlColors };
    };
    const by = d.byStatus ?? [];
    this.charts = [
      mk('byStatus', 'حسب الحالة', 'doughnut', false, by, by.map((x: any) => this.states[x.state]), by.map((x: any) => this.stateColors[x.state]), 'byStatus'),
      mk('byBrand', 'حسب الماركة', 'bar', true, d.byBrand, nm(d.byBrand), null, 'byBrand'),
      mk('byType', 'حسب نوع الجهاز', 'bar', true, d.byType, nm(d.byType), null, 'byType'),
      mk('byDepartment', 'حسب القسم', 'bar', true, d.byDepartment, nm(d.byDepartment), null, 'byDepartment'),
      mk('byCompany', 'حسب شركة الصيانة', 'bar', true, d.byCompany, nm(d.byCompany), null, 'byCompany'),
    ];
    this.maintCharts = [
      mk('mTimeline', 'آخر 12 شهرًا', 'line', false, timeline, nm(timeline), null),
      mk('mAction', 'حسب الإجراء', 'doughnut', false, m.byAction, (m.byAction ?? []).map((x: any) => this.actions[x.action]), null),
      mk('mTop', 'الأكثر صيانة', 'bar', true, m.topDevices, nm(m.topDevices), null),
      mk('mCompany', 'حسب الشركة المنفذة', 'bar', true, m.byCompany, nm(m.byCompany), null),
    ];
  }

  // brand x building heat map (unchanged)
  get buildings(): string[] { return [...new Set<string>((this.d?.matrix ?? []).map((x: any) => x.building))]; }
  get brands(): string[] { return [...new Set<string>((this.d?.matrix ?? []).map((x: any) => x.brand))]; }
  cell(b: string, bl: string): number { return this.d.matrix.find((x: any) => x.brand === b && x.building === bl)?.count ?? 0; }
  get maxCell(): number { return Math.max(1, ...(this.d?.matrix ?? []).map((x: any) => x.count)); }
  heat(n: number) { return n ? `color-mix(in srgb, var(--primary) ${Math.round(15 + 70 * n / this.maxCell)}%, transparent)` : 'transparent'; }
}
