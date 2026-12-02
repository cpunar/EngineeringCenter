namespace EngineeringCenter.Application.Enums
{
    // The numbers are stored in the database, so never reorder or reuse them.
    public enum UserRole
    {
        // Hospital
        Engineer = 0,               // was "User" (same stored value 0)
        Admin = 1,
        DepartmentTechnician = 3,   // الفني المسؤول عن القسم
        Manager = 9,                // الإدارة: sees everything, approves (used when the owner switches on separate duties)

        // Platform owner (never inside an organization)
        SuperAdmin = 2,

        // Vendor
        VendorIT = 4,
        VendorManagement = 5,
        VendorInventory = 6,
        TeamLead = 7,
        FieldEngineer = 8
    }
}
