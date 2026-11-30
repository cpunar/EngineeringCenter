using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace EngineeringCenter.Api.Dtos;

public class CreateDeviceRequest
{
    public int? DepartmentId { get; set; }
    public string DeviceTypeName { get; set; } = string.Empty;
    public string BrandName { get; set; } = string.Empty;
    public string? Model { get; set; }
    public string? Serial { get; set; }
    public string? Notes { get; set; }
    public string? CustodianName { get; set; }
    public string? CustodianPhone { get; set; }
    public DeviceState DeviceState { get; set; }
    public bool HasMaintenanceContract { get; set; }
    public int? MaintenanceCompanyId { get; set; }
    public DateOnly? WarrantyStart { get; set; }
    public DateOnly? WarrantyEnd { get; set; }
}
