using Inventory.Application.Abstractions;
using Inventory.Application.DTOs;
using Inventory.Domain.Entities;
using Inventory.Domain.Exceptions;
using Inventory.Infrastructure.Identity;
using Inventory.Infrastructure.Options;
using Inventory.Infrastructure.Persistence;
using Inventory.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Inventory.Api.Controllers;

public sealed record LoginRequest(string Email, string Password);
public sealed record RefreshTokenRequest(string? RefreshToken);
public sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, UserSummaryDto User, string RefreshToken);
public sealed record CreateUserRequest(string Email, string Password, string FullName, string? Department, IReadOnlyList<string> Roles);
public sealed record UpdateUserRequest(string FullName, string? Department, bool IsActive, IReadOnlyList<string> Roles, string? NewPassword);

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    InventoryDbContext db,
    ITokenService tokenService,
    ICurrentUserService currentUser,
    IAuditService audit,
    IOptions<JwtSettings> jwtOptions) : ControllerBase
{
    private const string RefreshCookieName = "inv_refresh";

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Credenciales inválidas",
                Detail = "Debe proporcionar correo y contraseña."
            });
        }

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Credenciales inválidas",
                Detail = "Correo o contraseña incorrectos."
            });
        }

        if (!user.IsActive)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Usuario inactivo",
                Detail = "La cuenta se encuentra desactivada. Contacte al administrador."
            });
        }

        var result = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            return StatusCode(StatusCodes.Status423Locked, new ProblemDetails
            {
                Status = StatusCodes.Status423Locked,
                Title = "Cuenta bloqueada temporalmente",
                Detail = "Demasiados intentos fallidos. Intente nuevamente en unos minutos."
            });
        }

        if (!result.Succeeded)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Credenciales inválidas",
                Detail = "Correo o contraseña incorrectos."
            });
        }

        return Ok(await IssueSessionAsync(user, ct));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Refresh([FromBody] RefreshTokenRequest? request, CancellationToken ct)
    {
        var rawToken = Request.Cookies[RefreshCookieName];
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            rawToken = request?.RefreshToken;
        }

        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Sesión expirada",
                Detail = "No se proporcionó refresh token."
            });
        }

        var now = DateTimeOffset.UtcNow;
        var hash = tokenService.HashToken(rawToken);
        var existing = await db.RefreshTokens.FirstOrDefaultAsync(r => r.TokenHash == hash, ct);

        if (existing is null)
        {
            ClearRefreshCookie();
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Token inválido",
                Detail = "La sesión ya no es válida."
            });
        }

        // Detección de reuso de token ya revocado: revocar toda la familia del usuario
        if (existing.RevokedAt.HasValue)
        {
            var activeTokens = await db.RefreshTokens
                .Where(r => r.UserId == existing.UserId && r.RevokedAt == null)
                .ToListAsync(ct);

            foreach (var token in activeTokens)
            {
                token.Revoke(now);
            }

            await db.SaveChangesAsync(ct);
            await audit.LogAsync(null, "RefreshTokenReuseDetected", nameof(RefreshToken), existing.Id.ToString(),
                new { existing.UserId, RevokedCount = activeTokens.Count }, ct);

            ClearRefreshCookie();
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Reuso de token detectado",
                Detail = "Se detectó reuso de sesión y se revocaron las sesiones activas por seguridad."
            });
        }

        if (existing.ExpiresAt <= now)
        {
            ClearRefreshCookie();
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Sesión expirada",
                Detail = "El refresh token ha expirado."
            });
        }

        var user = await userManager.FindByIdAsync(existing.UserId.ToString());
        if (user is null || !user.IsActive)
        {
            existing.Revoke(now);
            await db.SaveChangesAsync(ct);
            ClearRefreshCookie();
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Usuario no disponible",
                Detail = "El usuario no existe o está desactivado."
            });
        }

        var (newRawToken, newHash) = tokenService.CreateRefreshToken();
        existing.Revoke(now, newHash);

        var refreshDays = Math.Max(1, jwtOptions.Value.RefreshTokenDays);
        var newEntity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = newHash,
            CreatedAt = now,
            ExpiresAt = now.AddDays(refreshDays),
            CreatedByIp = currentUser.IpAddress
        };
        db.RefreshTokens.Add(newEntity);
        await db.SaveChangesAsync(ct);

        SetRefreshCookie(newRawToken, newEntity.ExpiresAt);

        var roles = await userManager.GetRolesAsync(user);
        var (accessToken, expiresAt) = tokenService.CreateAccessToken(user, roles);
        var userDto = new UserSummaryDto(user.Id, user.Email ?? string.Empty, user.FullName, user.Department, user.IsActive, roles.ToList());

        return Ok(new AuthResponse(accessToken, expiresAt, userDto, newRawToken));
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest? request, CancellationToken ct)
    {
        var rawToken = Request.Cookies[RefreshCookieName];
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            rawToken = request?.RefreshToken;
        }

        if (!string.IsNullOrWhiteSpace(rawToken))
        {
            var hash = tokenService.HashToken(rawToken);
            var existing = await db.RefreshTokens.FirstOrDefaultAsync(r => r.TokenHash == hash, ct);
            if (existing is not null && !existing.RevokedAt.HasValue)
            {
                existing.Revoke(DateTimeOffset.UtcNow);
                await db.SaveChangesAsync(ct);
            }
        }

        ClearRefreshCookie();
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserSummaryDto>> Me()
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException("Usuario no autenticado.");
        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("Usuario no encontrado.");

        var roles = await userManager.GetRolesAsync(user);
        return Ok(new UserSummaryDto(user.Id, user.Email ?? string.Empty, user.FullName, user.Department, user.IsActive, roles.ToList()));
    }

    [HttpGet("users/assignable")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<ActionResult<IReadOnlyList<UserSummaryDto>>> ListAssignableUsers(CancellationToken ct)
    {
        var users = await userManager.Users.AsNoTracking()
            .Where(u => u.IsActive)
            .OrderBy(u => u.FullName)
            .ToListAsync(ct);

        var result = new List<UserSummaryDto>(users.Count);
        foreach (var u in users)
        {
            var roles = await userManager.GetRolesAsync(u);
            result.Add(new UserSummaryDto(u.Id, u.Email ?? string.Empty, u.FullName, u.Department, u.IsActive, roles.ToList()));
        }

        return Ok(result);
    }

    [HttpGet("users")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<IReadOnlyList<UserSummaryDto>>> ListUsers(CancellationToken ct)
    {
        var users = await userManager.Users.AsNoTracking()
            .OrderBy(u => u.FullName)
            .ToListAsync(ct);

        var result = new List<UserSummaryDto>(users.Count);
        foreach (var u in users)
        {
            var roles = await userManager.GetRolesAsync(u);
            result.Add(new UserSummaryDto(u.Id, u.Email ?? string.Empty, u.FullName, u.Department, u.IsActive, roles.ToList()));
        }

        return Ok(result);
    }

    [HttpPost("users")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<UserSummaryDto>> CreateUser([FromBody] CreateUserRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.Password))
        {
            throw new DomainException("Correo, nombre completo y contraseña inicial son obligatorios.");
        }

        var validRoles = ValidateRoles(request.Roles);
        var email = request.Email.Trim().ToLowerInvariant();
        if (await userManager.FindByEmailAsync(email) is not null)
        {
            throw new ConflictException($"Ya existe un usuario con el correo '{email}'.");
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = request.FullName.Trim(),
            Department = request.Department?.Trim(),
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };

        var createResult = await userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            throw new ValidationAppException("No se pudo crear el usuario.",
                new Dictionary<string, string[]> { ["password"] = createResult.Errors.Select(e => e.Description).ToArray() });
        }

        await userManager.AddToRolesAsync(user, validRoles);
        await audit.LogAsync(null, "UserCreated", nameof(ApplicationUser), user.Id.ToString(),
            new { user.Email, user.FullName, Roles = validRoles }, ct);

        var dto = new UserSummaryDto(user.Id, user.Email, user.FullName, user.Department, user.IsActive, validRoles);
        return CreatedAtAction(nameof(ListUsers), new { id = user.Id }, dto);
    }

    [HttpPut("users/{id:guid}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<UserSummaryDto>> UpdateUser(Guid id, [FromBody] UpdateUserRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(id.ToString())
            ?? throw new NotFoundException("Usuario no encontrado.");

        var validRoles = ValidateRoles(request.Roles);
        var currentRoles = await userManager.GetRolesAsync(user);

        if (currentUser.UserId == user.Id && (!request.IsActive || !validRoles.Contains(RoleNames.Admin)))
        {
            var admins = await userManager.GetUsersInRoleAsync(RoleNames.Admin);
            var activeAdmins = admins.Count(a => a.IsActive && a.Id != user.Id);
            if (activeAdmins == 0)
            {
                throw new DomainException("No puede desactivar ni quitar permisos de administrador al único administrador activo.");
            }
        }

        user.FullName = request.FullName.Trim();
        user.Department = request.Department?.Trim();
        user.IsActive = request.IsActive;

        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            throw new DomainException(string.Join("; ", updateResult.Errors.Select(e => e.Description)));
        }

        var toRemove = currentRoles.Except(validRoles).ToList();
        var toAdd = validRoles.Except(currentRoles).ToList();
        if (toRemove.Count > 0) await userManager.RemoveFromRolesAsync(user, toRemove);
        if (toAdd.Count > 0) await userManager.AddToRolesAsync(user, toAdd);

        if (!string.IsNullOrWhiteSpace(request.NewPassword))
        {
            var resetToken = await userManager.GeneratePasswordResetTokenAsync(user);
            var resetResult = await userManager.ResetPasswordAsync(user, resetToken, request.NewPassword);
            if (!resetResult.Succeeded)
            {
                throw new ValidationAppException("Contraseña inválida.",
                    new Dictionary<string, string[]> { ["newPassword"] = resetResult.Errors.Select(e => e.Description).ToArray() });
            }
        }

        if (!user.IsActive)
        {
            var activeTokens = await db.RefreshTokens.Where(r => r.UserId == user.Id && r.RevokedAt == null).ToListAsync(ct);
            foreach (var t in activeTokens) t.Revoke(DateTimeOffset.UtcNow);
            await db.SaveChangesAsync(ct);
        }

        await audit.LogAsync(null, "UserUpdated", nameof(ApplicationUser), user.Id.ToString(),
            new { user.FullName, user.Department, user.IsActive, Roles = validRoles }, ct);

        return Ok(new UserSummaryDto(user.Id, user.Email ?? string.Empty, user.FullName, user.Department, user.IsActive, validRoles));
    }

    private async Task<AuthResponse> IssueSessionAsync(ApplicationUser user, CancellationToken ct)
    {
        var roles = await userManager.GetRolesAsync(user);
        var (accessToken, expiresAt) = tokenService.CreateAccessToken(user, roles);
        var (rawRefresh, refreshHash) = tokenService.CreateRefreshToken();
        var now = DateTimeOffset.UtcNow;
        var refreshDays = Math.Max(1, jwtOptions.Value.RefreshTokenDays);

        var refreshEntity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = refreshHash,
            CreatedAt = now,
            ExpiresAt = now.AddDays(refreshDays),
            CreatedByIp = currentUser.IpAddress
        };

        db.RefreshTokens.Add(refreshEntity);
        await db.SaveChangesAsync(ct);

        SetRefreshCookie(rawRefresh, refreshEntity.ExpiresAt);

        var userDto = new UserSummaryDto(user.Id, user.Email ?? string.Empty, user.FullName, user.Department, user.IsActive, roles.ToList());
        return new AuthResponse(accessToken, expiresAt, userDto, rawRefresh);
    }

    private void SetRefreshCookie(string rawToken, DateTimeOffset expiresAt)
    {
        Response.Cookies.Append(RefreshCookieName, rawToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/api/v1/auth",
            Expires = expiresAt
        });
    }

    private void ClearRefreshCookie()
    {
        Response.Cookies.Delete(RefreshCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/api/v1/auth"
        });
    }

    private static List<string> ValidateRoles(IReadOnlyList<string> roles)
    {
        if (roles is null || roles.Count == 0)
        {
            throw new DomainException("Debe asignar al menos un rol al usuario.");
        }

        var normalized = new List<string>();
        foreach (var r in roles.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var match = RoleNames.All.FirstOrDefault(valid => valid.Equals(r.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw new DomainException($"El rol '{r}' no es válido.");
            normalized.Add(match);
        }

        return normalized;
    }
}
