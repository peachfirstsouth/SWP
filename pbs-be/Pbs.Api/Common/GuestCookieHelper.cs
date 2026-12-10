using Microsoft.AspNetCore.DataProtection;

namespace Pbs.Api.Common;

// @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-006
public class GuestCookieHelper(IDataProtectionProvider provider, IHostEnvironment env)
{
    public const string CookieName = "pbs_guest_token";
    private readonly IDataProtector _protector = provider.CreateProtector("Pbs.GuestAccessToken.v1");

    public void SetToken(HttpResponse response, string guestAccessToken)
    {
        var protectedValue = _protector.Protect(guestAccessToken);
        response.Cookies.Append(CookieName, protectedValue, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = !env.IsDevelopment(),
            Expires = DateTimeOffset.Now.AddDays(14),
            Path = "/"
        });
    }

    public string? ReadToken(HttpRequest request)
    {
        if (!request.Cookies.TryGetValue(CookieName, out var raw) || string.IsNullOrWhiteSpace(raw))
            return null;
        try { return _protector.Unprotect(raw); }
        catch { return null; }
    }

    public void ClearToken(HttpResponse response) => response.Cookies.Delete(CookieName, new CookieOptions { Path = "/" });
}
