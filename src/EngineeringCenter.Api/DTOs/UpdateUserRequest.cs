using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace EngineeringCenter.Api.Dtos;

public class UpdateUserRequest
{
    public string FullName { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Engineer;
    public bool IsActive { get; set; } = true;
    public string? Password { get; set; }          // leave empty to keep the current password
    public int[]? DepartmentIds { get; set; }      // leave out to keep current departments
    public bool HasOverview { get; set; }
    public bool IsRequestsOfficer { get; set; }
    public bool IsStoreKeeper { get; set; }
}
