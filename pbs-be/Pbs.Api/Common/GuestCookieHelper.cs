using Microsoft.AspNetCore.DataProtection;

namespace Pbs.Api.Common;

public sealed class GuestCookieHelper(IDataProtectionProvider provider, IHostEnvironment env)
{
    public const string CookieName = "pbs_guest_token";
    private readonly IDataProtector _protector = provider.CreateProtector("Pbs.GuestAccessToken.v1");

    public void SetCookie(HttpResponse response, string guestAccessToken)
    {
        var protectedValue = _protector.Protect(guestAccessToken);
        response.Cookies.Append(CookieName, protectedValue, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = !env.IsDevelopment(),
            Path = "/",
            Expires = DateTimeOffset.Now.AddDays(14)
        });
    }

    public string? ReadCookie(HttpRequest request)
    {
        if (!request.Cookies.TryGetValue(CookieName, out var raw) || string.IsNullOrWhiteSpace(raw))
            return null;
        try
        {
            return _protector.Unprotect(raw);
        }
        catch
        {
            return null;
        }
    }

    public void ClearCookie(HttpResponse response)
    {
        response.Cookies.Delete(CookieName, new CookieOptions { Path = "/" });
    }
}
