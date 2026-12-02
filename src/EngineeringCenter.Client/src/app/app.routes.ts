import { Routes } from '@angular/router';
import { LoginComponent } from './pages/login/login';
import { DevicesComponent } from './pages/devices/devices';
import { AdminComponent } from './pages/admin/admin';
import { DashboardComponent } from './pages/dashboard/dashboard';
import { CompanyDetailsComponent } from './pages/company-details/company-details';
import { CompaniesComponent } from './pages/companies/companies';
import { OrganizationsComponent } from './pages/organizations/organizations';
import { ContractsComponent } from './pages/contracts/contracts';
import { RequestsComponent } from './pages/requests/requests';
import { StoreComponent } from './pages/store/store';
import { MyDevicesComponent } from './pages/my-devices/my-devices';
import { FaultReportsComponent } from './pages/fault-reports/fault-reports';
import { TechniciansComponent } from './pages/technicians/technicians';
import { TeamsComponent } from './pages/teams/teams';
import { AuditComponent } from './pages/audit/audit';
import { VendorHomeComponent } from './pages/vendor-home/vendor-home';
import { InventoryComponent } from './pages/inventory/inventory';
import { TicketsComponent } from './pages/tickets/tickets';
import { VendorClientsComponent } from './pages/vendor-clients/vendor-clients';
import { VendorTicketsComponent } from './pages/vendor-tickets/vendor-tickets';
import { PlansComponent } from './pages/plans/plans';
import { roleGuard } from './services/role.guard';

const hospitalStaff = { roles: ['Admin', 'Manager', 'Engineer'] };

export const routes: Routes = [
  { path: '', redirectTo: 'login', pathMatch: 'full' },
  { path: 'login', component: LoginComponent },
  { path: 'dashboard', component: DashboardComponent, canActivate: [roleGuard], data: { ...hospitalStaff, management: true, module: 'dashboard' } },
  { path: 'devices', component: DevicesComponent, canActivate: [roleGuard], data: hospitalStaff },
  { path: 'requests', component: RequestsComponent, canActivate: [roleGuard], data: { ...hospitalStaff, management: true, module: 'requests' } },
  { path: 'contracts', component: ContractsComponent, canActivate: [roleGuard], data: { ...hospitalStaff, management: true, module: 'contracts' } },
  { path: 'store', component: StoreComponent, canActivate: [roleGuard], data: { ...hospitalStaff, management: true, module: 'store' } },
  { path: 'companies', component: CompaniesComponent, canActivate: [roleGuard], data: { ...hospitalStaff, module: 'companies' } },
  { path: 'company/:id', component: CompanyDetailsComponent, canActivate: [roleGuard], data: { ...hospitalStaff, module: 'companies' } },
  { path: 'technicians', component: TechniciansComponent, canActivate: [roleGuard], data: hospitalStaff },
  { path: 'fault-reports', component: FaultReportsComponent, canActivate: [roleGuard], data: hospitalStaff },
  { path: 'my-devices', component: MyDevicesComponent, canActivate: [roleGuard], data: { roles: ['DepartmentTechnician'] } },
  { path: 'admin', component: AdminComponent, canActivate: [roleGuard], data: { roles: ['Admin', 'Manager', 'VendorIT', 'VendorManagement'] } },
  { path: 'teams', component: TeamsComponent, canActivate: [roleGuard], data: { roles: ['VendorIT', 'VendorManagement', 'TeamLead'], module: 'teams' } },
  { path: 'audit', component: AuditComponent, canActivate: [roleGuard], data: { roles: ['Admin', 'Manager', 'VendorIT', 'VendorManagement'], management: true } },
  { path: 'inventory', component: InventoryComponent, canActivate: [roleGuard], data: { roles: ['VendorInventory', 'VendorIT', 'VendorManagement', 'TeamLead', 'FieldEngineer'], module: 'inventory' } },
  { path: 'tickets', component: TicketsComponent, canActivate: [roleGuard], data: { roles: ['VendorIT', 'VendorManagement', 'TeamLead', 'FieldEngineer'], module: 'tickets' } },
  { path: 'plans', component: PlansComponent, canActivate: [roleGuard], data: { roles: ['VendorIT', 'VendorManagement', 'TeamLead'], module: 'plans' } },
  { path: 'vendor-clients', component: VendorClientsComponent, canActivate: [roleGuard], data: { roles: ['VendorIT', 'VendorManagement'], module: 'tickets' } },
  { path: 'vendor-tickets', component: VendorTicketsComponent, canActivate: [roleGuard], data: { ...hospitalStaff, management: true, module: 'externalService' } },
  { path: 'vendor-home', component: VendorHomeComponent, canActivate: [roleGuard], data: { roles: ['VendorIT', 'VendorManagement', 'TeamLead', 'FieldEngineer', 'VendorInventory'] } },
  { path: 'organizations', component: OrganizationsComponent, canActivate: [roleGuard], data: { roles: ['SuperAdmin'] } }
];
