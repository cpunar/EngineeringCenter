import { Component, OnInit } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, RouterModule } from '@angular/router';

@Component({
  selector: 'app-company-details',
  standalone: true,
  imports: [CommonModule, RouterModule],
  templateUrl: './company-details.html',
  styleUrl: './company-details.css'
})
export class CompanyDetailsComponent implements OnInit {
  companyId: number | null = null;
  company: any = null;
  maintainedDevices: any[] = [];
  originDevices: any[] = [];

  constructor(private http: HttpClient, private route: ActivatedRoute) {}

  ngOnInit() {
    this.route.paramMap.subscribe(params => {
      const id = params.get('id');
      if (id) {
        this.companyId = +id;
        this.loadCompanyDetails();
      }
    });
  }

  loadCompanyDetails() {
    this.http.get<any>(`http://localhost:5202/api/companies/${this.companyId}`).subscribe({
      next: (data) => {
        this.company = data.company || data.Company;
        this.maintainedDevices = data.maintainedDevices || data.MaintainedDevices || [];
        this.originDevices = data.originDevices || data.OriginDevices || [];
      },
      error: (err) => console.error('Error loading company details', err)
    });
  }
}