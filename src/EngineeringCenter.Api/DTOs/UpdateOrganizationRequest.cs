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
    public bool IsActive { get; set; } = true;
}
