using EngineeringCenter.Application.Entities;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace EngineeringCenter.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class DocumentsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public DocumentsController(AppDbContext context)
        {
            _context = context;
        }

        // Only these file types may be uploaded (uploads are served as static files,
        // so anything executable or HTML/SVG must never be accepted).
        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".png", ".jpg", ".jpeg", ".doc", ".docx", ".xls", ".xlsx", ".txt"
        };
        private const long MaxUploadBytes = 20 * 1024 * 1024; // 20 MB

        [HttpPost("upload")]
        [RequestSizeLimit(MaxUploadBytes)]
        public async Task<IActionResult> UploadDocument(
            [FromForm] IFormFile file,
            [FromForm] int deviceId,
            [FromForm] string documentTypeName)
        {
            if (file == null || file.Length == 0)
                return BadRequest("No file uploaded.");

            if (file.Length > MaxUploadBytes)
                return BadRequest("File is too large (max 20 MB).");

            if (!AllowedExtensions.Contains(Path.GetExtension(file.FileName)))
                return BadRequest("File type not allowed.");

            // 1. Find or create the Document Type
            var docType = await _context.DocumentTypes.FirstOrDefaultAsync(t => t.NameAr == documentTypeName);
            if (docType == null)
            {
                docType = new DocumentType { NameAr = documentTypeName, Code = Guid.NewGuid().ToString().Substring(0, 5).ToUpper() };
                _context.DocumentTypes.Add(docType);
                await _context.SaveChangesAsync();
            }

            // 2. Find the Device to get its InternalId
            var device = await _context.Devices.FirstOrDefaultAsync(e => e.Id == deviceId);
            if (device == null) return NotFound("Device not found.");

            // 3. Create the safe folder
            string uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", (device.OrganizationId ?? 0).ToString(), device.InternalId);
            if (!Directory.Exists(uploadsFolder))
            {
                Directory.CreateDirectory(uploadsFolder);
            }

            string uniqueFileName = Guid.NewGuid().ToString() + Path.GetExtension(file.FileName);
            string filePath = Path.Combine(uploadsFolder, uniqueFileName);

            // 4. Save the file to disk
            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            // Who is uploading? (was hard-coded to user 1)
            var username = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var uploader = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);

            // 5. Save the record to the Database
            var document = new Document
            {
                InternalId = $"DOC-{Guid.NewGuid().ToString().Substring(0, 8).ToUpper()}",
                DepartmentId = device.DepartmentId,
                DeviceId = device.Id,
                DocumentTypeId = docType.Id,
                FilePath = $"/uploads/{device.OrganizationId ?? 0}/{device.InternalId}/{uniqueFileName}",
                OriginalFileName = Path.GetFileName(file.FileName),
                DisplayNameAr = $"{device.InternalId} - {documentTypeName}",
                UploadedByUserId = uploader?.Id
            };

            _context.Documents.Add(document);
            await _context.SaveChangesAsync();

            return Ok(new { Message = "File uploaded successfully!", FilePath = document.FilePath });
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteDocument(int id)
        {
            var document = await _context.Documents.FirstOrDefaultAsync(e => e.Id == id);
            if (document == null) return NotFound();

            // 1. Delete the physical file from the disk
            string filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", document.FilePath.TrimStart('/'));
            if (System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }

            // 2. Delete the record from the database
            _context.Documents.Remove(document);
            await _context.SaveChangesAsync();

            return Ok(new { Message = "Document deleted successfully." });
        }
    }
}