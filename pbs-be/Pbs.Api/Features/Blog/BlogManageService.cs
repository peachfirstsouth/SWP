using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;

namespace Pbs.Api.Features.Blog;

public sealed partial class BlogManageService(AppDbContext db, IMemoryCache cache, CurrentUser currentUser)
{
    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-010
    public async Task<List<BlogManageDto>> GetPostsAsync(string? status, CancellationToken ct)
    {
        if (currentUser.Role is not ("BARBER" or "STAFF" or "ADMIN"))
            throw new BusinessException("FORBIDDEN", "Bạn không có quyền quản lý bài viết Blog.", 403);

        var query = db.BlogPosts.AsNoTracking().AsQueryable();
        if (currentUser.Role != "ADMIN")
            query = query.Where(p => p.AuthorUserId == currentUser.UserId);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(p => p.Status == status.Trim().ToUpperInvariant());

        var rows = await query.OrderByDescending(p => p.UpdatedAt).ThenByDescending(p => p.PostId).Take(100).ToListAsync(ct);
        if (rows.Count == 0) return [];

        var authorIds = rows.Select(p => p.AuthorUserId).Distinct().ToList();
        var authors = await db.Users.AsNoTracking()
            .Where(u => authorIds.Contains(u.UserId))
            .ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

        return rows.Select(p => MapDto(p, authors.GetValueOrDefault(p.AuthorUserId, $"#{p.AuthorUserId}"))).ToList();
    }

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-010
    public async Task<BlogManageDto> CreatePostAsync(CreateBlogRequest req, CancellationToken ct)
    {
        if (currentUser.Role is not ("BARBER" or "STAFF" or "ADMIN"))
            throw new BusinessException("FORBIDDEN", "Bạn không có quyền tạo bài viết Blog.", 403);
        if (string.IsNullOrWhiteSpace(req.Title) || string.IsNullOrWhiteSpace(req.Content))
            throw new BusinessException("VALIDATION_ERROR", "Tiêu đề và nội dung bài viết không được để trống.");

        var desiredStatus = (req.Status ?? "DRAFT").Trim().ToUpperInvariant();
        if (desiredStatus is not ("DRAFT" or "PENDING"))
            throw new BusinessException("VALIDATION_ERROR", "Trạng thái khởi tạo chỉ hỗ trợ DRAFT hoặc PENDING (cần Admin duyệt để xuất bản).");

        var baseSlug = Slugify(string.IsNullOrWhiteSpace(req.Slug) ? req.Title : req.Slug);
        var slug = await EnsureUniqueSlugAsync(baseSlug, null, ct);

        var now = DateTime.Now;
        var post = new BlogPost
        {
            Slug = slug,
            Title = req.Title.Trim(),
            Summary = string.IsNullOrWhiteSpace(req.Summary) ? null : req.Summary.Trim(),
            Content = req.Content.Trim(),
            ThumbnailUrl = string.IsNullOrWhiteSpace(req.ThumbnailUrl) ? null : req.ThumbnailUrl.Trim(),
            Status = desiredStatus,
            AuthorUserId = currentUser.UserId,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.BlogPosts.Add(post);
        await db.SaveChangesAsync(ct);

        var authorName = await db.Users.AsNoTracking()
            .Where(u => u.UserId == currentUser.UserId).Select(u => u.FullName).FirstOrDefaultAsync(ct) ?? "";
        return MapDto(post, authorName);
    }

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-011
    public async Task<BlogManageDto> PatchPostAsync(int postId, PatchBlogRequest req, CancellationToken ct)
    {
        var action = (req.Action ?? "").Trim().ToUpperInvariant();
        return action switch
        {
            "UPDATE" => await UpdatePostAsync(postId, req, ct),
            "REVIEW" => await ReviewPostAsync(postId, req.Decision, req.RejectReason, ct),
            _ => throw new BusinessException("VALIDATION_ERROR", "Action không hợp lệ (hỗ trợ UPDATE hoặc REVIEW).")
        };
    }

    private async Task<BlogManageDto> UpdatePostAsync(int postId, PatchBlogRequest req, CancellationToken ct)
    {
        if (currentUser.Role is not ("BARBER" or "STAFF" or "ADMIN"))
            throw new BusinessException("FORBIDDEN", "Bạn không có quyền sửa bài viết.", 403);

        var post = await db.BlogPosts.FirstOrDefaultAsync(p => p.PostId == postId, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy bài viết.", 404);

        var isAdmin = currentUser.Role == "ADMIN";
        if (!isAdmin)
        {
            if (post.AuthorUserId != currentUser.UserId)
                throw new BusinessException("FORBIDDEN", "Bạn chỉ có thể sửa bài viết của chính mình.", 403);
            if (post.Status == "PUBLISHED")
                throw new BusinessException("FORBIDDEN", "Bài viết đã xuất bản, chỉ Quản trị viên mới có thể chỉnh sửa.", 403);
        }

        var oldSlug = post.Slug;
        var wasPublished = post.Status == "PUBLISHED";

        if (!string.IsNullOrWhiteSpace(req.Title)) post.Title = req.Title.Trim();
        if (req.Summary is not null) post.Summary = string.IsNullOrWhiteSpace(req.Summary) ? null : req.Summary.Trim();
        if (!string.IsNullOrWhiteSpace(req.Content)) post.Content = req.Content.Trim();
        if (req.ThumbnailUrl is not null) post.ThumbnailUrl = string.IsNullOrWhiteSpace(req.ThumbnailUrl) ? null : req.ThumbnailUrl.Trim();
        if (!string.IsNullOrWhiteSpace(req.Slug))
            post.Slug = await EnsureUniqueSlugAsync(Slugify(req.Slug), post.PostId, ct);

        if (!string.IsNullOrWhiteSpace(req.Status))
        {
            var nextStatus = req.Status.Trim().ToUpperInvariant();
            if (!isAdmin && nextStatus is not ("DRAFT" or "PENDING"))
                throw new BusinessException("FORBIDDEN", "Tác giả chỉ có thể lưu nháp (DRAFT) hoặc gửi duyệt (PENDING).", 403);
            if (nextStatus is not ("DRAFT" or "PENDING" or "PUBLISHED"))
                throw new BusinessException("VALIDATION_ERROR", "Trạng thái bài viết không hợp lệ.");
            post.Status = nextStatus;
            if (nextStatus == "PENDING") post.RejectReason = null;
        }

        post.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync(ct);

        if (wasPublished || post.Status == "PUBLISHED")
            EvictPublicBlogCache(oldSlug, post.Slug);

        var authorName = await db.Users.AsNoTracking()
            .Where(u => u.UserId == post.AuthorUserId).Select(u => u.FullName).FirstOrDefaultAsync(ct) ?? "";
        return MapDto(post, authorName);
    }

    private async Task<BlogManageDto> ReviewPostAsync(int postId, string? decisionRaw, string? rejectReason, CancellationToken ct)
    {
        if (currentUser.Role != "ADMIN")
            throw new BusinessException("FORBIDDEN", "Chỉ Quản trị viên (ADMIN) mới có quyền duyệt bài viết Blog.", 403);

        var decision = (decisionRaw ?? "").Trim().ToUpperInvariant();
        if (decision is not ("PUBLISHED" or "REJECTED"))
            throw new BusinessException("VALIDATION_ERROR", "Quyết định duyệt phải là PUBLISHED hoặc REJECTED.");
        if (decision == "REJECTED" && string.IsNullOrWhiteSpace(rejectReason))
            throw new BusinessException("REJECT_REASON_REQUIRED", "Vui lòng nhập lý do từ chối bài viết.");

        var post = await db.BlogPosts.FirstOrDefaultAsync(p => p.PostId == postId, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy bài viết.", 404);
        if (post.Status != "PENDING")
            throw new BusinessException("INVALID_STATUS", "Chỉ có thể duyệt bài viết đang ở trạng thái Chờ duyệt (PENDING).", 409);

        var now = DateTime.Now;
        post.ReviewedByUserId = currentUser.UserId;
        post.UpdatedAt = now;

        if (decision == "PUBLISHED")
        {
            post.Status = "PUBLISHED";
            post.PublishedAt = now;
            post.RejectReason = null;
            db.Notifications.Add(new Notification
            {
                UserId = post.AuthorUserId,
                Type = "BLOG_PUBLISHED",
                Title = "Bài viết Blog đã xuất bản",
                Body = $"Bài viết \"{post.Title}\" đã được phê duyệt và đăng công khai.",
                ReferenceId = post.PostId,
                CreatedAt = now
            });
        }
        else
        {
            post.Status = "REJECTED";
            post.RejectReason = rejectReason!.Trim();
            db.Notifications.Add(new Notification
            {
                UserId = post.AuthorUserId,
                Type = "BLOG_REJECTED",
                Title = "Bài viết Blog cần chỉnh sửa",
                Body = $"Bài viết \"{post.Title}\" bị từ chối: {post.RejectReason}",
                ReferenceId = post.PostId,
                CreatedAt = now
            });
        }

        await db.SaveChangesAsync(ct);

        if (decision == "PUBLISHED")
            EvictPublicBlogCache(post.Slug);

        var authorName = await db.Users.AsNoTracking()
            .Where(u => u.UserId == post.AuthorUserId).Select(u => u.FullName).FirstOrDefaultAsync(ct) ?? "";
        return MapDto(post, authorName);
    }

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-012
    public async Task<object> DeletePostAsync(int postId, CancellationToken ct)
    {
        if (currentUser.Role is not ("BARBER" or "STAFF" or "ADMIN"))
            throw new BusinessException("FORBIDDEN", "Bạn không có quyền xóa bài viết.", 403);

        var post = await db.BlogPosts.FirstOrDefaultAsync(p => p.PostId == postId, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy bài viết.", 404);

        if (currentUser.Role != "ADMIN")
        {
            if (post.AuthorUserId != currentUser.UserId)
                throw new BusinessException("FORBIDDEN", "Bạn chỉ có thể xóa bài viết của chính mình.", 403);
            if (post.Status == "PUBLISHED")
                throw new BusinessException("FORBIDDEN", "Không thể xóa bài viết đã xuất bản.", 403);
        }

        var wasPublished = post.Status == "PUBLISHED";
        var slug = post.Slug;

        db.BlogPosts.Remove(post);
        await db.SaveChangesAsync(ct);

        if (wasPublished)
            EvictPublicBlogCache(slug);

        return new { deleted = true, postId };
    }

    private void EvictPublicBlogCache(params string[] slugs)
    {
        var ver = cache.Get<int>(CacheKeys.PublicPostsVersion);
        cache.Set(CacheKeys.PublicPostsVersion, ver + 1);
        foreach (var s in slugs.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct())
            cache.Remove(CacheKeys.PublicPostSlug(s));
    }

    private async Task<string> EnsureUniqueSlugAsync(string baseSlug, int? excludePostId, CancellationToken ct)
    {
        var slug = string.IsNullOrWhiteSpace(baseSlug) ? $"post-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}" : baseSlug;
        var suffix = 2;
        while (await db.BlogPosts.AsNoTracking().AnyAsync(p => p.Slug == slug && (!excludePostId.HasValue || p.PostId != excludePostId.Value), ct))
        {
            slug = $"{baseSlug}-{suffix++}";
        }
        return slug;
    }

    private static string Slugify(string input)
    {
        var normalized = input.Trim().Replace('đ', 'd').Replace('Đ', 'd').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(char.ToLowerInvariant(ch));
        }
        var clean = NonAlphaNumRegex().Replace(sb.ToString(), "-").Trim('-');
        return string.IsNullOrWhiteSpace(clean) ? "bai-viet" : clean;
    }

    private static BlogManageDto MapDto(BlogPost p, string authorName) => new(
        p.PostId, p.Slug, p.Title, p.Summary, p.Content, p.ThumbnailUrl, p.Status,
        p.AuthorUserId, authorName, p.ReviewedByUserId, p.RejectReason, p.PublishedAt, p.CreatedAt, p.UpdatedAt);

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphaNumRegex();
}
