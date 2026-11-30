import { Routes } from '@angular/router';
import { LoginComponent } from './pages/login/login';
import { DevicesComponent } from './pages/devices/devices';
import { AuthGuard } from './services/auth.guard';
import { AdminComponent } from './pages/admin/admin';
import { DashboardComponent } from './pages/dashboard/dashboard';
import { CompanyDetailsComponent } from './pages/company-details/company-details';
import { CompaniesComponent } from './pages/companies/companies';
import { OrganizationsComponent } from './pages/organizations/organizations';
import { ContractsComponent } from './pages/contracts/contracts';
import { RequestsComponent } from './pages/requests/requests';
import { StoreComponent } from './pages/store/store';

export const routes: Routes = [
  { path: '', redirectTo: 'login', pathMatch: 'full' },
  { path: 'login', component: LoginComponent },
  { path: 'dashboard', component: DashboardComponent, canActivate: [AuthGuard] },
  { path: 'devices', component: DevicesComponent, canActivate: [AuthGuard] },
  { path: 'requests', component: RequestsComponent, canActivate: [AuthGuard] },
  { path: 'contracts', component: ContractsComponent, canActivate: [AuthGuard] },
  { path: 'store', component: StoreComponent, canActivate: [AuthGuard] },
  { path: 'admin', component: AdminComponent, canActivate: [AuthGuard] },
  { path: 'companies', component: CompaniesComponent, canActivate: [AuthGuard] },
  { path: 'organizations', component: OrganizationsComponent, canActivate: [AuthGuard] },
  { path: 'company/:id', component: CompanyDetailsComponent, canActivate: [AuthGuard] }
];
