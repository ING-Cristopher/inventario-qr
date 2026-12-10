using Inventory.Application.Abstractions;
using Inventory.Application.DTOs;
using Inventory.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Infrastructure.Services;

public sealed class UserDirectory(
    UserManager<ApplicationUser> userManager) : IUserDirectory
{
    public async Task<UserSummaryDto?> FindByIdAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await userManager.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return null;

        var roles = await userManager.GetRolesAsync(user);
        return new UserSummaryDto(user.Id, user.Email ?? string.Empty, user.FullName, user.Department, user.IsActive, roles.ToList());
    }

    public async Task<IReadOnlyList<UserSummaryDto>> GetUsersByRolesAsync(IReadOnlyCollection<string> roles, CancellationToken ct = default)
    {
        var byId = new Dictionary<Guid, ApplicationUser>();
        foreach (var role in roles.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var inRole = await userManager.GetUsersInRoleAsync(role);
            foreach (var u in inRole)
            {
                byId.TryAdd(u.Id, u);
            }
        }

        var result = new List<UserSummaryDto>(byId.Count);
        foreach (var u in byId.Values)
        {
            var userRoles = await userManager.GetRolesAsync(u);
            result.Add(new UserSummaryDto(u.Id, u.Email ?? string.Empty, u.FullName, u.Department, u.IsActive, userRoles.ToList()));
        }

        return result;
    }

    public async Task<IReadOnlyDictionary<Guid, UserSummaryDto>> GetUsersMapAsync(IEnumerable<Guid> userIds, CancellationToken ct = default)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, UserSummaryDto>();
        }

        var users = await userManager.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToListAsync(ct);

        var dict = new Dictionary<Guid, UserSummaryDto>(users.Count);
        foreach (var u in users)
        {
            var roles = await userManager.GetRolesAsync(u);
            dict[u.Id] = new UserSummaryDto(u.Id, u.Email ?? string.Empty, u.FullName, u.Department, u.IsActive, roles.ToList());
        }

        return dict;
    }
}
