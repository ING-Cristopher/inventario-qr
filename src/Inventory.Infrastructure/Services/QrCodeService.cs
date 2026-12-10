using Inventory.Application.Abstractions;
using Inventory.Application.DTOs;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Inventory.Infrastructure.Services;

public sealed class QrCodeService : IQrCodeService
{
    static QrCodeService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] GeneratePng(string url)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(8);
    }

    public string GenerateSvg(string url)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        var svg = new SvgQRCode(data);
        return svg.GetGraphic(6);
    }

    public byte[] GenerateLabelsPdf(IReadOnlyList<QrLabelItemDto> items)
    {
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.2f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(8.5f).FontColor(Colors.Grey.Darken4));

                page.Header().PaddingBottom(8).Row(row =>
                {
                    row.RelativeItem().Text("Etiquetas QR de Inventario").SemiBold().FontSize(12);
                    row.AutoItem().Text($"Generado: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC").FontSize(8).FontColor(Colors.Grey.Darken1);
                });

                page.Content().Column(col =>
                {
                    col.Spacing(8);
                    foreach (var chunk in items.Chunk(3))
                    {
                        col.Item().Row(row =>
                        {
                            row.Spacing(8);
                            foreach (var item in chunk)
                            {
                                var pngBytes = GeneratePng(item.QrUrl);
                                row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten1).Padding(8).Column(card =>
                                {
                                    card.Spacing(4);
                                    card.Item().AlignCenter().Width(92).Height(92).Image(pngBytes);
                                    card.Item().AlignCenter().Text(item.InternalTag).Bold().FontSize(10);
                                    card.Item().AlignCenter().Text(Truncate(item.Name, 32)).SemiBold().FontSize(8.5f);
                                    card.Item().AlignCenter().Text(Truncate(item.LocationName, 28)).FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                                    card.Item().AlignCenter().Background(Colors.Grey.Lighten3).PaddingHorizontal(4).PaddingVertical(2)
                                        .Text($"QR: {item.PublicCode}").FontSize(7.5f).SemiBold();
                                });
                            }

                            for (var empty = chunk.Length; empty < 3; empty++)
                            {
                                row.RelativeItem();
                            }
                        });
                    }
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Página ");
                    text.CurrentPageNumber();
                    text.Span(" de ");
                    text.TotalPages();
                });
            });
        });

        return document.GeneratePdf();
    }

    private static string Truncate(string value, int maxLen) =>
        value.Length <= maxLen ? value : value[..(maxLen - 1)] + "…";
}
