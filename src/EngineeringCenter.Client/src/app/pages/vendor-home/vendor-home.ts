import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { API } from '../../api';
import { StatCardComponent } from '../../shared/stat-card';
import { ChartCardComponent } from '../../shared/chart-card';
import { CardSheetComponent } from '../../shared/card-sheet';
import { ChartSheetComponent } from '../../shared/chart-sheet';
import { CardVM, ChartVM, monthName } from '../../shared/dashboard-kit';
import { session, roleLabel } from '../../services/session';

// The vendor's home: what each role needs to see first.
@Component({
  selector: 'app-vendor-home',
  standalone: true,
  imports: [StatCardComponent, ChartCardComponent, CardSheetComponent, ChartSheetComponent],
  templateUrl: './vendor-home.html'
})
export class VendorHomeComponent implements OnInit {
  private http = inject(HttpClient);
  d: any = null; failed = false;
  name = localStorage.getItem('fullName') || localStorage.getItem('username') || '';
  role = roleLabel(session.role);

  months: string[] = [];
  cards: CardVM[] = [];
  periodicCards: CardVM[] = [];
  inventoryCards: CardVM[] = [];
  charts: ChartVM[] = [];
  sheetCard: CardVM | null = null;
  sheetChart: ChartVM | null = null;

  readonly statusText = ['بانتظار الخطاب', 'بانتظار الموافقة', 'مطلوبة', 'مُسندة', 'تم الفحص', 'بانتظار قطعة', 'تم الإصلاح', 'تم التركيب والتشغيل'];
  readonly statusColors = ['#b45309', '#b45309', '#1d4ed8', '#0e7490', '#7c3aed', '#b91c1c', '#15803d', '#65a30d'];
  readonly coverageText = ['خارج العقد', 'ضمان', 'تحت العقد'];
  readonly coverageColors = ['#6b7280', '#15803d', '#1d4ed8'];

  ngOnInit() {
    this.http.get<any>(`${API}/vendor-dashboard`).subscribe({ next: x => { this.d = x; this.build(); }, error: () => this.failed = true });
  }

  get stats() { return this.d?.tickets ?? this.d?.mine; }
  get isEngineer() { return !!this.d?.mine; }

  private build() {
    const d = this.d, s = this.stats, t = d.trends ?? {};   // optional monthly history, see the backend notes
    this.months = (d.trendMonths ?? []).map(monthName);

    const card = (key: string, label: string, value: string | number, tone: CardVM['tone'],
                  link?: string, progress?: CardVM['progress']): CardVM =>
      ({ key, label, value, tone, link, progress, trend: t[key] ?? null });

    if (s) {
      const c: CardVM[] = [
        card('open', this.isEngineer ? 'تذاكري المفتوحة' : 'تذاكر مفتوحة', s.open, '', '/tickets'),
        card('overdue', 'متأخرة', s.overdue, 'danger', '/tickets', { label: 'من التذاكر المفتوحة', value: s.overdue, total: s.open }),
        card('waitingForPart', 'بانتظار قطعة', s.waitingForPart, 'warn', undefined, { label: 'من التذاكر المفتوحة', value: s.waitingForPart, total: s.open }),
      ];
      if (!this.isEngineer) {
        c.push(card('unassigned', 'بانتظار الإسناد', s.unassigned, ''));
        c.push(card('awaiting', 'بانتظار خطاب أو موافقة', s.awaitingLetter + s.awaitingApproval, 'warn'));
      }
      const onTime = s.onTimePercent;
      c.push(card('onTime', 'الالتزام بالموعد (6 أشهر)', onTime == null ? '—' : onTime + '%', 'success', undefined,
        onTime == null ? undefined : { label: 'نسبة التذاكر المنجزة في موعدها', value: onTime, total: 100 }));
      c.push(card('avgHours', 'متوسط ساعات الإنجاز', s.avgResolutionHours ?? '—', 'info'));
      this.cards = c;

      const labels = (a: any[], text: string[]) => (a ?? []).map(x => text[x.status]);
      const cols = (a: any[], pal: string[]) => (a ?? []).map(x => pal[x.status]);
      const counts = (a: any[]) => (a ?? []).map(x => x.count);
      const names = (a: any[]) => (a ?? []).map(x => x.name);
      const tl = (key: string) => {
        const raw: any[] | null = d.timelines?.[key] ?? null;
        return raw?.length ? raw.map(r => ({ name: r.name, values: r.values })) : null;
      };
      const mk = (id: string, title: string, type: ChartVM['type'], horizontal: boolean, rows: any[],
                  lb: string[], colors: string[] | null): ChartVM =>
        ({ id, title, type, horizontal, labels: lb, data: counts(rows), colors, timeline: tl(id), timelineColors: null });

      this.charts = [
        mk('byStatus', 'التذاكر المفتوحة حسب الحالة', 'doughnut', false, s.byStatus, labels(s.byStatus, this.statusText), cols(s.byStatus, this.statusColors)),
        mk('closedPerMonth', 'المغلقة شهريًا', 'bar', false, s.closedPerMonth, (s.closedPerMonth ?? []).map((x: any) => monthName(x.name)), null),
      ];
      if (!this.isEngineer) {
        this.charts.push(
          mk('byClient', 'المفتوحة حسب العميل', 'bar', true, s.byClient, names(s.byClient), null),
          mk('workload', 'عبء العمل حسب المهندس', 'bar', true, s.workload, names(s.workload), null),
          mk('byCoverage', 'حسب التغطية', 'doughnut', false, s.byCoverage, labels(s.byCoverage, this.coverageText), cols(s.byCoverage, this.coverageColors)),
        );
      }
    }

    const p = d.periodic;
    this.periodicCards = p ? [
      card('periodicActive', 'خطط فعّالة', p.active, '', '/plans'),
      card('periodicLate', 'زيارات متأخرة', p.late, 'danger', '/plans', { label: 'من الخطط الفعّالة', value: p.late, total: p.active }),
      card('periodicDueSoon', 'خلال 30 يومًا', p.dueSoon, 'warn', '/plans', { label: 'من الخطط الفعّالة', value: p.dueSoon, total: p.active }),
    ] : [];

    const i = d.inventory;
    this.inventoryCards = i ? [
      card('invParts', 'أصناف القطع', i.parts, '', '/inventory'),
      card('invLow', 'تحت الحد الأدنى', i.lowCount, 'danger', '/inventory', { label: 'من أصناف القطع', value: i.lowCount, total: i.parts }),
      card('invPending', 'طلبات قطع بانتظار القرار', i.pendingRequests, 'warn', '/inventory'),
      card('invOutOfStock', 'طلبات غير متوفرة', i.outOfStockRequests, 'danger', '/inventory'),
      card('invPurchases', 'طلبات شراء مفتوحة', i.openPurchases, 'info', '/inventory'),
      card('invFaulty', 'قطع تالفة لم تُتلف', i.faultyParts, ''),
    ] : [];
  }
}
