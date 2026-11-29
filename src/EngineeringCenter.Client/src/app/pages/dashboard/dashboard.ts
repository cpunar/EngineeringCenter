import { Component, OnInit } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [CommonModule, RouterModule],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.css'
})
export class DashboardComponent implements OnInit {
  stats: any = null;

  constructor(private http: HttpClient) {}

  get archivedPct(): number {
    if (!this.stats || !this.stats.totalDevices) return 0;
    return Math.round((this.stats.devicesWithDocs / this.stats.totalDevices) * 100);
  }

  ngOnInit() {
    this.http.get('http://localhost:5202/api/devices/stats').subscribe({
      next: (data) => this.stats = data,
      error: (err) => console.error('Error fetching stats', err)
    });
  }
}