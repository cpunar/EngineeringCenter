using EngineeringCenter.Application.Enums;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Dtos;

public class SaveTeamRequest
{
    public string Name { get; set; } = string.Empty;
    public int? LeadUserId { get; set; }
    public bool IsActive { get; set; } = true;
    public int[] MemberIds { get; set; } = Array.Empty<int>();
}
