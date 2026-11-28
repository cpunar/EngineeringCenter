using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Application.Enums
{
    public enum DeviceState
    {
        InService = 0,          // في الخدمة
        Faulty = 1,             // عطلان
        UnderAssessment = 2,    // تحت التقييم (يُصلح أم يُخرج من الخدمة؟)
        OutForMaintenance = 3,  // خارج المستشفى – صيانة
        OutOfService = 4        // خارج الخدمة
    }
}
