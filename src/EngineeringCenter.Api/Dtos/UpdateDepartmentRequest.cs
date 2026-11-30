using EngineeringCenter.Api.DTOs;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;

namespace EngineeringCenter.Api.Dtos;

public class UpdateDepartmentRequest
{
    public string NameAr { get; set; } = string.Empty;
    public bool? IsActive { get; set; }   // leave out to keep the current value
}
