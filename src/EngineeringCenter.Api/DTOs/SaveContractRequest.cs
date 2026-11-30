using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringCenter.Api.Dtos;

public class SaveContractRequest
{
    public string Number { get; set; } = string.Empty;
    public int CompanyId { get; set; }
    public string? Type { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string? Notes { get; set; }
    public int[]? DeviceIds { get; set; }
}
