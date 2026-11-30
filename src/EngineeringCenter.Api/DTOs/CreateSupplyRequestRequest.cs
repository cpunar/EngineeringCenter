using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Dtos;

public class CreateSupplyRequestRequest
{
    public int DepartmentId { get; set; }
    public string RequestNumber { get; set; } = string.Empty;
    public SupplyRequestKind Kind { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    public string? Notes { get; set; }
    public int? RedoOfId { get; set; }
}
