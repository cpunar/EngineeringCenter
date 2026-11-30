using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Dtos;

public class MoveSupplyRequestRequest
{
    public SupplyRequestStage ToStage { get; set; }
    public string? SupplyOrderNumber { get; set; }
    public string? Reason { get; set; }
}
