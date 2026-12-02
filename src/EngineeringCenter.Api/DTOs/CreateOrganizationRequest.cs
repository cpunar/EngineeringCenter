using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringCenter.Api.Dtos;

public class CreateOrganizationRequest
{
    public string Name { get; set; } = string.Empty;
    public OrganizationType Type { get; set; } = OrganizationType.Hospital;
    public string? ContactInfo { get; set; }
    public DateTime? SubscriptionEnd { get; set; }
    public PlanType Plan { get; set; } = PlanType.Basic;
    public int? MaxUsers { get; set; }                    // null = the plan's default
    public bool SeparateDuties { get; set; }              // first account becomes Management; IT is created by them
    public string[]? Modules { get; set; }                // null = the plan's default modules; a list = exactly these
    public string AdminUsername { get; set; } = string.Empty;
    public string AdminPassword { get; set; } = string.Empty;
    public string? AdminFullName { get; set; }
}
