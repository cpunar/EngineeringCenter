import { Component, OnInit } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Device, PaginatedResult } from '../../models/device.model';

@Component({
  selector: 'app-devices',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './devices.html',
  styleUrl: './devices.css'
})
export class DevicesComponent implements OnInit {
  devices: Device[] = [];
  totalCount = 0;
  page = 1;
  pageSize = 20;
  searchTerm = '';

  filterDepartmentId: number | null = null;
  filterBrandId: number | null = null;
  filterDeviceTypeId: number | null = null;
  filterDeviceState: number | null = null;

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

  isAddDeviceModalOpen = false;
  companies: any[] = []; 
  newDevice: any = { 
    deviceTypeName: '', brandName: '', model: '', serial: '', notes: '', custodianName: '', custodianPhone: '',
    deviceState: 0, hasMaintenanceContract: false, maintenanceCompanyId: null     
  };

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
    this.http.get<any[]>('http://localhost:5202/api/lookups/doctypes').subscribe(data => this.docTypes = data); // <-- Added
  }

  loadDropdowns() {
    this.http.get<any[]>('http://localhost:5202/api/devices/allowed-departments').subscribe(d => this.departments = d);
    this.http.get<any[]>('http://localhost:5202/api/lookups/brands').subscribe(b => this.brands = b);
    this.http.get<any[]>('http://localhost:5202/api/lookups/types').subscribe(t => this.deviceTypes = t);
  }

  loadDevices() {
    let url = `http://localhost:5202/api/devices?page=${this.page}&pageSize=${this.pageSize}`;
    if (this.searchTerm.trim()) url += `&search=${encodeURIComponent(this.searchTerm.trim())}`;
    if (this.filterDepartmentId) url += `&departmentId=${this.filterDepartmentId}`;
    if (this.filterBrandId) url += `&brandId=${this.filterBrandId}`;
    if (this.filterDeviceTypeId) url += `&deviceTypeId=${this.filterDeviceTypeId}`;
    if (this.filterDeviceState !== null) url += `&deviceState=${this.filterDeviceState}`;

    this.http.get<any>(url).subscribe({
      next: (data) => {
        this.devices = data.devices || data.Devices || [];
        this.totalCount = data.totalCount || data.TotalCount || 0;
      },
      error: (err) => {
        if (err.status === 401) {
          localStorage.removeItem('token');
          window.location.href = '/login';
        }
      }
    });
  }

  applyFilters() { this.page = 1; this.loadDevices(); }
  
  clearFilters() {
    this.filterDepartmentId = null;
    this.filterBrandId = null;
    this.filterDeviceTypeId = null;
    this.filterDeviceState = null;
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

    const payload = { 
      search: this.searchTerm, 
      columns: selectedColumns,
      departmentId: this.filterDepartmentId,
      brandId: this.filterBrandId,
      deviceTypeId: this.filterDeviceTypeId,
      deviceState: this.filterDeviceState
    };

    this.http.post('http://localhost:5202/api/devices/export', payload, { responseType: 'blob' }).subscribe({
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
    this.http.post('http://localhost:5202/api/documents/upload', formData).subscribe(() => {
      alert('تم الرفع بنجاح'); this.closeModal();
    });
  }

  viewDetails(deviceId: number) {
    this.viewingDeviceId = deviceId; this.deviceDetails = null; this.deviceDocuments = [];
    this.http.get<any>(`http://localhost:5202/api/devices/${deviceId}`).subscribe(data => {
      this.deviceDetails = data.device || data.Device;
      this.deviceDocuments = data.documents || data.Documents || [];
    });
  }

  closeDetailsModal() { this.viewingDeviceId = null; }
  getFullUrl(filePath: string) { return `http://localhost:5202${filePath}`; }

  saveDeviceDetails() {
    if (!this.deviceDetails) return;
    const payload = { model: this.deviceDetails.model, serial: this.deviceDetails.serial, notes: this.deviceDetails.notes, custodianName: this.deviceDetails.custodianName, custodianPhone: this.deviceDetails.custodianPhone, deviceState: Number(this.deviceDetails.deviceState) };
    this.http.put(`http://localhost:5202/api/devices/${this.deviceDetails.id}`, payload).subscribe(() => {
      alert('تم الحفظ'); this.closeDetailsModal(); this.loadDevices(); 
    });
  }

  openAddDeviceModal() { this.isAddDeviceModalOpen = true; }
  closeAddDeviceModal() { this.isAddDeviceModalOpen = false; }
  saveNewDevice() {
    this.http.post('http://localhost:5202/api/devices', this.newDevice).subscribe(() => {
      alert('تمت الإضافة'); this.closeAddDeviceModal(); this.loadDevices();
    });
  }

  loadCompanies() { this.http.get<any[]>('http://localhost:5202/api/companies').subscribe(d => this.companies = d); }

  deleteDocument(docId: number) {
    if (!confirm('هل أنت متأكد من الحذف؟')) return;
    this.http.delete(`http://localhost:5202/api/documents/${docId}`).subscribe(() => {
      this.deviceDocuments = this.deviceDocuments.filter(d => d.id !== docId);
    });
  }

  deleteDevice(deviceId: number) {
    if (!confirm('هل أنت متأكد من حذف الجهاز؟')) return;
    this.http.delete(`http://localhost:5202/api/devices/${deviceId}`).subscribe(() => {
      this.devices = this.devices.filter(d => d.id !== deviceId);
      this.totalCount--;
    });
  }
}