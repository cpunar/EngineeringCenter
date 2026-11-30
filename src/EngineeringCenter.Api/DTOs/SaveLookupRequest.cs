using EngineeringCenter.Application.Entities;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace EngineeringCenter.Api.Dtos;

public class SaveLookupRequest
{
    public string Name { get; set; } = string.Empty;
}
