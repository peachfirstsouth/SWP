using System.Security.Claims;

namespace Pbs.Api.Common;

public class CurrentUser(IHttpContextAccessor accessor)
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public int UserId => int.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id
        : throw new BusinessException("UNAUTHORIZED", "Vui lòng đăng nhập để tiếp tục.", 401);

    public string Role => Principal?.FindFirstValue(ClaimTypes.Role)
        ?? throw new BusinessException("UNAUTHORIZED", "Không xác định được vai trò người dùng.", 401);

    public int? BranchId => int.TryParse(Principal?.FindFirstValue("branchId"), out var bid) ? bid : null;

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-004, REQ-005
    public void EnsureBranchAccess(int targetBranchId)
    {
        if (Role == "ADMIN") return;
        if (Role is "BARBER" or "STAFF" or "BRANCH_MANAGER")
        {
            if (BranchId != targetBranchId)
                throw new BusinessException("FORBIDDEN_BRANCH", "Bạn không có quyền thao tác dữ liệu của chi nhánh khác.", 403);
            return;
        }
        throw new BusinessException("FORBIDDEN", "Bạn không có quyền thực hiện thao tác này.", 403);
    }
}
