using Microsoft.AspNetCore.Identity;

namespace Inventory.Infrastructure.Identity;

public static class RoleNames
{
    public const string Admin = "Admin";
    public const string Encargado = "Encargado";
    public const string Tecnico = "Tecnico";
    public const string Consulta = "Consulta";

    public static readonly string[] All = [Admin, Encargado, Tecnico, Consulta];
}

public class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;
    public string? Department { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
