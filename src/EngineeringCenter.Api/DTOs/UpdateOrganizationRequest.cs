using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringCenter.Api.Dtos;

public class UpdateOrganizationRequest
{
    public string Name { get; set; } = string.Empty;
    public string? ContactInfo { get; set; }
    public DateTime? SubscriptionEnd { get; set; }
    public PlanType Plan { get; set; } = PlanType.Basic;
    public int? MaxUsers { get; set; }                    // null = the plan's default
    public bool SeparateDuties { get; set; }
    public string[]? Modules { get; set; }                // null = the plan's default modules; a list = exactly these
    public bool IsActive { get; set; } = true;
}
