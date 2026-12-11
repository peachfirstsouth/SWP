using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Uploads;

[ApiController]
[Route("api/v1/uploads")]
[Authorize]
public sealed class UploadsController(UploadService uploadService) : ControllerBase
{
    // API_ID: CNT-05
    [HttpPost("images")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<object>>> UploadImage(IFormFile? file, CancellationToken ct)
    {
        var url = await uploadService.SaveImageAsync(file, ct);
        return Ok(ApiResponse<object>.Ok(new { url }));
    }
}
