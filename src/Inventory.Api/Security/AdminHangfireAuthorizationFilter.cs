using Hangfire.Dashboard;
using Inventory.Infrastructure.Identity;

namespace Inventory.Api.Security;

public sealed class AdminHangfireAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        return httpContext.User.Identity?.IsAuthenticated == true &&
               httpContext.User.IsInRole(RoleNames.Admin);
    }
}
