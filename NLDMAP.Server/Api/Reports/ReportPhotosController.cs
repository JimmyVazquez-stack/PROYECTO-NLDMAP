using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NLDMAP.Application.Reports;

namespace NLDMAP.Server.Api.Reports;

[ApiController]
[AllowAnonymous]
public sealed class ReportPhotosController(ReportService reports) : ControllerBase
{
    [HttpGet("/report-photos/{id}/{index:int}")]
    [HttpGet("/Reports/Photos/{id}/{index:int}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetAsync(string id, int index, CancellationToken cancellation)
    {
        var photo = await reports.GetPublicPhotoAsync(id, index, cancellation);
        if (photo is null)
            return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(photo, "image/jpeg");
    }
}
