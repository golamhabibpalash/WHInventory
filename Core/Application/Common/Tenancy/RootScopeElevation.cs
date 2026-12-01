namespace Application.Common.Tenancy;

/// <summary>
/// Runs a single platform-administration read in root scope (tenant query filters bypassed), then
/// always restores the caller's original ambient tenant, success or failure. Same
/// elevate-then-restore shape as TenantProvisioningService.ProvisionAsync.
///
/// Read-only by contract: callers must only query inside the action, never save.
/// When a platform query targets one tenant it filters on TenantId explicitly — that is the only
/// legitimate place for a manual TenantId filter, because the global filter is off in root scope.
///
/// Lives beside ITenantContext rather than under Application.Features.*, which is blanket-registered
/// into DI by reflection and would try to construct the compiler-generated async state machine.
/// </summary>
public static class RootScopeElevation
{
    public static async Task<T> RunAsync<T>(ITenantContext tenantContext, Func<Task<T>> action)
    {
        var callerTenantId = tenantContext.TenantId;
        var callerWasRoot = tenantContext.IsRoot;
        try
        {
            tenantContext.SetRootScope();
            return await action();
        }
        finally
        {
            if (callerWasRoot)
            {
                tenantContext.SetRootScope();
            }
            else
            {
                tenantContext.SetTenant(callerTenantId);
            }
        }
    }
}
