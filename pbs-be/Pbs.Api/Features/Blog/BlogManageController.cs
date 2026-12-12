using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Blog;

[ApiController]
public sealed class BlogManageController(BlogManageService service) : ControllerBase
{
    // API_ID: CNT-01
    [HttpGet("api/v1/blog/manage")]
    [Authorize(Roles = "BARBER,STAFF,ADMIN")]
    public async Task<ActionResult<ApiResponse<List<BlogManageDto>>>> GetPosts(
        [FromQuery] string? status, CancellationToken ct)
        => Ok(ApiResponse<List<BlogManageDto>>.Ok(await service.GetPostsAsync(status, ct)));

    // API_ID: CNT-02
    [HttpPost("api/v1/blog/manage")]
    [Authorize(Roles = "BARBER,STAFF,ADMIN")]
    public async Task<ActionResult<ApiResponse<BlogManageDto>>> CreatePost(
        [FromBody] CreateBlogRequest req, CancellationToken ct)
        => Ok(ApiResponse<BlogManageDto>.Ok(await service.CreatePostAsync(req, ct)));

    // API_ID: CNT-03
    [HttpPatch("api/v1/blog/manage/{postId:int}")]
    [Authorize(Roles = "BARBER,STAFF,ADMIN")]
    public async Task<ActionResult<ApiResponse<BlogManageDto>>> PatchPost(
        int postId, [FromBody] PatchBlogRequest req, CancellationToken ct)
        => Ok(ApiResponse<BlogManageDto>.Ok(await service.PatchPostAsync(postId, req, ct)));

    // API_ID: CNT-04
    [HttpDelete("api/v1/blog/manage/{postId:int}")]
    [Authorize(Roles = "BARBER,STAFF,ADMIN")]
    public async Task<ActionResult<ApiResponse<object>>> DeletePost(int postId, CancellationToken ct)
        => Ok(ApiResponse<object>.Ok(await service.DeletePostAsync(postId, ct)));
}
