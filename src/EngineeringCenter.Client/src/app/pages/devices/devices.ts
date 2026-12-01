import { Component, OnInit } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { session } from '../../services/session';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { API, HOST } from '../../api';
import { OcrScanComponent } from '../../shared/ocr-scan';
import { Device, PaginatedResult } from '../../models/device.model';

@Component({
  selector: 'app-devices',
  standalone: true,
  imports: [CommonModule, FormsModule, OcrScanComponent],
  templateUrl: './devices.html',
  styleUrl: './devices.css'
})
export class DevicesComponent implements OnInit {
  devices: Device[] = [];
  totalCount = 0;
  page = 1;
  pageSize = 20;
  searchTerm = '';

  // multi-select filters (facets)
  sel: Record<string, number[]> = { departmentIds: [], brandIds: [], typeIds: [], states: [], companyIds: [], buildingIds: [] };
  facets: any = null;
  facetOpen: Record<string, boolean> = { states: true, departmentIds: true, brandIds: false, typeIds: false, companyIds: false, buildingIds: false };
  facetGroups = [
    { key: 'states', src: 'states', label: 'الحالة' },
    { key: 'departmentIds', src: 'departments', label: 'القسم' },
    { key: 'brandIds', src: 'brands', label: 'الماركة' },
    { key: 'typeIds', src: 'types', label: 'نوع الجهاز' },
    { key: 'companyIds', src: 'companies', label: 'شركة الصيانة' },
    { key: 'buildingIds', src: 'buildings', label: 'المبنى' }
  ];
  facetsMobile = false;

  // bulk selection + maintenance
  selected = new Set<number>();
  bulkOpen = false;
  bulk: any = null;
  bulkParts: string[] = [];
  actionOptions = [
    { v: 0, l: 'صيانة وقائية' }, { v: 1, l: 'إصلاح' }, { v: 2, l: 'تبديل قطعة' }, { v: 3, l: 'معايرة' }, { v: 4, l: 'فحص' }
  ];
  actionLabel(a: number) { return this.actionOptions.find(o => o.v === a)?.l ?? ''; }
  get maintCompanies() { return this.companies.filter((c: any) => c.isMaintenance !== false); }
  get isAdmin() { return session.isAdmin; }

  departments: any[] = [];
  brands: any[] = [];
  deviceTypes: any[] = [];
  docTypes: any[] = []; // <-- Added for Process Guides

  selectedDevice: Device | null = null;
  documentType = '';
  selectedFile: File | null = null;

  viewingDeviceId: number | null = null;
  deviceDetails: any = null;
  deviceDocuments: any[] = [];
  deviceEvents: any[] = [];
  allTechnicians: any[] = [];
  deviceTechIds: number[] = [];
  needsTechnician = false;
  deviceContracts: any[] = [];

  showFilters = false;
  toast = '';
  isAddDeviceModalOpen = false;
  companies: any[] = []; 
  newDevice: any = this.emptyDevice();
  scanned(v: { model: string; serial: string }) {      // values the person confirmed after scanning the nameplate
    if (v.model) this.newDevice.model = v.model;
    if (v.serial) this.newDevice.serial = v.serial;
  }

  stateOptions = [
    { v: 0, l: 'في الخدمة' }, { v: 1, l: 'عطلان' }, { v: 2, l: 'تحت التقييم' },
    { v: 3, l: 'خارج المستشفى - صيانة' }, { v: 4, l: 'خارج الخدمة' }
  ];
  stateLabel(s: number) { return this.stateOptions.find(o => o.v === s)?.l ?? ''; }
  stateClass(s: number) { return ['success', 'danger', 'warn', 'info', 'neutral'][s] ?? 'neutral'; }
  get totalPages() { return Math.max(1, Math.ceil(this.totalCount / this.pageSize)); }

  emptyDevice() {
    return {
      departmentId: null, deviceTypeName: '', brandName: '', model: '', serial: '', notes: '',
      custodianName: '', custodianPhone: '', deviceState: 0, hasMaintenanceContract: false, maintenanceCompanyId: null
    };
  }

  notify(msg: string) { this.toast = msg; setTimeout(() => this.toast = '', 3000); }
  errText(err: any, fallback: string) { return typeof err?.error === 'string' && err.error ? err.error : fallback; }

  isExportModalOpen = false;
  exportColumns = {
    ID: true, Type: true, Brand: true, Model: true, 
    Serial: true, Department: true, State: true, Company: true, Notes: true, Custodian: true, Phone: true
  };

  constructor(private http: HttpClient) {}

  ngOnInit() {
    this.loadDropdowns();
    this.loadDevices();
    this.loadCompanies();
    this.http.get<any[]>(`${API}/lookups/doctypes`).subscribe(data => this.docTypes = data); // <-- Added
  }

  loadDropdowns() {
    this.http.get<any[]>(`${API}/devices/allowed-departments`).subscribe(d => this.departments = d);
    this.http.get<any[]>(`${API}/lookups/brands`).subscribe(b => this.brands = b);
    this.http.get<any[]>(`${API}/lookups/types`).subscribe(t => this.deviceTypes = t);
  }

  private filterParams(): HttpParams {
    let p = new HttpParams();
    if (this.searchTerm.trim()) p = p.set('search', this.searchTerm.trim());
    for (const k of Object.keys(this.sel)) for (const v of this.sel[k]) p = p.append(k, v);
    return p;
  }

  loadDevices() {
    const params = this.filterParams().set('page', this.page).set('pageSize', this.pageSize);
    this.http.get<any>(`${API}/devices`, { params }).subscribe({
      next: (data) => {
        this.devices = data.devices || data.Devices || [];
        this.totalCount = data.totalCount || data.TotalCount || 0;
      },
      error: (err) => {
        if (err.status === 401) { localStorage.removeItem('token'); window.location.href = '/login'; }
      }
    });
    this.http.get<any>(`${API}/devices/facets`, { params: this.filterParams() }).subscribe(f => this.facets = f);
  }

  facetItems(src: string): any[] { return this.facets?.[src] ?? []; }
  isSel(key: string, id: number) { return this.sel[key].includes(id); }
  toggleFacet(key: string, id: number) {
    const arr = this.sel[key];
    const i = arr.indexOf(id);
    if (i >= 0) arr.splice(i, 1); else arr.push(id);
    this.applyFilters();
  }
  get activeFilterCount() { return Object.values(this.sel).reduce((n, a) => n + a.length, 0); }
  facetLabel(key: string, it: any) { return key === 'states' ? this.stateLabel(it.id) : it.name; }
  applyFilters() { this.page = 1; this.selected.clear(); this.loadDevices(); }
  
  clearFilters() {
    for (const k of Object.keys(this.sel)) this.sel[k] = [];
    this.searchTerm = '';
    this.pageSize = 20;
    this.applyFilters();
  }

  triggerSearch() { this.applyFilters(); }
  showAll() { this.pageSize = 5000; this.applyFilters(); }
  nextPage() { if (this.page * this.pageSize < this.totalCount) { this.page++; this.loadDevices(); } }
  prevPage() { if (this.page > 1) { this.page--; this.loadDevices(); } }

  // --- EXPORT ---
  openExportModal() { this.isExportModalOpen = true; }
  closeExportModal() { this.isExportModalOpen = false; }

  downloadExcel() {
    const selectedColumns = Object.keys(this.exportColumns).filter(key => (this.exportColumns as any)[key]);
    if (selectedColumns.length === 0) return alert('يرجى اختيار عمود واحد على الأقل');

    const payload = { search: this.searchTerm, columns: selectedColumns, ...this.sel };

    this.http.post(`${API}/devices/export`, payload, { responseType: 'blob' }).subscribe({
      next: (blob) => {
        const url = window.URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = `Devices_Export_${new Date().toISOString().slice(0,10)}.xlsx`;
        document.body.appendChild(a); a.click();
        window.URL.revokeObjectURL(url); a.remove();
        this.closeExportModal();
      },
      error: () => alert('حدث خطأ أثناء التصدير')
    });
  }

  // --- DOCUMENTS & CRUD ---
  openUploadModal(device: Device) { this.selectedDevice = device; this.documentType = ''; this.selectedFile = null; }
  closeModal() { this.selectedDevice = null; }
  onFileSelected(event: any) { const file = event.target.files[0]; if (file) this.selectedFile = file; }
  
  uploadFile() {
    if (!this.selectedFile || !this.selectedDevice || !this.documentType) return;
    const formData = new FormData();
    formData.append('file', this.selectedFile);
    formData.append('deviceId', this.selectedDevice.id.toString());
    formData.append('documentTypeName', this.documentType);
    const deviceId = this.selectedDevice.id;
    this.http.post(`${API}/documents/upload`, formData).subscribe({
      next: () => {
        this.notify('تم الرفع بنجاح');
        this.selectedFile = null; this.documentType = '';
        const input = document.getElementById('docFile') as HTMLInputElement | null;
        if (input) input.value = '';
        this.viewDetails(deviceId);
      },
      error: (err) => this.notify(this.errText(err, 'تعذر رفع الملف'))
    });
  }

  viewDetails(deviceId: number) {
    this.viewingDeviceId = deviceId; this.deviceDetails = null; this.deviceDocuments = []; this.deviceEvents = []; this.deviceContracts = []; this.deviceTechIds = []; this.needsTechnician = false;
    this.selectedDevice = this.devices.find(d => d.id === deviceId) ?? ({ id: deviceId } as Device);
    this.http.get<any>(`${API}/devices/${deviceId}`).subscribe(data => {
      this.deviceDetails = data.device || data.Device;
      this.deviceDocuments = data.documents || data.Documents || [];
      this.deviceEvents = data.events || data.Events || [];
      this.deviceContracts = data.contracts || data.Contracts || [];
    });
    this.loadTechnicians(deviceId);
  }

  loadTechnicians(deviceId: number) {
    this.http.get<any[]>(`${API}/technicians`).subscribe({ next: t => this.allTechnicians = t, error: () => {} });
    this.http.get<any>(`${API}/technicians/device/${deviceId}`).subscribe({
      next: r => { this.deviceTechIds = (r.technicians ?? r.Technicians ?? []).map((x: any) => x.technicianUserId); this.needsTechnician = !!(r.needsTechnician ?? r.NeedsTechnician); },
      error: () => {}   // device outside the engineer's own departments: no assignment section
    });
  }
  toggleTech(id: number) { const i = this.deviceTechIds.indexOf(id); if (i >= 0) this.deviceTechIds.splice(i, 1); else this.deviceTechIds.push(id); }
  saveTechnicians() {
    if (!this.viewingDeviceId) return;
    this.http.put(`${API}/technicians/device/${this.viewingDeviceId}`, { technicianIds: this.deviceTechIds }).subscribe({
      next: () => { this.notify('تم حفظ الفنيين'); this.needsTechnician = false; },
      error: (err) => this.notify(this.errText(err, 'تعذر الحفظ'))
    });
  }

  closeDetailsModal() { this.viewingDeviceId = null; }
  getFullUrl(filePath: string) { return `${HOST}${filePath}`; }

  saveDeviceDetails() {
    if (!this.deviceDetails) return;
    const payload = { model: this.deviceDetails.model, serial: this.deviceDetails.serial, notes: this.deviceDetails.notes, custodianName: this.deviceDetails.custodianName, custodianPhone: this.deviceDetails.custodianPhone, deviceState: Number(this.deviceDetails.deviceState), maintenanceCompanyId: this.deviceDetails.maintenanceCompanyId || null, warrantyStart: this.deviceDetails.warrantyStart || null, warrantyEnd: this.deviceDetails.warrantyEnd || null };
    this.http.put(`${API}/devices/${this.deviceDetails.id}`, payload).subscribe({
      next: () => { this.notify('تم الحفظ'); this.closeDetailsModal(); this.loadDevices(); },
      error: (err) => this.notify(this.errText(err, 'تعذر الحفظ'))
    });
  }

  openAddDeviceModal() {
    this.newDevice = this.emptyDevice();
    if (this.departments.length === 1) this.newDevice.departmentId = this.departments[0].id;
    this.isAddDeviceModalOpen = true;
  }
  closeAddDeviceModal() { this.isAddDeviceModalOpen = false; }
  saveNewDevice() {
    this.http.post(`${API}/devices`, this.newDevice).subscribe({
      next: () => { this.notify('تمت الإضافة'); this.closeAddDeviceModal(); this.loadDevices(); this.loadDropdowns(); },
      error: (err) => this.notify(this.errText(err, 'تعذرت الإضافة'))
    });
  }

  loadCompanies() { this.http.get<any[]>(`${API}/companies`).subscribe(d => this.companies = d); }

  deleteDocument(docId: number) {
    if (!confirm('هل أنت متأكد من الحذف؟')) return;
    this.http.delete(`${API}/documents/${docId}`).subscribe(() => {
      this.deviceDocuments = this.deviceDocuments.filter(d => d.id !== docId);
    });
  }

  deleteDevice(deviceId: number) {
    if (!confirm('هل أنت متأكد من حذف الجهاز؟')) return;
    this.http.delete(`${API}/devices/${deviceId}`).subscribe(() => {
      this.devices = this.devices.filter(d => d.id !== deviceId);
      this.totalCount--;
    });
  }

  // --- selection ---
  isChecked(id: number) { return this.selected.has(id); }
  toggleCheck(id: number) { if (this.selected.has(id)) this.selected.delete(id); else this.selected.add(id); }
  get allOnPageChecked() { return this.devices.length > 0 && this.devices.every(d => this.selected.has(d.id)); }
  togglePage() {
    if (this.allOnPageChecked) this.devices.forEach(d => this.selected.delete(d.id));
    else this.devices.forEach(d => this.selected.add(d.id));
  }
  selectAllResults() {
    const params = this.filterParams().set('page', 1).set('pageSize', 5000);
    this.http.get<any>(`${API}/devices`, { params }).subscribe(r => {
      (r.devices || r.Devices || []).forEach((d: any) => this.selected.add(d.id));
    });
  }
  clearSelection() { this.selected.clear(); }

  // --- maintenance (one device or many) ---
  today() { return new Date().toISOString().slice(0, 10); }

  openBulk(ids: number[], typeIds: number[]) {
    this.bulk = { deviceIds: ids, action: 0, partName: '', date: this.today(), companyId: null, cost: null, notes: '', nextDueDate: '' };
    this.bulkParts = [];
    this.bulkOpen = true;
    let p = new HttpParams();
    for (const t of typeIds) p = p.append('typeIds', t);
    this.http.get<string[]>(`${API}/maintenance/parts`, { params: p }).subscribe(x => this.bulkParts = x);
  }
  openBulkSelected() {
    const ids = [...this.selected];
    const known = new Map(this.devices.map(d => [d.id, (d as any).deviceTypeId as number]));
    const typeIds = [...new Set(ids.map(i => known.get(i)).filter((x): x is number => !!x))];
    this.openBulk(ids, typeIds);
  }
  openBulkOne() {
    if (!this.deviceDetails) return;
    this.openBulk([this.deviceDetails.id], [this.deviceDetails.deviceTypeId]);
  }
  closeBulk() { this.bulkOpen = false; }
  saveBulk() {
    const b = this.bulk;
    if (!b.deviceIds.length) return;
    if (b.action === 2 && !b.partName?.trim()) { this.notify('اكتب اسم القطعة'); return; }
    const body = {
      deviceIds: b.deviceIds, action: Number(b.action), partName: b.partName?.trim() || null, date: b.date,
      companyId: b.companyId || null, cost: b.cost === '' || b.cost == null ? null : Number(b.cost),
      notes: b.notes || null, nextDueDate: b.nextDueDate || null
    };
    this.http.post<any>(`${API}/maintenance/bulk`, body).subscribe({
      next: () => {
        this.notify(`تم تسجيل الصيانة لـ ${b.deviceIds.length} جهاز`);
        this.closeBulk(); this.selected.clear();
        if (this.viewingDeviceId) this.viewDetails(this.viewingDeviceId);
      },
      error: (err) => this.notify(this.errText(err, 'تعذر الحفظ'))
    });
  }

  addCompanyQuick(target: any, field: string) {
    const name = prompt('اسم شركة الصيانة الجديدة');
    if (!name?.trim()) return;
    this.http.post<any>(`${API}/companies`, { name: name.trim(), isMaintenance: true, isManufacturer: false }).subscribe({
      next: (r) => { this.loadCompanies(); target[field] = r.id ?? r.Id; },
      error: (err) => this.notify(this.errText(err, 'تعذرت الإضافة'))
    });
  }

  daysLeft(d: string | null) {
    if (!d) return null;
    return Math.ceil((new Date(d).getTime() - Date.now()) / 86400000);
  }
}
