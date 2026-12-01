import { Component, OnInit, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { API } from '../../api';

@Component({
  selector: 'app-audit',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './audit.html'
})
export class AuditComponent implements OnInit {
  private http = inject(HttpClient);
  items: any[] = [];
  total = 0;
  page = 1;
  pageSize = 50;
  entityType = '';
  actor = '';
  loaded = false;

  get pages() { return Math.max(1, Math.ceil(this.total / this.pageSize)); }
  ngOnInit() { this.load(); }
  load() {
    let p = new HttpParams().set('page', this.page).set('pageSize', this.pageSize);
    if (this.entityType) p = p.set('entityType', this.entityType);
    if (this.actor.trim()) p = p.set('actor', this.actor.trim());
    this.http.get<any>(`${API}/audit`, { params: p }).subscribe({
      next: r => { this.items = r.items ?? r.Items ?? []; this.total = r.total ?? r.Total ?? 0; this.loaded = true; },
      error: () => this.loaded = true
    });
  }
  search() { this.page = 1; this.load(); }
  go(d: number) { this.page = Math.min(this.pages, Math.max(1, this.page + d)); this.load(); }
}
