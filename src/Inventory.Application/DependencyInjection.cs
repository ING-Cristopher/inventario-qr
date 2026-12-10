using FluentValidation;
using Inventory.Application.Abstractions;
using Inventory.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Inventory.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<CatalogService>();
        services.AddScoped<IFileValidator, FileValidator>();
        services.AddScoped<CatalogService>();
        services.AddScoped<AssetService>();
        services.AddScoped<AssignmentService>();
        services.AddScoped<MaintenanceService>();
        services.AddScoped<AttachmentService>();
        services.AddScoped<IAlertEvaluationService, AlertEvaluationService>();
        services.AddScoped<DashboardService>();

        return services;
    }
}
