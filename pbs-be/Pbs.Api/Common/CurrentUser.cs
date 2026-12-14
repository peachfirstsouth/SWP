using System.Security.Claims;

namespace Pbs.Api.Common;

public sealed class CurrentUser(IHttpContextAccessor accessor)
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;

    public int UserId
    {
        get
        {
            var raw = User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? User?.FindFirstValue("sub");
            return int.TryParse(raw, out var id)
                ? id
                : throw new BusinessException("UNAUTHORIZED", "Vui lòng đăng nhập để tiếp tục.", 401);
        }
    }

    public string Role => User?.FindFirstValue(ClaimTypes.Role)
        ?? throw new BusinessException("UNAUTHORIZED", "Vui lòng đăng nhập để tiếp tục.", 401);

    public int? BranchId
    {
        get
        {
            var raw = User?.FindFirstValue("branchId");
            return int.TryParse(raw, out var id) ? id : null;
        }
    }

    public void EnsureBranchAccess(int branchId)
    {
        if (Role == "ADMIN") return;
        if (Role is "BARBER" or "STAFF" or "BRANCH_MANAGER")
        {
            if (BranchId != branchId)
                throw new BusinessException("FORBIDDEN_BRANCH", "Bạn không có quyền truy cập dữ liệu của chi nhánh này.", 403);
        }
    }
}
