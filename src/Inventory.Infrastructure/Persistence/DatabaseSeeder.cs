using Inventory.Application.Abstractions;
using Inventory.Domain.Entities;
using Inventory.Domain.Enums;
using Inventory.Infrastructure.Identity;
using Inventory.Infrastructure.Options;
using Inventory.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Inventory.Infrastructure.Persistence;

public sealed class DatabaseSeeder(
    InventoryDbContext db,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IPublicCodeGenerator codeGenerator,
    IOptions<DatabaseSettings> dbOptions,
    IHostEnvironment hostEnvironment,
    ILogger<DatabaseSeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (dbOptions.Value.AutoMigrate)
        {
            await db.Database.MigrateAsync(ct);
        }

        foreach (var role in RoleNames.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole<Guid>(role));
            }
        }

        if (!dbOptions.Value.SeedDefaultUsers)
        {
            return;
        }

        if (hostEnvironment.IsProduction())
        {
            logger.LogWarning("SeedDefaultUsers está deshabilitado por seguridad en entorno Production.");
            return;
        }

        var admin = await EnsureUserAsync("admin@empresa.local", "Admin123!", "Carlos Méndez", "TI / Sistemas", RoleNames.Admin);
        var encargado = await EnsureUserAsync("encargado@empresa.local", "Encargado123!", "Laura Gómez", "Operaciones", RoleNames.Encargado);
        var tecnico = await EnsureUserAsync("tecnico@empresa.local", "Tecnico123!", "Marco Rivas", "Mantenimiento", RoleNames.Tecnico);
        _ = await EnsureUserAsync("consulta@empresa.local", "Consulta123!", "Sofía Torres", "Auditoría", RoleNames.Consulta);

        if (!dbOptions.Value.SeedSampleData || await db.Locations.AnyAsync(ct))
        {
            return;
        }

        logger.LogInformation("Insertando datos semilla de demostración para InventarioQR...");

        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var sedeCentral = new Location
        {
            Id = Guid.NewGuid(),
            Name = "Planta Central",
            Code = "SEDE-CENTRAL",
            Description = "Sede principal operativa",
            CreatedAt = now
        };
        var tallerA = new Location
        {
            Id = Guid.NewGuid(),
            ParentId = sedeCentral.Id,
            Name = "Taller Mecánico A",
            Code = "TALLER-A",
            Description = "Área de mantenimiento y montaje",
            CreatedAt = now
        };
        var bodegaGen = new Location
        {
            Id = Guid.NewGuid(),
            ParentId = sedeCentral.Id,
            Name = "Bodega General",
            Code = "BOD-GEN",
            Description = "Almacén de herramientas y repuestos",
            CreatedAt = now
        };
        var oficinaTi = new Location
        {
            Id = Guid.NewGuid(),
            ParentId = sedeCentral.Id,
            Name = "Oficina TI y Redes",
            Code = "OF-TI",
            Description = "Centro de cómputo y soporte",
            CreatedAt = now
        };
        db.Locations.AddRange(sedeCentral, tallerA, bodegaGen, oficinaTi);

        var catHerramienta = new AssetCategory { Id = Guid.NewGuid(), Name = "Herramienta Eléctrica", DefaultMaintenanceDays = 90, Description = "Taladros, amoladoras y sierras", CreatedAt = now };
        var catComputo = new AssetCategory { Id = Guid.NewGuid(), Name = "Cómputo", DefaultMaintenanceDays = 180, Description = "Laptops, estaciones de trabajo y servidores", CreatedAt = now };
        var catMaquinaria = new AssetCategory { Id = Guid.NewGuid(), Name = "Maquinaria", DefaultMaintenanceDays = 60, Description = "Compresores, generadores y soldadoras", CreatedAt = now };
        var catMedicion = new AssetCategory { Id = Guid.NewGuid(), Name = "Instrumento de Medición", DefaultMaintenanceDays = 120, Description = "Multímetros, torquímetros y calibradores", CreatedAt = now };
        var catClima = new AssetCategory { Id = Guid.NewGuid(), Name = "Climatización", DefaultMaintenanceDays = 90, Description = "Unidades HVAC y extractores", CreatedAt = now };
        db.AssetCategories.AddRange(catHerramienta, catComputo, catMaquinaria, catMedicion, catClima);

        var assets = new List<Asset>
        {
            new()
            {
                Id = Guid.NewGuid(), PublicCode = codeGenerator.Generate(), InternalTag = "EQ-0001",
                Name = "Compresor Industrial 150L", CategoryId = catMaquinaria.Id, LocationId = tallerA.Id,
                Brand = "Ingersoll Rand", Model = "SS3L3", SerialNumber = "IR-2024-9901",
                PurchaseDate = today.AddDays(-400), PurchaseCost = 2450.00m, Supplier = "Suministros Industriales S.A.",
                Status = AssetStatus.Active, Department = "Mantenimiento", Notes = "Requiere drenaje semanal de condensado",
                CreatedAt = now, UpdatedAt = now
            },
            new()
            {
                Id = Guid.NewGuid(), PublicCode = codeGenerator.Generate(), InternalTag = "EQ-0002",
                Name = "Soldadora Inverter TIG/MMA 250A", CategoryId = catMaquinaria.Id, LocationId = tallerA.Id,
                Brand = "Lincoln Electric", Model = "Invertec 250", SerialNumber = "LE-88412",
                PurchaseDate = today.AddDays(-250), PurchaseCost = 1320.00m, Supplier = "Ferretería Industrial Norte",
                Status = AssetStatus.Active, Department = "Estructuras", CreatedAt = now, UpdatedAt = now
            },
            new()
            {
                Id = Guid.NewGuid(), PublicCode = codeGenerator.Generate(), InternalTag = "EQ-0003",
                Name = "Taladro Percutor Inalámbrico 20V", CategoryId = catHerramienta.Id, LocationId = bodegaGen.Id,
                Brand = "DeWalt", Model = "DCD996", SerialNumber = "DW-55210",
                PurchaseDate = today.AddDays(-180), PurchaseCost = 340.00m, Supplier = "ToolCenter",
                Status = AssetStatus.Active, Department = "Instalaciones", CreatedAt = now, UpdatedAt = now
            },
            new()
            {
                Id = Guid.NewGuid(), PublicCode = codeGenerator.Generate(), InternalTag = "TI-0004",
                Name = "Laptop Ingeniería ThinkPad P16", CategoryId = catComputo.Id, LocationId = oficinaTi.Id,
                Brand = "Lenovo", Model = "ThinkPad P16 Gen 2", SerialNumber = "PF4X9981",
                PurchaseDate = today.AddDays(-355), PurchaseCost = 2890.00m, Supplier = "TechCorp",
                Status = AssetStatus.Active, Department = "TI / Sistemas", CreatedAt = now, UpdatedAt = now
            },
            new()
            {
                Id = Guid.NewGuid(), PublicCode = codeGenerator.Generate(), InternalTag = "MED-0005",
                Name = "Multímetro True-RMS Fluke 87V", CategoryId = catMedicion.Id, LocationId = tallerA.Id,
                Brand = "Fluke", Model = "87V", SerialNumber = "FL-772011",
                PurchaseDate = today.AddDays(-300), PurchaseCost = 580.00m, Supplier = "Instrumentación Global",
                Status = AssetStatus.Active, Department = "Mantenimiento", CreatedAt = now, UpdatedAt = now
            },
            new()
            {
                Id = Guid.NewGuid(), PublicCode = codeGenerator.Generate(), InternalTag = "EQ-0006",
                Name = "Generador Eléctrico Diésel 15kVA", CategoryId = catMaquinaria.Id, LocationId = sedeCentral.Id,
                Brand = "Caterpillar", Model = "DE15E", SerialNumber = "CAT-15092",
                PurchaseDate = today.AddDays(-500), PurchaseCost = 6900.00m, Supplier = "Maquinaria Pesada Sur",
                Status = AssetStatus.InRepair, Department = "Energía", Notes = "En revisión de alternador",
                CreatedAt = now, UpdatedAt = now
            },
            new()
            {
                Id = Guid.NewGuid(), PublicCode = codeGenerator.Generate(), InternalTag = "CLI-0007",
                Name = "Chiller HVAC Zona Producción", CategoryId = catClima.Id, LocationId = sedeCentral.Id,
                Brand = "Carrier", Model = "30RB-080", SerialNumber = "CR-44108",
                PurchaseDate = today.AddDays(-335), PurchaseCost = 8400.00m, Supplier = "ClimaPro",
                Status = AssetStatus.Active, Department = "Planta", CreatedAt = now, UpdatedAt = now
            },
            new()
            {
                Id = Guid.NewGuid(), PublicCode = codeGenerator.Generate(), InternalTag = "EQ-0008",
                Name = "Amoladora Angular 9 pulgadas", CategoryId = catHerramienta.Id, LocationId = bodegaGen.Id,
                Brand = "Makita", Model = "GA9020", SerialNumber = "MK-902011",
                PurchaseDate = today.AddDays(-700), PurchaseCost = 210.00m, Supplier = "ToolCenter",
                Status = AssetStatus.Retired, Department = "Taller", Notes = "Dada de baja por desgaste de rotor",
                CreatedAt = now, UpdatedAt = now
            }
        };
        db.Assets.AddRange(assets);

        db.Assignments.AddRange(
            new Assignment
            {
                Id = Guid.NewGuid(), AssetId = assets[0].Id, AssigneeUserId = tecnico.Id,
                AssigneeName = tecnico.FullName, Department = "Mantenimiento",
                AssignedAt = now.AddDays(-30), DeliveredByUserId = encargado.Id,
                Notes = "Asignado para operación diaria en Taller A"
            },
            new Assignment
            {
                Id = Guid.NewGuid(), AssetId = assets[3].Id, AssigneeUserId = admin.Id,
                AssigneeName = admin.FullName, Department = "TI / Sistemas",
                AssignedAt = now.AddDays(-120), DeliveredByUserId = encargado.Id,
                Notes = "Estación portátil principal"
            },
            new Assignment
            {
                Id = Guid.NewGuid(), AssetId = assets[4].Id, AssigneeUserId = tecnico.Id,
                AssigneeName = tecnico.FullName, Department = "Mantenimiento",
                AssignedAt = now.AddDays(-15), DeliveredByUserId = encargado.Id,
                Notes = "Kit de diagnóstico eléctrico"
            });

        db.Warranties.AddRange(
            new Warranty
            {
                Id = Guid.NewGuid(), AssetId = assets[3].Id, Provider = "Lenovo Premier Support",
                StartDate = today.AddDays(-355), EndDate = today.AddDays(10),
                Terms = "Cobertura on-site siguiente día hábil", CreatedAt = now
            },
            new Warranty
            {
                Id = Guid.NewGuid(), AssetId = assets[1].Id, Provider = "Lincoln Electric Garantía Oficial",
                StartDate = today.AddDays(-370), EndDate = today.AddDays(-5),
                Terms = "Garantía estándar de 12 meses", CreatedAt = now
            },
            new Warranty
            {
                Id = Guid.NewGuid(), AssetId = assets[6].Id, Provider = "ClimaPro Servicios",
                StartDate = today.AddDays(-335), EndDate = today.AddDays(30),
                Terms = "Incluye compresores y tarjetas electrónicas", CreatedAt = now
            });

        var planCompresor = new MaintenancePlan
        {
            Id = Guid.NewGuid(), AssetId = assets[0].Id,
            Title = "Cambio de aceite, filtros y prueba de válvula",
            Description = "Inspección de presión, correas y cambio de aceite sintético",
            IntervalDays = 60, NextDueDate = today.AddDays(-4),
            ResponsibleUserId = tecnico.Id, IsActive = true, CreatedAt = now, UpdatedAt = now
        };
        var planCalibracion = new MaintenancePlan
        {
            Id = Guid.NewGuid(), AssetId = assets[4].Id,
            Title = "Calibración anual de precisión",
            Description = "Verificación contra patrón certificado",
            IntervalDays = 120, NextDueDate = today.AddDays(6),
            ResponsibleUserId = tecnico.Id, IsActive = true, CreatedAt = now, UpdatedAt = now
        };
        var planChiller = new MaintenancePlan
        {
            Id = Guid.NewGuid(), AssetId = assets[6].Id,
            Title = "Limpieza de serpentines y revisión de refrigerante",
            Description = "Lavado químico de condensador y chequeo de amperaje",
            IntervalDays = 90, NextDueDate = today.AddDays(22),
            ResponsibleUserId = encargado.Id, IsActive = true, CreatedAt = now, UpdatedAt = now
        };
        var planLaptop = new MaintenancePlan
        {
            Id = Guid.NewGuid(), AssetId = assets[3].Id,
            Title = "Limpieza térmica y diagnóstico SSD/batería",
            IntervalDays = 180, NextDueDate = today.AddDays(65),
            ResponsibleUserId = admin.Id, IsActive = true, CreatedAt = now, UpdatedAt = now
        };
        db.MaintenancePlans.AddRange(planCompresor, planCalibracion, planChiller, planLaptop);

        db.MaintenanceRecords.AddRange(
            new MaintenanceRecord
            {
                Id = Guid.NewGuid(), AssetId = assets[0].Id, MaintenancePlanId = planCompresor.Id,
                Type = MaintenanceType.Preventive, PerformedAt = now.AddDays(-64),
                TechnicianUserId = tecnico.Id, Description = "Cambio de aceite ISO VG 100 y filtro de admisión",
                Cost = 95.50m, PartsUsed = "Filtro admisión IR-44, 2L aceite sintético",
                NextDueDateCalculated = today.AddDays(-4), CreatedAt = now.AddDays(-64)
            },
            new MaintenanceRecord
            {
                Id = Guid.NewGuid(), AssetId = assets[5].Id, MaintenancePlanId = null,
                Type = MaintenanceType.Corrective, PerformedAt = now.AddDays(-2),
                TechnicianUserId = tecnico.Id, Description = "Falla en regulador AVR durante prueba de carga; pendiente repuesto",
                Cost = 320.00m, PartsUsed = "Diagnóstico eléctrico + desmontaje AVR", CreatedAt = now.AddDays(-2)
            });

        await db.SaveChangesAsync(ct);
    }

    private async Task<ApplicationUser> EnsureUserAsync(
        string email,
        string password,
        string fullName,
        string department,
        string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                Department = department,
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Error creando usuario semilla {email}: {errors}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }

        return user;
    }
}
