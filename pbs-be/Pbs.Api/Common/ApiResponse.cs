namespace Pbs.Api.Common;

public sealed record ApiError(string Code, string Message);

public sealed record ApiMeta(int Page, int PageSize, int Total);

public sealed record ApiResponse<T>(bool Success, T? Data = default, ApiError? Error = null, ApiMeta? Meta = null)
{
    public static ApiResponse<T> Ok(T data, ApiMeta? meta = null) => new(true, data, null, meta);
    public static ApiResponse<T> Fail(string code, string message) => new(false, default, new ApiError(code, message));
}
