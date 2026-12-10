using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Uploads;

[ApiController]
[Route("api/v1/uploads")]
public class UploadsController(UploadService service) : ControllerBase
{
    // API_ID: CNT-05
    [HttpPost("images")]
    [Authorize(Roles = "BARBER,STAFF,BRANCH_MANAGER,ADMIN")]
    [RequestSizeLimit(UploadService.MaxBytes + 1024 * 64)]
    public async Task<ActionResult<ApiResponse<UploadImageResult>>> UploadImage(IFormFile? file, CancellationToken ct) =>
        Ok(ApiResponse<UploadImageResult>.Ok(await service.SaveImageAsync(file, ct)));
}
