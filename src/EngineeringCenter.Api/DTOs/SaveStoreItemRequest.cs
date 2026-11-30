using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Dtos;

public class SaveStoreItemRequest
{
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    public string? SourceLabel { get; set; }
    public string? Notes { get; set; }
}
