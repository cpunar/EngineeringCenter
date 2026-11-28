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

  // Upload Modal State
  selectedDevice: Device | null = null;
  documentType = '';
  selectedFile: File | null = null;

  constructor(private http: HttpClient) {}

  ngOnInit() {
    this.loadDevices();
  }

  triggerSearch() {
    this.page = 1; 
    this.loadDevices();
  }

  showAll() {
    this.page = 1;
    this.pageSize = 3000; 
    this.loadDevices();
  }

  loadDevices() {
    let url = `http://localhost:5202/api/devices?page=${this.page}&pageSize=${this.pageSize}`;
    if (this.searchTerm.trim()) {
      url += `&search=${encodeURIComponent(this.searchTerm.trim())}`;
    }

    this.http.get<any>(url).subscribe({
      next: (data) => {
        this.devices = data.devices || data.Devices || [];
        this.totalCount = data.totalCount || data.TotalCount || 0;
      },
      error: (err) => console.error('Error fetching devices:', err)
    });
  }

  nextPage() {
    if (this.page * this.pageSize < this.totalCount) {
      this.page++;
      this.loadDevices();
    }
  }

  prevPage() {
    if (this.page > 1) {
      this.page--;
      this.loadDevices();
    }
  }

  // --- UPLOAD MODAL METHODS ---

  openUploadModal(device: Device) {
    this.selectedDevice = device;
    this.documentType = '';
    this.selectedFile = null;
  }

  closeModal() {
    this.selectedDevice = null;
  }

  onFileSelected(event: any) {
    const file: File = event.target.files[0];
    if (file) {
      this.selectedFile = file;
    }
  }

  uploadFile() {
    if (!this.selectedFile || !this.selectedDevice || !this.documentType) return;

    const formData = new FormData();
    formData.append('file', this.selectedFile);
    formData.append('deviceId', this.selectedDevice.id.toString());
    formData.append('documentTypeName', this.documentType);

    this.http.post('http://localhost:5202/api/documents/upload', formData).subscribe({
      next: (res) => {
        alert('تم رفع الملف بنجاح! (File uploaded successfully)');
        this.closeModal();
      },
      error: (err) => {
        console.error('Upload error:', err);
        alert('حدث خطأ أثناء الرفع (Error uploading file)');
      }
    });
  }
}