import { Component } from '@angular/core';
import { session, roleLabel } from '../../services/session';

@Component({
  selector: 'app-vendor-home',
  standalone: true,
  template: `
    <div class="page-head"><div><h1>أهلًا {{ name }}</h1><p class="muted small">{{ role }}</p></div></div>
    <div class="card empty">شاشاتك قيد الإضافة. ستظهر هنا في الإصدارات القادمة.</div>`
})
export class VendorHomeComponent {
  name = localStorage.getItem('fullName') || localStorage.getItem('username') || '';
  role = roleLabel(session.role);
}
