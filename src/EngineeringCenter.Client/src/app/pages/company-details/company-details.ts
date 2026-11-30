import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { RouterModule, ActivatedRoute } from '@angular/router';
import { API } from '../../api';

@Component({
  selector: 'app-company-details',
  standalone: true,
  imports: [RouterModule],
  templateUrl: './company-details.html',
  styleUrl: './company-details.css'
})
export class CompanyDetailsComponent implements OnInit {
  private http = inject(HttpClient);
  private route = inject(ActivatedRoute);

  companyId: number | null = null;
  company: any = null;
  maintainedDevices: any[] = [];
  originDevices: any[] = [];
  contracts: any[] = [];

  ngOnInit() {
    this.route.paramMap.subscribe(params => {
      const id = params.get('id');
      if (id) { this.companyId = +id; this.load(); }
    });
  }

  load() {
    this.http.get<any>(`${API}/companies/${this.companyId}`).subscribe({
      next: (data) => {
        this.company = data.company || data.Company;
        this.maintainedDevices = data.maintainedDevices || data.MaintainedDevices || [];
        this.originDevices = data.originDevices || data.OriginDevices || [];
        this.contracts = data.contracts || data.Contracts || [];
      },
      error: (err) => console.error('Error loading company details', err)
    });
  }
}
