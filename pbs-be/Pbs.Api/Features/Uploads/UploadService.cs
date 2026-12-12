using Pbs.Api.Common;

namespace Pbs.Api.Features.Uploads;

public sealed class UploadService(IConfiguration config, IHostEnvironment env)
{
    private const long MaxBytes = 5 * 1024 * 1024; // 5MB
    private static readonly HashSet<string> AllowedExt = new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp" };

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-028
    public async Task<string> SaveImageAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length <= 0)
            throw new BusinessException("INVALID_IMAGE_FORMAT", "Vui lòng chọn tệp ảnh hợp lệ.");
        if (file.Length > MaxBytes)
            throw new BusinessException("FILE_TOO_LARGE", "Ảnh tải lên không được vượt quá 5MB.");

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExt.Contains(ext))
            throw new BusinessException("INVALID_IMAGE_FORMAT", "Chỉ hỗ trợ ảnh định dạng .jpg, .jpeg, .png, .webp.");

        var header = new byte[12];
        await using (var s = file.OpenReadStream())
        {
            var read = await s.ReadAsync(header.AsMemory(0, header.Length), ct);
            if (!MatchesMagicBytes(ext, header, read))
                throw new BusinessException("INVALID_IMAGE_FORMAT", "Nội dung tệp không khớp định dạng ảnh hợp lệ.");
        }

        var root = Path.GetFullPath(config["Uploads:RootPath"] ?? "uploads", env.ContentRootPath);
        Directory.CreateDirectory(root);

        var fileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var dest = Path.Combine(root, fileName);
        await using (var fs = File.Create(dest))
        {
            await file.CopyToAsync(fs, ct);
        }

        return $"/uploads/{fileName}";
    }

    private static bool MatchesMagicBytes(string ext, byte[] b, int len)
    {
        if (len < 4) return false;
        return ext.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF,
            ".png" => len >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47,
            ".webp" => len >= 12 && b[0] == 0x52 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x46
                       && b[8] == 0x57 && b[9] == 0x45 && b[10] == 0x42 && b[11] == 0x50,
            _ => false
        };
    }
}
