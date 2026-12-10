using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Inventory.IntegrationTests.Fixtures;

namespace Inventory.IntegrationTests;

[Collection("Integration")]
public sealed class FunctionalFlowTests(InventoryApiFixture fixture)
{
    [Fact]
    public async Task Catalogs_RejectLocationCycles_AndSupportCrud()
    {
        using var encargado = await fixture.CreateAuthenticatedClientAsync("encargado@empresa.local", "Encargado123!");
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();

        var parentResp = await encargado.PostAsJsonAsync("/api/v1/locations", new
        {
            name = $"Edificio {suffix}",
            code = $"ED-{suffix}",
            description = "Prueba"
        });
        Assert.Equal(HttpStatusCode.Created, parentResp.StatusCode);
        var parentId = (await parentResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var childResp = await encargado.PostAsJsonAsync("/api/v1/locations", new
        {
            parentId,
            name = $"Piso {suffix}",
            code = $"PS-{suffix}"
        });
        Assert.Equal(HttpStatusCode.Created, childResp.StatusCode);
        var childId = (await childResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Intentar asignar childId como padre de parentId -> ciclo circular -> 400
        var cycleResp = await encargado.PutAsJsonAsync($"/api/v1/locations/{parentId}", new
        {
            parentId = childId,
            name = $"Edificio {suffix}",
            code = $"ED-{suffix}"
        });
        Assert.Equal(HttpStatusCode.BadRequest, cycleResp.StatusCode);

        // Limpiar en orden hijo -> padre
        Assert.Equal(HttpStatusCode.NoContent, (await encargado.DeleteAsync($"/api/v1/locations/{childId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await encargado.DeleteAsync($"/api/v1/locations/{parentId}")).StatusCode);
    }

    [Fact]
    public async Task Assets_QrGeneration_BatchPdf_AndCsvImportExport_WorkEndToEnd()
    {
        using var encargado = await fixture.CreateAuthenticatedClientAsync("encargado@empresa.local", "Encargado123!");

        var categories = await encargado.GetFromJsonAsync<JsonElement>("/api/v1/categories");
        var locations = await encargado.GetFromJsonAsync<JsonElement>("/api/v1/locations");
        var categoryId = categories[0].GetProperty("id").GetGuid();
        var categoryName = categories[0].GetProperty("name").GetString()!;
        var locationId = locations[0].GetProperty("id").GetGuid();
        var locationCode = locations[0].GetProperty("code").GetString()!;

        var tag = $"TST-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var createResp = await encargado.PostAsJsonAsync("/api/v1/assets", new
        {
            internalTag = tag,
            name = "=SUM(1,2) Osciloscopio Digital",
            categoryId,
            locationId,
            brand = "Tektronix",
            model = "TBS1052C",
            serialNumber = "TEK-1001",
            status = "Active"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<JsonElement>();
        var assetId = created.GetProperty("id").GetGuid();

        // QR PNG
        var pngResp = await encargado.GetAsync($"/api/v1/assets/{assetId}/qr?format=png");
        Assert.Equal(HttpStatusCode.OK, pngResp.StatusCode);
        var pngBytes = await pngResp.Content.ReadAsByteArrayAsync();
        Assert.True(pngBytes.Length > 8 && pngBytes[0] == 0x89 && pngBytes[1] == 0x50 && pngBytes[2] == 0x4E && pngBytes[3] == 0x47);

        // QR SVG
        var svgResp = await encargado.GetAsync($"/api/v1/assets/{assetId}/qr?format=svg");
        Assert.Equal(HttpStatusCode.OK, svgResp.StatusCode);
        var svgText = await svgResp.Content.ReadAsStringAsync();
        Assert.Contains("<svg", svgText);

        // Lote PDF
        var pdfResp = await encargado.PostAsJsonAsync("/api/v1/assets/qr-batch", new { assetIds = new[] { assetId } });
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

        // Exportación CSV neutralizando fórmula (=SUM -> '=SUM)
        var csvExport = await encargado.GetStringAsync($"/api/v1/assets/export?q={tag}");
        Assert.Contains("'=SUM(1,2) Osciloscopio Digital", csvExport);

        // Importación CSV (1 válida, 1 inválida)
        var importTag = $"IMP-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var csvBody =
            $"InternalTag,Name,CategoryName,LocationCode,Brand,Model,SerialNumber,PurchaseDate,PurchaseCost,Supplier,Department,Notes\n" +
            $"{importTag},Bomba Hidráulica,{categoryName},{locationCode},Bosch,BH-2,SN-9,2026-01-10,450.50,Prov,Taller,OK\n" +
            $"BAD-ROW,Equipo Sin Cat,CategoriaInexistente,{locationCode}\n";

        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes(csvBody));
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/csv");
        form.Add(fileContent, "file", "import.csv");

        var importResp = await encargado.PostAsync("/api/v1/assets/import", form);
        Assert.Equal(HttpStatusCode.OK, importResp.StatusCode);
        var importResult = await importResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, importResult.GetProperty("totalRows").GetInt32());
        Assert.Equal(1, importResult.GetProperty("createdCount").GetInt32());
        Assert.Equal(1, importResult.GetProperty("errors").GetArrayLength());

        // Limpiar activo creado
        Assert.Equal(HttpStatusCode.NoContent, (await encargado.DeleteAsync($"/api/v1/assets/{assetId}")).StatusCode);
    }

    [Fact]
    public async Task Assignments_EnforceSingleActiveConstraint_AndTrackHistoryAndAudit()
    {
        using var encargado = await fixture.CreateAuthenticatedClientAsync("encargado@empresa.local", "Encargado123!");
        var categories = await encargado.GetFromJsonAsync<JsonElement>("/api/v1/categories");
        var locations = await encargado.GetFromJsonAsync<JsonElement>("/api/v1/locations");

        var tag = $"ASG-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var createResp = await encargado.PostAsJsonAsync("/api/v1/assets", new
        {
            internalTag = tag,
            name = "Equipo Asignable Prueba",
            categoryId = categories[0].GetProperty("id").GetGuid(),
            locationId = locations[0].GetProperty("id").GetGuid(),
            status = "Active"
        });
        var assetId = (await createResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // 1. Primera asignación -> 200
        var assign1 = await encargado.PostAsJsonAsync($"/api/v1/assets/{assetId}/assign", new
        {
            assigneeName = "Juan Pérez",
            department = "Taller",
            notes = "Entrega inicial"
        });
        Assert.Equal(HttpStatusCode.OK, assign1.StatusCode);

        // 2. Doble asignación activa -> 409 Conflict
        var assignDup = await encargado.PostAsJsonAsync($"/api/v1/assets/{assetId}/assign", new
        {
            assigneeName = "Otro Técnico",
            department = "Taller"
        });
        Assert.Equal(HttpStatusCode.Conflict, assignDup.StatusCode);

        // 3. Devolución -> 200
        var ret = await encargado.PostAsJsonAsync($"/api/v1/assets/{assetId}/return", new
        {
            returnNotes = "Devuelto completo"
        });
        Assert.Equal(HttpStatusCode.OK, ret.StatusCode);

        // 4. Reasignación -> 200
        var assign2 = await encargado.PostAsJsonAsync($"/api/v1/assets/{assetId}/assign", new
        {
            assigneeName = "Ana López",
            department = "Operaciones"
        });
        Assert.Equal(HttpStatusCode.OK, assign2.StatusCode);

        // Verificar historial (2 registros) y auditoría
        var history = await encargado.GetFromJsonAsync<JsonElement>($"/api/v1/assets/{assetId}/assignments");
        Assert.Equal(2, history.GetArrayLength());

        var audits = await encargado.GetFromJsonAsync<JsonElement>($"/api/v1/audit-logs?assetId={assetId}");
        Assert.True(audits.GetProperty("totalCount").GetInt32() >= 4);

        await encargado.DeleteAsync($"/api/v1/assets/{assetId}");
    }

    [Fact]
    public async Task MaintenanceAndAlerts_RecalculateNextDueDate_AndAreIdempotent()
    {
        fixture.EmailSender.Clear();

        using var encargado = await fixture.CreateAuthenticatedClientAsync("encargado@empresa.local", "Encargado123!");
        using var tecnico = await fixture.CreateAuthenticatedClientAsync("tecnico@empresa.local", "Tecnico123!");
        using var admin = await fixture.CreateAuthenticatedClientAsync("admin@empresa.local", "Admin123!");

        var categories = await encargado.GetFromJsonAsync<JsonElement>("/api/v1/categories");
        var locations = await encargado.GetFromJsonAsync<JsonElement>("/api/v1/locations");

        var tag = $"MNT-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var assetResp = await encargado.PostAsJsonAsync("/api/v1/assets", new
        {
            internalTag = tag,
            name = "Prensa Hidráulica Test",
            categoryId = categories[0].GetProperty("id").GetGuid(),
            locationId = locations[0].GetProperty("id").GetGuid(),
            status = "Active"
        });
        var assetId = (await assetResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var planResp = await encargado.PostAsJsonAsync($"/api/v1/assets/{assetId}/maintenance-plans", new
        {
            title = "Revisión de sellos",
            intervalDays = 45,
            nextDueDate = today.AddDays(5).ToString("yyyy-MM-dd"),
            isActive = true
        });
        Assert.Equal(HttpStatusCode.Created, planResp.StatusCode);
        var planId = (await planResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var warrantyResp = await encargado.PostAsJsonAsync($"/api/v1/assets/{assetId}/warranties", new
        {
            provider = "Bosch Industrial",
            startDate = today.AddDays(-300).ToString("yyyy-MM-dd"),
            endDate = today.AddDays(6).ToString("yyyy-MM-dd"),
            terms = "Cobertura total"
        });
        Assert.Equal(HttpStatusCode.Created, warrantyResp.StatusCode);

        // Primera evaluación de alertas -> crea notificaciones y envía correos
        var eval1Resp = await admin.PostAsync("/api/v1/notifications/evaluate", null);
        Assert.Equal(HttpStatusCode.OK, eval1Resp.StatusCode);
        var eval1 = await eval1Resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(eval1.GetProperty("notificationsCreated").GetInt32() > 0);
        Assert.True(eval1.GetProperty("emailsSent").GetInt32() > 0);
        Assert.Contains(fixture.EmailSender.Sent, m => m.Subject.Contains(tag));

        // Segunda evaluación el mismo día -> idempotente (0 nuevas)
        var eval2Resp = await admin.PostAsync("/api/v1/notifications/evaluate", null);
        Assert.Equal(HttpStatusCode.OK, eval2Resp.StatusCode);
        var eval2 = await eval2Resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, eval2.GetProperty("notificationsCreated").GetInt32());
        Assert.Equal(0, eval2.GetProperty("emailsSent").GetInt32());

        // Registrar mantenimiento preventivo -> recalcula nextDueDate (+45 días)
        var performedOn = new DateTimeOffset(today.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var recResp = await tecnico.PostAsJsonAsync($"/api/v1/assets/{assetId}/maintenance", new
        {
            maintenancePlanId = planId,
            type = "Preventive",
            performedAt = performedOn,
            description = "Cambio de empaques y prueba hidráulica",
            cost = 120.00m,
            newAssetStatus = "Active"
        });
        Assert.Equal(HttpStatusCode.Created, recResp.StatusCode);
        var recJson = await recResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(today.AddDays(45).ToString("yyyy-MM-dd"), recJson.GetProperty("nextDueDateCalculated").GetString());

        // Verificar resumen del dashboard y marcar notificación como leída
        var summary = await admin.GetFromJsonAsync<JsonElement>("/api/v1/dashboard/summary?days=30");
        Assert.True(summary.GetProperty("totalAssets").GetInt32() >= 1);

        var notifs = await admin.GetFromJsonAsync<JsonElement>("/api/v1/notifications?unreadOnly=true");
        if (notifs.GetProperty("items").GetArrayLength() > 0)
        {
            var notifId = notifs.GetProperty("items")[0].GetProperty("id").GetGuid();
            var markResp = await admin.PostAsync($"/api/v1/notifications/{notifId}/read", null);
            Assert.Equal(HttpStatusCode.NoContent, markResp.StatusCode);
        }

        await admin.DeleteAsync($"/api/v1/assets/{assetId}");
    }
}
