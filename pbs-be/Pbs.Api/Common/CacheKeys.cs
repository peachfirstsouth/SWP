namespace Pbs.Api.Common;

public static class CacheKeys
{
    public const string Policies = "pbs:policies:all";
    public const string PublicBootstrap = "cat:bootstrap";
    public static string BranchBarbers(int branchId) => $"cat:barbers:{branchId}";
    public const string PublicPostsVersion = "cat:posts:ver";
    public static string PublicPostSlug(string slug) => $"cat:post:{slug}";
}
