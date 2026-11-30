using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Application.Enums
{
    public enum UserRole
    {
        User =0,
        Admin =1,
        SuperAdmin = 2,

        // Vendor (maintenance company) roles
        VendorManagement = 3,
        VendorIT = 4,
        VendorInventory = 5,
        TeamLead = 6,
        FieldEngineer = 7
    }
}
