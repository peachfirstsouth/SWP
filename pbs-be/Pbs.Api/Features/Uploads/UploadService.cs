using Pbs.Api.Common;

namespace Pbs.Api.Features.Uploads;

public record UploadImageResult(string Url, string FileName, long SizeBytes);

// @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-041, REQ-042
public class UploadService(IConfiguration config, IWebHostEnvironment env)
{
    public const long MaxBytes = 5 * 1024 * 1024; // 5MB

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    public string GetUploadsRootPath()
    {
        var configured = config["Uploads:RootPath"];
        if (string.IsNullOrWhiteSpace(configured))
            return Path.Combine(env.ContentRootPath, "uploads");
        return Path.IsPathRooted(configured) ? configured : Path.Combine(env.ContentRootPath, configured);
    }

    public async Task<UploadImageResult> SaveImageAsync(IFormFile? file, CancellationToken ct = default)
    {
        if (file is null || file.Length <= 0)
            throw new BusinessException("INVALID_IMAGE_FORMAT", "Vui lòng chọn tệp ảnh hợp lệ.", 400);

        if (file.Length > MaxBytes)
            throw new BusinessException("FILE_TOO_LARGE", "Ảnh vượt quá dung lượng tối đa 5MB.", 400);

        var ext = Path.GetExtension(file.FileName ?? string.Empty).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            throw new BusinessException("INVALID_IMAGE_FORMAT", "Chỉ hỗ trợ định dạng ảnh .jpg, .png hoặc .webp.", 400);

        await using var input = file.OpenReadStream();
        var header = new byte[12];
        var read = await input.ReadAsync(header.AsMemory(0, 12), ct);
        if (!HasValidMagicBytes(ext, header, read))
            throw new BusinessException("INVALID_IMAGE_FORMAT", "Nội dung tệp không phải ảnh JPEG, PNG hoặc WebP hợp lệ.", 400);

        if (input.CanSeek) input.Position = 0;

        var root = GetUploadsRootPath();
        Directory.CreateDirectory(root);

        var normalizedExt = ext == ".jpeg" ? ".jpg" : ext;
        var fileName = $"{Guid.NewGuid():N}{normalizedExt}";
        var fullPath = Path.Combine(root, fileName);

        await using var output = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        if (input.CanSeek)
        {
            await input.CopyToAsync(output, ct);
        }
        else
        {
            await output.WriteAsync(header.AsMemory(0, read), ct);
            await input.CopyToAsync(output, ct);
        }

        return new UploadImageResult($"/uploads/{fileName}", fileName, file.Length);
    }

    public static bool HasValidMagicBytes(string ext, byte[] header, int length)
    {
        if (ext is ".jpg" or ".jpeg")
            return length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;

        if (ext == ".png")
            return length >= 8
                && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;

        if (ext == ".webp")
            return length >= 12
                && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46
                && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50;

        return false;
    }
}
