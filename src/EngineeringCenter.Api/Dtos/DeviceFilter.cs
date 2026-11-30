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

public class DeviceFilter
{
    public string? Search { get; set; }
    public int[]? DepartmentIds { get; set; }
    public int[]? BrandIds { get; set; }
    public int[]? TypeIds { get; set; }
    public int[]? States { get; set; }
    public int[]? CompanyIds { get; set; }
    public int[]? BuildingIds { get; set; }
}
