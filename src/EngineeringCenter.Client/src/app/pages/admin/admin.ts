import { Component, OnInit } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { session, roleLabel, HOSPITAL_ROLE_OPTIONS, VENDOR_ROLE_OPTIONS, ROLE_VALUES, PRIVILEGED_ROLE_VALUES } from '../../services/session';
import { FormsModule } from '@angular/forms';

@Component({
  selector: 'app-admin',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './admin.html',
  styleUrl: './admin.css'
})

export class AdminComponent implements OnInit {
  activeTab = 'users'; // Default tab
  // IT may only hand out operational roles once duties are separated; management can hand out any role.
  roleOptions = (session.orgType === 'Vendor' ? VENDOR_ROLE_OPTIONS : HOSPITAL_ROLE_OPTIONS)
    .filter(r => !session.isRestrictedIT || !PRIVILEGED_ROLE_VALUES.includes(r.value));
  // management sees the users screen only; the system screens belong to IT
  isIT = session.isOrgAdmin;
  roleLabel = roleLabel;
  get isVendor() { return session.orgType === 'Vendor'; }
  
  // Lists
  users: any[] = [];
  companies: any[] = [];
  departments: any[] = [];
  types: any[] = [];
  brands: any[] = [];

  // Add Lookup Item
  newItemName = '';

  // Add / Edit User Form State
  isUserModalOpen = false;
  isEditMode = false;          // false = creating a user, true = editing one
  editingUserId: number | null = null;
  newUser: any = { 
    username: '', 
    password: '', 
    fullName: '', 
    role: 0, // stored role number
    isActive: true,
    departmentIds: [],
    hasOverview: false, isRequestsOfficer: false, isStoreKeeper: false
  };

  // Excel Import State
  selectedFile: File | null = null;
  isUploading = false;
  uploadMessage = '';

  constructor(private http: HttpClient) {}

  ngOnInit() {
    this.loadAll();
  }

  loadAll() {
    this.http.get<any[]>('http://localhost:5202/api/users').subscribe(data => this.users = data);
    this.http.get<any[]>('http://localhost:5202/api/lookups/companies').subscribe(data => this.companies = data);
    this.http.get<any[]>('http://localhost:5202/api/lookups/departments').subscribe(data => this.departments = data);
    this.http.get<any[]>('http://localhost:5202/api/lookups/types').subscribe(data => this.types = data);
    this.http.get<any[]>('http://localhost:5202/api/lookups/brands').subscribe(data => this.brands = data);
  }

  setTab(tab: string) {
    this.activeTab = tab;
    this.newItemName = '';
    this.uploadMessage = '';
    this.selectedFile = null;
    this.report = null;
  }

  // --- LOOKUP METHODS (Companies, Brands, etc.) ---
  addItem() {
    if (!this.newItemName.trim()) return;
    const payload = { name: this.newItemName };
    
    this.http.post(`http://localhost:5202/api/lookups/${this.activeTab}`, payload).subscribe({
      next: () => {
        alert('تمت الإضافة بنجاح (Added successfully)');
        this.newItemName = '';
        this.loadAll();
      },
      error: (err) => alert(err.error || 'حدث خطأ (Error)')
    });
  }

  deleteItem(id: number) {
    if (!confirm('هل أنت متأكد من الحذف؟ (Are you sure you want to delete?)')) return;

    this.http.delete(`http://localhost:5202/api/lookups/${this.activeTab}/${id}`).subscribe({
      next: () => {
        this.loadAll(); // Refresh the list
      },
      error: (err) => alert(err.error || 'حدث خطأ أثناء الحذف')
    });
  }

  editItem(item: any) {
    const newName = prompt('أدخل الاسم الجديد (Enter new name):', item.name || item.nameAr);
    if (!newName || newName.trim() === '') return;

    const payload = { name: newName.trim() };
    
    this.http.put(`http://localhost:5202/api/lookups/${this.activeTab}/${item.id}`, payload).subscribe({
      next: () => {
        this.loadAll();
      },
      error: (err) => alert(err.error || 'حدث خطأ أثناء التعديل')
    });
  }

  // --- DEPARTMENT METHODS (Admin only on the server) ---
  editDepartment(dept: any) {
    const newName = prompt('أدخل الاسم الجديد للقسم (Enter new department name):', dept.nameAr);
    if (!newName || newName.trim() === '') return;

    this.http.put(`http://localhost:5202/api/departments/${dept.id}`, { nameAr: newName.trim() }).subscribe({
      next: () => this.loadAll(),
      error: (err) => alert(err.error || 'حدث خطأ أثناء التعديل')
    });
  }

  deleteDepartment(dept: any) {
    if (!confirm(`هل أنت متأكد من حذف القسم "${dept.nameAr}"؟ (Delete this department?)`)) return;

    this.http.delete(`http://localhost:5202/api/departments/${dept.id}`).subscribe({
      next: () => this.loadAll(),
      error: (err) => alert(err.error || 'حدث خطأ أثناء الحذف')
    });
  }

  // --- USER METHODS ---

  // Open the modal empty, to create a new user
  openUserModal() {
    this.isEditMode = false;
    this.editingUserId = null;
    this.isUserModalOpen = true;
    this.newUser = { username: '', password: '', fullName: '', role: this.roleOptions[0].value, isActive: true, departmentIds: [], hasOverview: false, isRequestsOfficer: false, isStoreKeeper: false };
  }

  // Open the modal pre-filled, to edit an existing user
  openEditUserModal(user: any) {
    this.isEditMode = true;
    this.editingUserId = user.id;
    this.isUserModalOpen = true;
    this.newUser = {
      username: user.username,                       // shown but not editable
      password: '',                                  // empty = keep current password
      fullName: user.fullName,
      role: ROLE_VALUES[user.role] ?? 0,             // API list returns the role as text
      isActive: user.isActive,
      departmentIds: [...(user.departmentIds || [])],
      hasOverview: !!user.hasOverview, isRequestsOfficer: !!user.isRequestsOfficer, isStoreKeeper: !!user.isStoreKeeper
    };
  }

  closeUserModal() {
    this.isUserModalOpen = false;
  }

  getTabClass(tabName: string) {
    return this.activeTab === tabName ? 'nav-btn active-tab' : 'nav-btn';
  }

  // Used by the department checkboxes so they show as ticked when editing
  isDeptSelected(deptId: number): boolean {
    return this.newUser.departmentIds.includes(deptId);
  }

  onDeptChange(deptId: number, event: any) {
    if (event.target.checked) {
      if (!this.newUser.departmentIds.includes(deptId)) {
        this.newUser.departmentIds.push(deptId);
      }
    } else {
      this.newUser.departmentIds = this.newUser.departmentIds.filter((id: number) => id !== deptId);
    }
  }

  saveUser() {
    if (this.isEditMode) {
      this.updateUser();
    } else {
      this.createUser();
    }
  }

  private createUser() {
    if (!this.newUser.username || !this.newUser.password) {
      alert('يرجى إدخال اسم المستخدم وكلمة المرور (Username and Password required)');
      return;
    }

    this.http.post('http://localhost:5202/api/users', { ...this.newUser, role: Number(this.newUser.role) }).subscribe({
      next: () => {
        alert('تم إنشاء المستخدم بنجاح (User created successfully)');
        this.closeUserModal();
        this.loadAll();
      },
      error: (err) => alert(err.error || 'حدث خطأ (Error)')
    });
  }

  private updateUser() {
    if (this.editingUserId === null) return;

    const payload = {
      fullName: this.newUser.fullName,
      role: Number(this.newUser.role),
      isActive: this.newUser.isActive,
      password: this.newUser.password || null,   // null/empty keeps the old password
      departmentIds: this.newUser.departmentIds,
      hasOverview: this.newUser.hasOverview, isRequestsOfficer: this.newUser.isRequestsOfficer, isStoreKeeper: this.newUser.isStoreKeeper
    };

    this.http.put(`http://localhost:5202/api/users/${this.editingUserId}`, payload).subscribe({
      next: () => {
        alert('تم تحديث المستخدم بنجاح (User updated successfully)');
        this.closeUserModal();
        this.loadAll();
      },
      error: (err) => alert(err.error || 'حدث خطأ (Error)')
    });
  }

  deleteUser(user: any) {
    if (!confirm(`هل أنت متأكد من حذف المستخدم "${user.username}"؟ (Delete this user?)`)) return;

    this.http.delete(`http://localhost:5202/api/users/${user.id}`).subscribe({
      next: () => this.loadAll(),
      error: (err) => alert(err.error || 'حدث خطأ أثناء الحذف')
    });
  }

  // --- EXCEL IMPORT METHODS ---
  onFileSelected(event: any) {
    const file: File = event.target.files[0];
    if (file) {
      this.selectedFile = file;
    }
  }

  // ---- import: preview first, then confirm. Nothing is saved until the user confirms. ----
  report: any = null;          // result of the last preview / import
  confirmed = false;           // true once the report is of a real import

  private sendFile(url: string, done: (r: any) => void) {
    if (!this.selectedFile) return;
    this.isUploading = true;
    this.uploadMessage = '';
    const formData = new FormData();
    formData.append('file', this.selectedFile);
    this.http.post<any>(url, formData).subscribe({
      next: r => { this.isUploading = false; done(r); },
      error: err => {
        this.isUploading = false;
        this.report = null;
        this.uploadMessage = '❌ ' + (typeof err.error === 'string' && err.error ? err.error : 'تعذر قراءة الملف');
      }
    });
  }

  previewExcel() {
    this.report = null; this.confirmed = false;
    this.sendFile('http://localhost:5202/api/import/preview', r => this.report = r);
  }

  confirmImport() {
    if (!this.report || this.report.fatal || this.report.imported === 0) return;
    this.sendFile('http://localhost:5202/api/import/excel', r => {
      this.report = r; this.confirmed = !!r.committed;
      if (r.committed) {
        this.selectedFile = null; this.loadAll();
        this.columns = r.columns ?? [];
        this.importedTotal = r.imported;
        this.fixRows = this.toFixRows(r);          // rejected rows go to the fix screen; nothing is lost
      }
    });
  }

  // ---- fixing rejected rows on screen ----
  columns: string[] = [];
  fixRows: any[] = [];
  importedTotal = 0;
  fixMessage = '';

  private toFixRows(r: any): any[] {
    return (r.issues ?? []).filter((i: any) => i.status === 'rejected').map((i: any) => ({
      row: i.row, cells: Object.fromEntries(this.columns.map(c => [c, i.values[c] ?? ''])),
      fields: i.fields ?? {}, messages: i.messages ?? [], ok: false
    }));
  }

  hasFieldErrors(r: any): boolean { return Object.keys(r.fields ?? {}).length > 0; }
  get fixPending(): number { return this.fixRows.filter(r => !r.ok).length; }
  get fixReady(): number { return this.fixRows.filter(r => r.ok).length; }

  private sendFixed(commit: boolean) {
    if (this.fixRows.length === 0 || this.isUploading) return;
    this.isUploading = true; this.fixMessage = '';
    const rows = this.fixRows.map(r => ({ row: r.row, cells: r.cells }));
    this.http.post<any>('http://localhost:5202/api/import/rows', { commit, rows }).subscribe({
      next: r => {
        this.isUploading = false;
        if (r.fatal) { this.fixMessage = '❌ ' + r.fatal; return; }
        const byRow = new Map<number, any>((r.issues ?? []).map((i: any) => [i.row, i]));
        if (commit) {
          this.importedTotal += r.imported;
          const left = this.fixRows.filter(x => byRow.get(x.row)?.status === 'rejected');
          this.fixRows = left.map(x => { const i = byRow.get(x.row); return { ...x, fields: i.fields, messages: i.messages, ok: false }; });
          this.fixMessage = `✅ تم استيراد ${r.imported} صف. مكرر: ${r.duplicates}. المتبقي للتصحيح: ${this.fixRows.length}`;
          this.loadAll();
        } else {
          this.fixRows = this.fixRows.map(x => {
            const i = byRow.get(x.row);
            return i?.status === 'rejected' ? { ...x, fields: i.fields, messages: i.messages, ok: false }
                 : { ...x, fields: {}, messages: i?.status === 'duplicate' ? i.messages : [], ok: i?.status !== 'duplicate' };
          });
          this.fixMessage = `سليم: ${r.imported} · مكرر: ${r.duplicates} · ما زال به خطأ: ${r.rejected}`;
        }
      },
      error: err => { this.isUploading = false; this.fixMessage = '❌ ' + (typeof err.error === 'string' && err.error ? err.error : 'تعذر الفحص'); }
    });
  }

  recheckFixed() { this.sendFixed(false); }
  importFixed() { this.sendFixed(true); }
  removeFixRow(i: number) { this.fixRows.splice(i, 1); }
  editedCell(r: any, c: string) { r.ok = false; delete r.fields[c]; }

  // stop: keep what was imported, hand back what was not, and close the fix screen
  stopFixing() {
    if (this.fixRows.length > 0 && !confirm(`سيتم تجاهل ${this.fixRows.length} صف لم يُستورد. سيُنزَّل ملف بها أولًا. متابعة؟`)) return;
    this.downloadRows(this.fixRows.map(r => ({ row: r.row, messages: r.messages, values: r.cells })));
    this.fixRows = [];
    this.fixMessage = '';
  }

  resetImport() { this.report = null; this.confirmed = false; this.selectedFile = null; this.uploadMessage = ''; this.fixRows = []; this.fixMessage = ''; }

  statusLabel(s: string) { return s === 'rejected' ? '❌ مرفوض' : s === 'duplicate' ? '⏭️ مكرر' : '⚠️ تنبيه'; }

  private download(blob: Blob, name: string) {
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob); a.download = name; a.click();
    setTimeout(() => URL.revokeObjectURL(a.href), 1000);
  }

  downloadTemplate() {
    this.http.get('http://localhost:5202/api/import/template', { responseType: 'blob' })
      .subscribe({ next: b => this.download(b, 'devices-template.xlsx'), error: () => this.uploadMessage = '❌ تعذر تنزيل النموذج' });
  }

  // every row that was not imported, with its original values, so the user can fix it and upload again
  downloadUnimported() {
    this.downloadRows((this.report?.issues ?? []).filter((i: any) => i.status !== 'warning'));
  }

  downloadRows(rows: { row: number; messages: string[]; values: Record<string, string> }[]) {
    if (rows.length === 0) return;
    const cols: string[] = [];
    rows.forEach(i => Object.keys(i.values).forEach(k => { if (!cols.includes(k)) cols.push(k); }));
    const esc = (v: any) => '"' + String(v ?? '').replace(/"/g, '""') + '"';
    const lines = [['الصف', 'السبب', ...cols].map(esc).join(',')];
    rows.forEach(i => lines.push([i.row, i.messages.join(' | '), ...cols.map(c => i.values[c] ?? '')].map(esc).join(',')));
    this.download(new Blob(['\ufeff' + lines.join('\r\n')], { type: 'text/csv;charset=utf-8' }), 'import-not-imported.csv');
  }
}
