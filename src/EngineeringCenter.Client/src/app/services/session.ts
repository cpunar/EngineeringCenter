// Who is logged in and what are they allowed to see (read from localStorage).
export const session = {
  get role(): string { return localStorage.getItem('role') ?? ''; },
  get orgType(): string { return localStorage.getItem('orgType') ?? ''; },
  // Separate duties (switched on per organization by the platform owner): management approves, IT only runs accounts and the system.
  get separate(): boolean { return localStorage.getItem('separate') === '1'; },
  get isManager(): boolean { return this.role === 'Manager'; },
  get isManagement(): boolean { return this.role === 'Manager' || this.role === 'VendorManagement'; },
  // Hospital: may approve, edit contracts and companies, delete. Manager always; Admin only while duties are not separated.
  get isAdmin(): boolean { return this.role === 'Manager' || (this.role === 'Admin' && !this.separate); },
  // IT accounts lose the management screens when duties are separated.
  get isRestrictedIT(): boolean { return this.separate && (this.role === 'Admin' || this.role === 'VendorIT'); },
  get canManageUsers(): boolean { return this.isOrgAdmin || this.isManagement; },
  get canSeeAudit(): boolean { return this.isManagement || (this.isOrgAdmin && !this.separate); },
  get isEngineer(): boolean { return this.role === 'Engineer'; },
  get isTechnician(): boolean { return this.role === 'DepartmentTechnician'; },
  // Admin (hospital) or VendorIT (vendor): runs the organization
  get isOrgAdmin(): boolean { return this.role === 'Admin' || this.role === 'VendorIT'; },
  // hospital staff who work with devices (not technicians)
  get isVendor(): boolean { return this.orgType === 'Vendor'; },
  get isHospitalStaff(): boolean { return this.role === 'Admin' || this.role === 'Manager' || this.role === 'Engineer'; },
  // features the platform owner switched on for this organization (refreshed from the server)
  get modules(): string[] {
    try { return JSON.parse(localStorage.getItem('modules') ?? '[]'); } catch { return []; }
  },
  hasModule(key: string): boolean {
    if (this.role === 'SuperAdmin' || !this.orgType) return true;
    return this.modules.includes(key);
  },
  get perms(): string[] {
    try { return JSON.parse(localStorage.getItem('perms') ?? '[]'); } catch { return []; }
  },
  has(p: string): boolean { return this.isAdmin || this.perms.includes(p); },
  // where to go right after login
  get home(): string {
    if (this.role === 'SuperAdmin') return '/organizations';
    if (this.isTechnician) return '/my-devices';
    if (this.orgType === 'Vendor') return '/vendor-home';   // every vendor role starts on its own dashboard
    return this.hasModule('dashboard') && !this.isRestrictedIT ? '/dashboard' : '/devices';   // the dashboard may be switched off for the organization
  }
};

// Role names shown in the interface (the stored value never changes).
export const ROLE_LABELS: Record<string, string> = {
  Admin: 'مدير',
  Manager: 'الإدارة',
  Engineer: 'مهندس',
  DepartmentTechnician: 'الفني المسؤول عن القسم',
  SuperAdmin: 'مالك المنصة',
  VendorIT: 'مسؤول تقنية المعلومات',
  VendorManagement: 'الإدارة',
  VendorInventory: 'أمين المخزون',
  TeamLead: 'قائد فريق',
  FieldEngineer: 'مهندس ميداني'
};
export function roleLabel(role: string): string { return ROLE_LABELS[role] ?? role; }

// Role choices when creating a user: the number is what the API stores.
export const HOSPITAL_ROLE_OPTIONS = [
  { value: 0, label: ROLE_LABELS['Engineer'] },
  { value: 3, label: ROLE_LABELS['DepartmentTechnician'] },
  { value: 1, label: ROLE_LABELS['Admin'] },
  { value: 9, label: ROLE_LABELS['Manager'] }
];
// Roles only management may hand out once duties are separated (IT, management).
export const PRIVILEGED_ROLE_VALUES = [1, 4, 5, 9];
export const VENDOR_ROLE_OPTIONS = [
  { value: 4, label: ROLE_LABELS['VendorIT'] },
  { value: 5, label: ROLE_LABELS['VendorManagement'] },
  { value: 6, label: ROLE_LABELS['VendorInventory'] },
  { value: 7, label: ROLE_LABELS['TeamLead'] },
  { value: 8, label: ROLE_LABELS['FieldEngineer'] }
];
export const ROLE_VALUES: Record<string, number> = {
  Engineer: 0, Admin: 1, SuperAdmin: 2, DepartmentTechnician: 3, Manager: 9,
  VendorIT: 4, VendorManagement: 5, VendorInventory: 6, TeamLead: 7, FieldEngineer: 8
};
