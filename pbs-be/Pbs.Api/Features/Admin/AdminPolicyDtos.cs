namespace Pbs.Api.Features.Admin;

public sealed record PolicyItemDto(
    string PolicyKey,
    string PolicyValue,
    string? Description,
    DateTime UpdatedAt);

public sealed record UpdatePolicyItem(string PolicyKey, string PolicyValue);

public sealed record UpdatePoliciesRequest(List<UpdatePolicyItem> Policies);
