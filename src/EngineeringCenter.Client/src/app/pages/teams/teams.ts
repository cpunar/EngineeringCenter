import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { API } from '../../api';
import { session, roleLabel } from '../../services/session';

@Component({
  selector: 'app-teams',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './teams.html'
})
export class TeamsComponent implements OnInit {
  private http = inject(HttpClient);
  teams: any[] = [];
  people: any[] = [];       // engineers and team leads that can join a team
  loaded = false;
  toast = '';
  editing: any = null;
  open: any = null;         // team whose members are shown
  roleLabel = roleLabel;

  get canEdit() { return session.role === 'VendorIT'; }

  ngOnInit() { this.load(); }
  load() {
    this.http.get<any[]>(`${API}/teams`).subscribe({ next: t => { this.teams = t; this.loaded = true; }, error: () => this.loaded = true });
    if (this.canEdit) {
      this.http.get<any[]>(`${API}/users`).subscribe(u =>
        this.people = u.filter(x => x.isActive && (x.role === 'FieldEngineer' || x.role === 'TeamLead')));
    }
  }
  notify(m: string) { this.toast = m; setTimeout(() => this.toast = '', 3000); }
  err(e: any, fb: string) { return typeof e?.error === 'string' && e.error ? e.error : fb; }

  openNew() { this.editing = { id: null, name: '', leadUserId: null, isActive: true, memberIds: [] as number[] }; }
  openEdit(t: any) {
    this.editing = { id: t.id, name: t.name, leadUserId: t.leadUserId, isActive: t.isActive, memberIds: t.members.map((m: any) => m.userId) };
  }
  toggle(id: number) {
    const a: number[] = this.editing.memberIds; const i = a.indexOf(id);
    if (i >= 0) a.splice(i, 1); else a.push(id);
  }
  save() {
    const e = this.editing;
    if (!e.name?.trim()) return;
    const body = { name: e.name.trim(), leadUserId: e.leadUserId || null, isActive: e.isActive, memberIds: e.memberIds };
    const req = e.id ? this.http.put(`${API}/teams/${e.id}`, body) : this.http.post(`${API}/teams`, body);
    req.subscribe({ next: () => { this.editing = null; this.notify('تم الحفظ'); this.load(); }, error: (er) => this.notify(this.err(er, 'تعذر الحفظ')) });
  }
  remove(t: any) {
    if (!confirm(`حذف الفريق «${t.name}»؟`)) return;
    this.http.delete(`${API}/teams/${t.id}`).subscribe({ next: () => this.load(), error: (er) => this.notify(this.err(er, 'تعذر الحذف')) });
  }
}
