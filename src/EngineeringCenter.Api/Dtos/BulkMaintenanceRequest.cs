using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Dtos;

public class BulkMaintenanceRequest
{
    public int[] DeviceIds { get; set; } = Array.Empty<int>();
    public MaintenanceAction Action { get; set; }
    public string? PartName { get; set; }
    public DateOnly Date { get; set; }
    public int? CompanyId { get; set; }
    public decimal? Cost { get; set; }
    public string? Notes { get; set; }
    public DateOnly? NextDueDate { get; set; }
}
