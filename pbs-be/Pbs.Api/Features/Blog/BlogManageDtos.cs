namespace Pbs.Api.Features.Blog;

public sealed record BlogManageDto(
    int PostId,
    string Slug,
    string Title,
    string? Summary,
    string Content,
    string? ThumbnailUrl,
    string Status,
    int AuthorUserId,
    string AuthorName,
    int? ReviewedByUserId,
    string? RejectReason,
    DateTime? PublishedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CreateBlogRequest(
    string Title,
    string? Slug,
    string? Summary,
    string Content,
    string? ThumbnailUrl,
    string? Status);

public sealed record PatchBlogRequest(
    string Action,
    string? Title = null,
    string? Slug = null,
    string? Summary = null,
    string? Content = null,
    string? ThumbnailUrl = null,
    string? Status = null,
    string? Decision = null,
    string? RejectReason = null);
