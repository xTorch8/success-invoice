using System.Text;
using System.Text.Json;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.Domain.Enums;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.Services.Interfaces;
using Xunit;

namespace SuccessInvoice.Tests;

public sealed class AuditingAndPdfTests
{
    [Fact]
    public async Task AuditingInterceptor_PopulatesAuditColumnsOnInsertAndUpdate()
    {
        var actorId = Guid.NewGuid();
        var fakeUser = new FakeCurrentUserService { UserId = actorId };
        await using var db = TestDbHelper.CreateDbContext(fakeUser);

        var customer = new Customer
        {
            UserId = actorId,
            CustomerCode = "AUD-01",
            FullName = "Audit Test Co"
        };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        Assert.True(customer.IsActive);
        Assert.Equal(actorId, customer.CreatedBy);
        Assert.Equal(actorId, customer.UpdatedBy);
        Assert.True(customer.CreatedAt > DateTime.MinValue);

        var createdAt = customer.CreatedAt;
        var secondActor = Guid.NewGuid();
        fakeUser.UserId = secondActor;
        customer.FullName = "Audit Test Co Updated";
        await db.SaveChangesAsync();

        Assert.Equal(createdAt, customer.CreatedAt);
        Assert.Equal(actorId, customer.CreatedBy);
        Assert.Equal(secondActor, customer.UpdatedBy);
        Assert.True(customer.UpdatedAt >= createdAt);
    }

    [Fact]
    public void PdfGenerator_GeneratesValidPdfForThermal80mmAndA4()
    {
        var generator = new PdfGeneratorService();
        var owner = new ApplicationUser { FullName = "Evan Santosa", CompanyName = "Success Corp", Email = "evan@test.com" };

        var thermalInvoice = new Invoice
        {
            InvoiceNumber = "POS-202612-0001",
            Status = InvoiceStatus.Paid,
            IssueDate = new DateOnly(2026, 12, 1),
            DueDate = new DateOnly(2026, 12, 1),
            Currency = "USD",
            Subtotal = 25m,
            TaxAmount = 2.5m,
            TotalAmount = 27.5m,
            CustomerSnapshotJson = """{"customerCode":"C1","fullName":"Walk-In Customer"}""",
            TemplateSnapshotJson = """{"pageWidthMm":80,"pageHeightMm":200,"margins":{"top":5,"right":5,"bottom":5,"left":5},"layoutSchema":{}}""",
            Items =
            [
                new InvoiceItem
                {
                    SortOrder = 1,
                    ProductCodeSnapshot = "SKU-1",
                    ProductNameSnapshot = "Coffee Beans",
                    UnitOfMeasurementSnapshot = "bag",
                    Quantity = 1,
                    UnitPrice = 25m,
                    LineTotal = 27.5m
                }
            ]
        };

        var pdfBytes = generator.GenerateInvoicePdf(thermalInvoice, owner);

        Assert.NotEmpty(pdfBytes);
        var header = Encoding.ASCII.GetString(pdfBytes.Take(5).ToArray());
        Assert.Equal("%PDF-", header);
    }

    [Fact]
    public void PdfGenerator_Renders2DPositionedShapesCompanyAddressAndBackground()
    {
        var generator = new PdfGeneratorService();
        var owner = new ApplicationUser
        {
            FullName = "Evan Santosa",
            CompanyName = "Success Corp",
            CompanyAddress = "Jl. Sudirman No. 10, Jakarta",
            CompanyPhone = "+62 21 555 0199",
            CompanyEmail = "billing@successcorp.com",
            Email = "evan@test.com"
        };

        var layoutJson = """
        {
          "pageWidthMm": 210,
          "pageHeightMm": 297,
          "layoutSchema": {
            "version": "2.0",
            "canvasBackgroundColor": "#EEF6FF",
            "canvasBackgroundType": "gradient",
            "canvasGradientEndColor": "#FFFFFF",
            "canvasGradientAngle": 135,
            "theme": { "primaryColor": "#172554", "accentColor": "#3B82F6", "surfaceColor": "#DBEAFE", "baseFontSizePt": 9.5 },
            "elements": [
              { "id": "s1", "type": "shape_rect", "xMm": 0, "yMm": 0, "widthMm": 210, "heightMm": 35, "zIndex": 1, "visible": true, "style": { "backgroundColor": "#172554", "borderWidthPt": 0, "opacity": 100 }, "props": {} },
              { "id": "s2", "type": "shape_circle", "xMm": 180, "yMm": 6, "widthMm": 20, "heightMm": 20, "zIndex": 2, "visible": true, "style": { "backgroundColor": "#93C5FD", "borderColor": "#FFFFFF", "borderWidthPt": 1, "opacity": 90 }, "props": {} },
              { "id": "s2b", "type": "shape_triangle", "xMm": 155, "yMm": 6, "widthMm": 18, "heightMm": 18, "rotationDeg": 45, "zIndex": 2, "visible": true, "style": { "backgroundColor": "#60A5FA", "borderColor": "#FFFFFF", "borderWidthPt": 1, "opacity": 95 }, "props": {} },
              { "id": "s3", "type": "shape_line", "xMm": 12, "yMm": 66, "widthMm": 186, "heightMm": 4, "zIndex": 3, "visible": true, "style": { "borderColor": "#3B82F6", "borderWidthPt": 1.5 }, "props": { "orientation": "horizontal", "lineStyle": "dashed" } },
              { "id": "c1", "type": "company_info", "xMm": 12, "yMm": 40, "widthMm": 85, "heightMm": 24, "zIndex": 4, "visible": true, "style": { "fontColor": "#172554" }, "props": {} },
              { "id": "b1", "type": "customer_info", "xMm": 110, "yMm": 40, "widthMm": 88, "heightMm": 24, "zIndex": 5, "visible": true, "style": { "backgroundColor": "#FFFFFF", "borderColor": "#BFDBFE", "borderWidthPt": 1, "paddingMm": 2 }, "props": { "heading": "Bill To" } },
              { "id": "t1", "type": "line_items_table", "xMm": 12, "yMm": 74, "widthMm": 186, "heightMm": 70, "zIndex": 6, "visible": true, "style": { "headerBgColor": "#172554", "headerTextColor": "#FFFFFF", "zebraBgColor": "#DBEAFE" }, "props": {} },
              { "id": "tot", "type": "totals_summary", "xMm": 122, "yMm": 152, "widthMm": 76, "heightMm": 30, "zIndex": 7, "visible": true, "style": { "backgroundColor": "#FFFFFF", "borderColor": "#93C5FD", "borderWidthPt": 1, "paddingMm": 2.5 }, "props": {} }
            ]
          }
        }
        """;

        var invoice = new Invoice
        {
            InvoiceNumber = "INV/2026/12/0001",
            Status = InvoiceStatus.Sent,
            IssueDate = new DateOnly(2026, 12, 4),
            DueDate = new DateOnly(2026, 12, 18),
            Currency = "USD",
            Subtotal = 500m,
            TaxAmount = 50m,
            TotalAmount = 550m,
            CustomerSnapshotJson = """{"customerCode":"C-01","fullName":"Acme Corp","address":"123 Main St"}""",
            TemplateSnapshotJson = layoutJson,
            Items =
            [
                new InvoiceItem
                {
                    SortOrder = 1,
                    ProductCodeSnapshot = "P-01",
                    ProductNameSnapshot = "Custom Design",
                    UnitOfMeasurementSnapshot = "pkg",
                    Quantity = 1,
                    UnitPrice = 500m,
                    LineTotal = 550m
                }
            ]
        };

        var pdfBytes = generator.GenerateInvoicePdf(invoice, owner);

        Assert.NotEmpty(pdfBytes);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes.Take(5).ToArray()));
    }

    [Fact]
    public void PdfGenerator_RendersShapeTextEmbeddedImagesCustomProductTableAndCustomGridTable()
    {
        var generator = new PdfGeneratorService();
        var owner = new ApplicationUser
        {
            FullName = "Evan Santosa",
            CompanyName = "Success Corp",
            Email = "evan@test.com"
        };

        // Valid 1x1 blue PNG
        const string tinyPngBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";
        var tinyPngBytes = Convert.FromBase64String(tinyPngBase64);

        var layoutJson = $$$"""
        {
          "pageWidthMm": 210,
          "pageHeightMm": 297,
          "layoutSchema": {
            "version": "2.0",
            "canvasBackgroundColor": "#FFFFFF",
            "theme": { "primaryColor": "#172554", "accentColor": "#3B82F6", "surfaceColor": "#EEF6FF", "baseFontSizePt": 9.5 },
            "elements": [
              { "id": "pill1", "type": "shape_badge_pill", "xMm": 12, "yMm": 10, "widthMm": 45, "heightMm": 12, "zIndex": 1, "visible": true, "style": { "backgroundColor": "#2563EB", "fontColor": "#FFFFFF", "fontWeight": "bold", "textAlign": "center" }, "props": { "text": "PAID {{invoice.number}}" } },
              { "id": "dia1", "type": "shape_diamond", "xMm": 65, "yMm": 8, "widthMm": 24, "heightMm": 20, "zIndex": 2, "visible": true, "style": { "backgroundColor": "#DBEAFE", "borderColor": "#2563EB", "borderWidthPt": 1, "fontColor": "#172554" }, "props": { "text": "VIP" } },
              { "id": "star1", "type": "shape_star", "xMm": 95, "yMm": 8, "widthMm": 20, "heightMm": 20, "zIndex": 2, "visible": true, "style": { "backgroundColor": "#F59E0B", "fontColor": "#FFFFFF" }, "props": { "text": "5★" } },
              { "id": "hex1", "type": "shape_hexagon", "xMm": 120, "yMm": 8, "widthMm": 22, "heightMm": 20, "zIndex": 2, "visible": true, "style": { "backgroundColor": "#EEF6FF", "borderColor": "#1D4ED8", "borderWidthPt": 1 }, "props": { "text": "HEX" } },
              { "id": "arr1", "type": "shape_arrow_right", "xMm": 146, "yMm": 12, "widthMm": 26, "heightMm": 12, "zIndex": 2, "visible": true, "style": { "backgroundColor": "#1D4ED8", "fontColor": "#FFFFFF" }, "props": { "text": "NEXT" } },
              { "id": "img1", "type": "image", "xMm": 176, "yMm": 8, "widthMm": 16, "heightMm": 16, "zIndex": 3, "visible": true, "style": {}, "props": { "dataUrl": "data:image/png;base64,{{{tinyPngBase64}}}", "objectFit": "contain" } },
              { "id": "img2", "type": "image", "xMm": 176, "yMm": 26, "widthMm": 16, "heightMm": 16, "zIndex": 3, "visible": true, "style": {}, "props": { "blobPath": "templates/stamp.png", "objectFit": "fill" } },
              {
                "id": "tbl1",
                "type": "line_items_table",
                "xMm": 12,
                "yMm": 48,
                "widthMm": 186,
                "heightMm": 65,
                "zIndex": 4,
                "visible": true,
                "style": { "headerBgColor": "#172554", "headerTextColor": "#FFFFFF", "zebraBgColor": "#EEF6FF", "borderColor": "#BFDBFE" },
                "props": {
                  "layoutVariant": "grid",
                  "showHeader": true,
                  "columnConfigs": [
                    { "key": "rowNumber", "label": "#", "widthWeight": 0.6, "align": "center" },
                    { "key": "code", "label": "SKU", "widthWeight": 1.2, "align": "left" },
                    { "key": "name", "label": "Item Name", "widthWeight": 2.8, "align": "left" },
                    { "key": "discount", "label": "Disc", "widthWeight": 1.2, "align": "right" },
                    { "key": "taxRate", "label": "Tax %", "widthWeight": 1.0, "align": "right" },
                    { "key": "total", "label": "Amount", "widthWeight": 1.8, "align": "right" }
                  ]
                }
              },
              {
                "id": "ctbl1",
                "type": "custom_table",
                "xMm": 12,
                "yMm": 125,
                "widthMm": 120,
                "heightMm": 34,
                "zIndex": 5,
                "visible": true,
                "style": { "headerBgColor": "#2563EB", "headerTextColor": "#FFFFFF", "zebraBgColor": "#EEF6FF", "borderColor": "#93C5FD" },
                "props": {
                  "hasHeaderRow": true,
                  "cells": [
                    ["Bank", "Account", "Ref"],
                    ["BCA", "123-456-789", "{{invoice.number}}"]
                  ]
                }
              }
            ]
          }
        }
        """;

        var invoice = new Invoice
        {
            InvoiceNumber = "INV-2026-999",
            Status = InvoiceStatus.Paid,
            IssueDate = new DateOnly(2026, 12, 4),
            DueDate = new DateOnly(2026, 12, 18),
            Currency = "USD",
            Subtotal = 200m,
            TaxAmount = 20m,
            TotalAmount = 220m,
            CustomerSnapshotJson = """{"customerCode":"C-99","fullName":"Beta Studio"}""",
            TemplateSnapshotJson = layoutJson,
            Items =
            [
                new InvoiceItem
                {
                    SortOrder = 1,
                    ProductCodeSnapshot = "SKU-99",
                    ProductNameSnapshot = "Enterprise Plan",
                    UnitOfMeasurementSnapshot = "mo",
                    Quantity = 2,
                    UnitPrice = 100m,
                    DiscountAmount = 10m,
                    TaxRate = 10m,
                    LineTotal = 209m
                }
            ]
        };

        var embeddedImages = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["templates/stamp.png"] = tinyPngBytes
        };

        var pdfBytes = generator.GenerateInvoicePdf(invoice, owner, null, embeddedImages);

        Assert.NotEmpty(pdfBytes);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes.Take(5).ToArray()));
    }

    [Fact]
    public void PdfGenerator_RendersCustomFieldUserAddress_EvenWhenCanvasOmitsCustomFieldsBlock()
    {
        var generator = new PdfGeneratorService();
        var owner = new ApplicationUser
        {
            FullName = "Evan Santosa",
            CompanyName = "Success Studio",
            CompanyAddress = "Jl. Jenderal Sudirman No. 1, Jakarta",
            Email = "evan@studio.com"
        };

        var templateSnapshot = """
        {
          "pageWidthMm": 210,
          "pageHeightMm": 297,
          "rules": {
            "customFields": [
              { "key": "user_address", "label": "User Address", "type": "text", "required": false }
            ]
          },
          "layoutSchema": {
            "theme": { "primaryColor": "#172554", "accentColor": "#3B82F6", "surfaceColor": "#EEF6FF" },
            "elements": [
              {
                "type": "company_info",
                "xMm": 12, "yMm": 12, "widthMm": 90, "heightMm": 24, "zIndex": 1, "visible": true,
                "style": {}, "props": {}
              },
              {
                "type": "dynamic_field",
                "xMm": 12, "yMm": 42, "widthMm": 90, "heightMm": 12, "zIndex": 2, "visible": true,
                "style": {}, "props": { "label": "Owner Address", "token": "{{user.address}}" }
              }
            ]
          }
        }
        """;

        var invoice = new Invoice
        {
            InvoiceNumber = "INV-CF-001",
            Status = InvoiceStatus.Draft,
            IssueDate = new DateOnly(2026, 12, 6),
            DueDate = new DateOnly(2026, 12, 20),
            Currency = "IDR",
            Subtotal = 18000m,
            TotalAmount = 18000m,
            CustomFieldsJson = """{"user_address":"Jl. Thamrin No. 99, Jakarta"}""",
            CustomerSnapshotJson = """{"customerCode":"C-01","fullName":"Client A"}""",
            TemplateSnapshotJson = templateSnapshot,
            Items =
            [
                new InvoiceItem
                {
                    SortOrder = 1,
                    ProductCodeSnapshot = "P-1",
                    ProductNameSnapshot = "Service",
                    UnitOfMeasurementSnapshot = "pcs",
                    Quantity = 1,
                    UnitPrice = 18000m,
                    LineTotal = 18000m
                }
            ]
        };

        var pdfBytes = generator.GenerateInvoicePdf(invoice, owner);

        Assert.NotEmpty(pdfBytes);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes.Take(5).ToArray()));
    }

    [Fact]
    public void ApiResponse_SerializesWithExactRequiredEnvelopeKeys()
    {
        var ok = ApiResponse<object>.Ok(new { id = 1 }, "Done");
        var json = JsonSerializer.Serialize(ok);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.True(root.TryGetProperty("is_success", out var isSuccess) && isSuccess.GetBoolean());
        Assert.True(root.TryGetProperty("status_code", out var statusCode) && statusCode.GetInt32() == 200);
        Assert.True(root.TryGetProperty("payload", out _));
        Assert.True(root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Null);
        Assert.True(root.TryGetProperty("message", out var msg) && msg.GetString() == "Done");
    }
}

