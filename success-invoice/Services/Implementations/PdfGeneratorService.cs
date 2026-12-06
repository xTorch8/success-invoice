using System.Globalization;
using System.Text.Json;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SuccessInvoice.Domain.Constants;
using SuccessInvoice.Domain.Entities;

namespace SuccessInvoice.Services.Interfaces;

public interface IPdfGeneratorService
{
    byte[] GenerateInvoicePdf(
        Invoice invoice,
        ApplicationUser owner,
        byte[]? logoBytes = null,
        IReadOnlyDictionary<string, byte[]>? embeddedImages = null);
}

public sealed class PdfGeneratorService : IPdfGeneratorService
{
    static PdfGeneratorService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.ThrowOnMissingTextGlyphs = false;
    }

    private static readonly HashSet<string> TextFlowTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "dynamic_field", "custom_text", "customer_info", "company_info",
        "invoice_meta", "notes_terms", "custom_fields", "payment_info"
    };

    private static readonly HashSet<string> ShapeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "shape_rect", "shape_circle", "shape_triangle", "shape_diamond",
        "shape_pentagon", "shape_hexagon", "shape_star", "shape_parallelogram",
        "shape_arrow_right", "shape_badge_pill", "shape_callout", "shape_line"
    };

    public byte[] GenerateInvoicePdf(
        Invoice invoice,
        ApplicationUser owner,
        byte[]? logoBytes = null,
        IReadOnlyDictionary<string, byte[]>? embeddedImages = null)
    {
        var templateSnapshot = ParseJson(invoice.TemplateSnapshotJson);
        var customerSnapshot = ParseJson(invoice.CustomerSnapshotJson);
        var customFields = ParseDict(invoice.CustomFieldsJson);
        var customFieldLabels = ParseCustomFieldLabels(templateSnapshot);

        var widthMm = (float)GetDecimal(templateSnapshot, "pageWidthMm", 210m);
        var heightMm = (float)GetDecimal(templateSnapshot, "pageHeightMm", 297m);
        var isCompact = widthMm <= 110f;

        var layout = TryGetObj(templateSnapshot, "layoutSchema");
        var theme = TryGetObj(layout, "theme");
        var primaryColor = SanitizeHex(GetString(theme, "primaryColor", "#172554"), "#172554");
        var accentColor = SanitizeHex(GetString(theme, "accentColor", "#3B82F6"), "#3B82F6");
        var surfaceColor = SanitizeHex(GetString(theme, "surfaceColor", "#EEF6FF"), "#EEF6FF");
        var canvasBg = SanitizeHex(GetString(layout, "canvasBackgroundColor", "#FFFFFF"), "#FFFFFF");
        var canvasBgType = GetString(layout, "canvasBackgroundType", "solid");
        var canvasGradEnd = SanitizeHex(GetString(layout, "canvasGradientEndColor", "#DBEAFE"), "#DBEAFE");
        var canvasGradAngle = (float)GetDecimal(layout, "canvasGradientAngle", 135m);
        var canvasBorderColor = GetOptionalHex(layout, "canvasBorderColor");
        var canvasBorderWidth = (float)GetDecimal(layout, "canvasBorderWidthPt", 0m);
        var baseFontPt = (float)GetDecimal(theme, "baseFontSizePt", isCompact ? 7.5m : 9.5m);

        var elements = ParseElements(layout);

        // If the invoice has custom field values but the template canvas doesn't place a custom_fields box
        // or reference {{custom.*}} tokens anywhere, append an automatic custom_fields block so values are never lost.
        if (elements.Count > 0 && customFields.Count > 0 && !LayoutReferencesCustomFields(elements))
        {
            var marginX = isCompact ? 5m : 12m;
            var maxBottom = elements.Max(e => e.YMm + e.HeightMm);
            var boxHeight = Math.Max(16m, 8m + (customFields.Count * 5m));
            var yPos = Math.Min(maxBottom + 4m, Math.Max(marginX, (decimal)heightMm - boxHeight - 6m));
            var maxZ = elements.Max(e => e.ZIndex);
            elements.Add(new LayoutElement(
                "custom_fields",
                marginX,
                yPos,
                Math.Max(20m, (decimal)widthMm - (marginX * 2m)),
                boxHeight,
                0f,
                maxZ + 1,
                default,
                default));
        }

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(new PageSize(widthMm, heightMm, Unit.Millimetre));
                page.PageColor(canvasBg);
                page.DefaultTextStyle(x => x.FontSize(baseFontPt).FontColor("#1E293B"));

                if (string.Equals(canvasBgType, "gradient", StringComparison.OrdinalIgnoreCase) ||
                    (canvasBorderWidth > 0f && !string.IsNullOrEmpty(canvasBorderColor)))
                {
                    var bgSvg = BuildCanvasBackgroundSvg(widthMm, heightMm, canvasBg, canvasBgType, canvasGradEnd, canvasGradAngle, canvasBorderColor, canvasBorderWidth);
                    page.Background().Svg(bgSvg).FitArea();
                }

                if (elements.Count == 0)
                {
                    page.Margin(isCompact ? 5f : 12f, Unit.Millimetre);
                    page.Content().Column(col =>
                    {
                        col.Spacing(isCompact ? 5 : 10);
                        RenderDefaultFallback(col, invoice, owner, customerSnapshot, customFields, customFieldLabels, logoBytes, primaryColor, accentColor, surfaceColor, isCompact);
                    });
                    return;
                }

                // Exact 1:1 millimeter-positioned 2D canvas rendering matching FreeformCanvas.tsx
                page.Margin(0);
                page.Content().Layers(layers =>
                {
                    layers.PrimaryLayer().Width(widthMm, Unit.Millimetre).Height(heightMm, Unit.Millimetre);

                    foreach (var el in elements.OrderBy(e => e.ZIndex))
                    {
                        var x = Math.Clamp((float)el.XMm, 0f, Math.Max(0f, widthMm - 1f));
                        var y = Math.Clamp((float)el.YMm, 0f, Math.Max(0f, heightMm - 1f));
                        var w = Math.Clamp((float)el.WidthMm, 1f, Math.Max(1f, widthMm - x));
                        var h = Math.Clamp((float)el.HeightMm, 1f, Math.Max(1f, heightMm - y));

                        var layerBox = layers.Layer()
                            .PaddingLeft(x, Unit.Millimetre)
                            .PaddingTop(y, Unit.Millimetre)
                            .Width(w, Unit.Millimetre);

                        layerBox = TextFlowTypes.Contains(el.Type)
                            ? layerBox.MinHeight(h, Unit.Millimetre)
                            : layerBox.Height(h, Unit.Millimetre);

                        layerBox.Element(box =>
                            {
                                var target = Math.Abs(el.RotationDeg) > 0.1f ? box.Rotate(el.RotationDeg) : box;
                                RenderPositionedElement(
                                    target, el, w, h, invoice, owner, customerSnapshot, customFields, customFieldLabels, logoBytes, embeddedImages, primaryColor, accentColor, surfaceColor, isCompact);
                            });
                    }
                });
            });
        });

        return doc.GeneratePdf();
    }

    private static void RenderPositionedElement(
        IContainer box,
        LayoutElement el,
        float wMm,
        float hMm,
        Invoice invoice,
        ApplicationUser owner,
        JsonElement customer,
        Dictionary<string, string> customFields,
        Dictionary<string, string> customFieldLabels,
        byte[]? logoBytes,
        IReadOnlyDictionary<string, byte[]>? embeddedImages,
        string primaryColor,
        string accentColor,
        string surfaceColor,
        bool isCompact)
    {
        var fontColor = GetOptionalHex(el.Style, "fontColor");
        var fontSizePt = GetDecimal(el.Style, "fontSizePt", 0m);
        var fontWeight = GetString(el.Style, "fontWeight", string.Empty);
        var fontStyle = GetString(el.Style, "fontStyle", string.Empty);
        var textDecoration = GetString(el.Style, "textDecoration", string.Empty);
        var textAlign = GetString(el.Style, "textAlign", string.Empty);

        // Vector shapes with optional centered/aligned text overlay!
        if (ShapeTypes.Contains(el.Type))
        {
            var svg = BuildShapeSvg(el, wMm, hMm, primaryColor, accentColor, surfaceColor);
            var shapeText = GetString(el.Props, "text", string.Empty);
            if (string.IsNullOrWhiteSpace(shapeText) || el.Type == "shape_line")
            {
                box.Svg(svg).FitArea();
            }
            else
            {
                var resolved = ResolveTokens(shapeText, invoice, owner, customer, customFields, customFieldLabels);
                box.Layers(shapeLayers =>
                {
                    shapeLayers.PrimaryLayer().Svg(svg).FitArea();
                    var textContainer = shapeLayers.Layer().Padding(2, Unit.Millimetre).AlignMiddle();
                    textContainer = ApplyHorizontalAlign(textContainer, string.IsNullOrEmpty(textAlign) ? "center" : textAlign);
                    textContainer = ApplyTypography(textContainer, fontSizePt > 0 ? fontSizePt : 9.5m, fontColor ?? primaryColor, fontWeight, fontStyle, textDecoration);
                    textContainer.Text(resolved);
                });
            }
            return;
        }

        var bg = GetOptionalHex(el.Style, "backgroundColor");
        var borderColor = GetOptionalHex(el.Style, "borderColor");
        var borderWidth = (float)GetDecimal(el.Style, "borderWidthPt", 0m);
        var paddingMm = (float)GetDecimal(el.Style, "paddingMm", 0m);

        var styled = box;
        if (!string.IsNullOrEmpty(bg))
            styled = styled.Background(bg);
        if (borderWidth > 0f && !string.IsNullOrEmpty(borderColor))
            styled = styled.Border(borderWidth).BorderColor(borderColor);
        if (paddingMm > 0f)
            styled = styled.Padding(paddingMm, Unit.Millimetre);

        styled = ApplyTypography(styled, fontSizePt, fontColor, fontWeight, fontStyle, textDecoration);

        switch (el.Type)
        {
            case "image":
                var imgBytes = ResolveImageBytes(el.Props, embeddedImages);
                if (imgBytes is { Length: > 0 })
                {
                    var fit = GetString(el.Props, "objectFit", "contain");
                    if (string.Equals(fit, "fill", StringComparison.OrdinalIgnoreCase))
                        styled.Image(imgBytes).FitUnproportionally();
                    else
                        styled.Image(imgBytes).FitArea();
                }
                break;

            case "logo":
                if (logoBytes is { Length: > 0 })
                {
                    ApplyHorizontalAlign(styled, textAlign).Image(logoBytes).FitArea();
                }
                else
                {
                    ApplyHorizontalAlign(styled, textAlign)
                        .AlignMiddle()
                        .Text(owner.CompanyName ?? owner.FullName)
                        .Bold()
                        .FontColor(fontColor ?? primaryColor);
                }
                break;

            case "company_info":
                styled.Column(c =>
                {
                    c.Spacing(1.5f);
                    ApplyHorizontalAlign(c.Item(), textAlign).Text(owner.CompanyName ?? owner.FullName).Bold().FontSize(fontSizePt > 0 ? (float)fontSizePt + 2f : (isCompact ? 9.5f : 11.5f)).FontColor(fontColor ?? primaryColor);
                    var email = !string.IsNullOrWhiteSpace(owner.CompanyEmail) ? owner.CompanyEmail : owner.Email;
                    if (!string.IsNullOrWhiteSpace(owner.CompanyAddress))
                        ApplyHorizontalAlign(c.Item(), textAlign).Text(owner.CompanyAddress).FontSize(fontSizePt > 0 ? (float)fontSizePt - 1f : 8f).FontColor("#475569");
                    if (!string.IsNullOrWhiteSpace(owner.CompanyPhone))
                        ApplyHorizontalAlign(c.Item(), textAlign).Text(owner.CompanyPhone).FontSize(fontSizePt > 0 ? (float)fontSizePt - 1f : 8f).FontColor("#475569");
                    if (!string.IsNullOrWhiteSpace(email))
                        ApplyHorizontalAlign(c.Item(), textAlign).Text(email).FontSize(fontSizePt > 0 ? (float)fontSizePt - 1f : 8f).FontColor("#64748B");
                    if (!string.IsNullOrWhiteSpace(owner.CompanyTaxId))
                        ApplyHorizontalAlign(c.Item(), textAlign).Text($"Tax ID: {owner.CompanyTaxId}").FontSize(7.5f).FontColor("#64748B");
                });
                break;

            case "invoice_meta":
                var heading = GetString(el.Props, "title", "INVOICE");
                var metaAlign = string.IsNullOrEmpty(textAlign) ? "right" : textAlign;
                styled.Column(c =>
                {
                    c.Spacing(1.5f);
                    ApplyHorizontalAlign(c.Item(), metaAlign).Text(heading).Bold().FontSize(isCompact ? 11f : 14f).FontColor(fontColor ?? accentColor);
                    ApplyHorizontalAlign(c.Item(), metaAlign).Text(invoice.InvoiceNumber).SemiBold().FontColor(primaryColor);
                    ApplyHorizontalAlign(c.Item(), metaAlign).Text($"Issued: {invoice.IssueDate:yyyy-MM-dd} • Due: {invoice.DueDate:yyyy-MM-dd}").FontSize(8f).FontColor("#475569");
                    ApplyHorizontalAlign(c.Item(), metaAlign).Text($"Status: {invoice.Status}").FontSize(8f).SemiBold().FontColor(accentColor);
                });
                break;

            case "customer_info":
                var billToHeading = GetString(el.Props, "heading", "Bill To");
                var custContainer = string.IsNullOrEmpty(bg) ? styled.Background(surfaceColor) : styled;
                if (borderWidth <= 0f)
                    custContainer = custContainer.Border(0.75f).BorderColor(borderColor ?? "#BFDBFE");
                if (paddingMm <= 0f)
                    custContainer = custContainer.Padding(2.5f, Unit.Millimetre);

                custContainer.Column(c =>
                {
                    c.Spacing(1.5f);
                    ApplyHorizontalAlign(c.Item(), textAlign).Text(billToHeading.ToUpperInvariant()).Bold().FontSize(7.5f).FontColor(accentColor);
                    ApplyHorizontalAlign(c.Item(), textAlign).Text($"{GetString(customer, "fullName", "Customer")} ({GetString(customer, "customerCode", "")})").Bold().FontColor(fontColor ?? primaryColor);
                    var cEmail = GetString(customer, "email", string.Empty);
                    if (!string.IsNullOrWhiteSpace(cEmail)) ApplyHorizontalAlign(c.Item(), textAlign).Text(cEmail).FontSize(8f).FontColor("#475569");
                    var cPhone = GetString(customer, "phoneNumber", string.Empty);
                    if (!string.IsNullOrWhiteSpace(cPhone)) ApplyHorizontalAlign(c.Item(), textAlign).Text(cPhone).FontSize(8f).FontColor("#475569");
                    var cAddr = GetString(customer, "address", string.Empty);
                    if (!string.IsNullOrWhiteSpace(cAddr)) ApplyHorizontalAlign(c.Item(), textAlign).Text(cAddr).FontSize(8f).FontColor("#475569");
                });
                break;

            case "line_items_table":
                var headerBg = SanitizeHex(GetString(el.Style, "headerBgColor", primaryColor), primaryColor);
                var headerText = SanitizeHex(GetString(el.Style, "headerTextColor", "#FFFFFF"), "#FFFFFF");
                var zebraBg = SanitizeHex(GetString(el.Style, "zebraBgColor", surfaceColor), surfaceColor);
                var tableBorderColor = borderColor ?? "#DBEAFE";
                RenderCustomizableLineItemsTable(styled, el.Props, invoice, headerBg, headerText, zebraBg, tableBorderColor, isCompact);
                break;

            case "custom_table":
                var ctHeaderBg = SanitizeHex(GetString(el.Style, "headerBgColor", primaryColor), primaryColor);
                var ctHeaderText = SanitizeHex(GetString(el.Style, "headerTextColor", "#FFFFFF"), "#FFFFFF");
                var ctZebraBg = SanitizeHex(GetString(el.Style, "zebraBgColor", surfaceColor), surfaceColor);
                var ctBorder = borderColor ?? "#BFDBFE";
                RenderCustomTable(styled, el.Props, invoice, owner, customer, customFields, ctHeaderBg, ctHeaderText, ctZebraBg, ctBorder);
                break;

            case "totals_summary":
                var totContainer = string.IsNullOrEmpty(bg) ? styled.Background(surfaceColor) : styled;
                if (borderWidth <= 0f)
                    totContainer = totContainer.Border(0.75f).BorderColor(borderColor ?? "#BFDBFE");
                if (paddingMm <= 0f)
                    totContainer = totContainer.Padding(2.5f, Unit.Millimetre);
                RenderTotalsBlock(totContainer, invoice, fontColor ?? primaryColor, accentColor);
                break;

            case "custom_fields":
                var cfContainer = string.IsNullOrEmpty(bg) ? styled.Background(surfaceColor) : styled;
                if (paddingMm <= 0f) cfContainer = cfContainer.Padding(2f, Unit.Millimetre);
                cfContainer.Column(c =>
                {
                    c.Spacing(1.5f);
                    c.Item().Text("Additional Details").Bold().FontSize(8.5f).FontColor(fontColor ?? primaryColor);
                    foreach (var kv in customFields)
                    {
                        var fieldLabel = customFieldLabels.TryGetValue(kv.Key, out var lbl) && !string.IsNullOrWhiteSpace(lbl)
                            ? lbl
                            : kv.Key;
                        var resolvedValue = ResolveTokens(kv.Value, invoice, owner, customer, customFields, customFieldLabels, resolveCustomValues: false);
                        c.Item().Text($"{fieldLabel}: {resolvedValue}").FontSize(8f);
                    }
                });
                break;

            case "payment_info":
                var payContainer = string.IsNullOrEmpty(bg) ? styled.Background(surfaceColor) : styled;
                if (paddingMm <= 0f) payContainer = payContainer.Padding(2f, Unit.Millimetre);
                var instructions = GetString(el.Props, "text", invoice.Terms ?? "Please include invoice number with your payment.");
                payContainer.Column(c =>
                {
                    c.Spacing(1.5f);
                    c.Item().Text("Payment Information").Bold().FontSize(8.5f).FontColor(fontColor ?? primaryColor);
                    c.Item().Text(ResolveTokens(instructions, invoice, owner, customer, customFields, customFieldLabels)).FontSize(8f);
                });
                break;

            case "notes_terms":
                styled.Column(c =>
                {
                    c.Spacing(2f);
                    if (!string.IsNullOrWhiteSpace(invoice.Notes))
                    {
                        c.Item().Text("Notes").Bold().FontSize(8.5f).FontColor(fontColor ?? primaryColor);
                        c.Item().Text(invoice.Notes).FontSize(8f).FontColor("#475569");
                    }
                    if (!string.IsNullOrWhiteSpace(invoice.Terms))
                    {
                        c.Item().Text("Terms & Conditions").Bold().FontSize(8.5f).FontColor(fontColor ?? primaryColor);
                        c.Item().Text(invoice.Terms).FontSize(8f).FontColor("#64748B");
                    }
                });
                break;

            case "signature":
                var sigLabel = GetString(el.Props, "label", "Authorized Signature");
                styled.AlignBottom().Column(c =>
                {
                    c.Item().LineHorizontal(0.75f).LineColor(fontColor ?? primaryColor);
                    c.Item().PaddingTop(2).AlignCenter().Text(sigLabel).FontSize(7.5f).FontColor("#64748B");
                });
                break;

            case "custom_text":
                var rawText = GetString(el.Props, "text", string.Empty);
                ApplyHorizontalAlign(styled, textAlign).Text(ResolveTokens(rawText, invoice, owner, customer, customFields, customFieldLabels));
                break;

            case "dynamic_field":
                var token = GetString(el.Props, "token", string.Empty);
                var label = GetString(el.Props, "label", string.Empty);
                var resolvedToken = ResolveTokens(token, invoice, owner, customer, customFields, customFieldLabels);
                styled.Column(c =>
                {
                    if (!string.IsNullOrWhiteSpace(label))
                        ApplyHorizontalAlign(c.Item(), textAlign).Text(label.ToUpperInvariant()).FontSize(7f).Bold().FontColor("#64748B");
                    ApplyHorizontalAlign(c.Item(), textAlign).Text(resolvedToken).SemiBold().FontColor(fontColor ?? primaryColor);
                });
                break;

            case "divider":
                var divColor = borderColor ?? fontColor ?? "#93C5FD";
                var divThickness = borderWidth > 0f ? borderWidth : 1f;
                styled.AlignMiddle().LineHorizontal(divThickness).LineColor(divColor);
                break;
        }
    }

    private static IContainer ApplyTypography(
        IContainer c,
        decimal fontSizePt,
        string? fontColor,
        string fontWeight,
        string fontStyle,
        string textDecoration)
    {
        if (fontSizePt > 0m) c = c.DefaultTextStyle(t => t.FontSize((float)fontSizePt));
        if (!string.IsNullOrEmpty(fontColor)) c = c.DefaultTextStyle(t => t.FontColor(fontColor));
        if (string.Equals(fontWeight, "bold", StringComparison.OrdinalIgnoreCase)) c = c.DefaultTextStyle(t => t.Bold());
        else if (string.Equals(fontWeight, "semibold", StringComparison.OrdinalIgnoreCase)) c = c.DefaultTextStyle(t => t.SemiBold());
        if (string.Equals(fontStyle, "italic", StringComparison.OrdinalIgnoreCase)) c = c.DefaultTextStyle(t => t.Italic());
        if (string.Equals(textDecoration, "underline", StringComparison.OrdinalIgnoreCase)) c = c.DefaultTextStyle(t => t.Underline());
        return c;
    }

    private static byte[]? ResolveImageBytes(JsonElement props, IReadOnlyDictionary<string, byte[]>? embeddedImages)
    {
        if (props.ValueKind != JsonValueKind.Object) return null;

        var blobPath = GetString(props, "blobPath", string.Empty);
        if (!string.IsNullOrWhiteSpace(blobPath) && embeddedImages is not null && embeddedImages.TryGetValue(blobPath, out var bytes))
            return bytes;

        var dataUrl = GetString(props, "dataUrl", string.Empty);
        if (!string.IsNullOrWhiteSpace(dataUrl) && dataUrl.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
        {
            var commaIdx = dataUrl.IndexOf(',');
            if (commaIdx > 0)
            {
                try { return Convert.FromBase64String(dataUrl[(commaIdx + 1)..]); }
                catch { return null; }
            }
        }
        return null;
    }

    private static string BuildShapeSvg(LayoutElement el, float wMm, float hMm, string primaryColor, string accentColor, string surfaceColor)
    {
        var inv = CultureInfo.InvariantCulture;
        var w = Math.Max(1f, wMm * 4f);
        var h = Math.Max(1f, hMm * 4f);
        var fillRaw = GetString(el.Style, "backgroundColor", string.Empty);
        var fill = string.Equals(fillRaw, "transparent", StringComparison.OrdinalIgnoreCase)
            ? "none"
            : SanitizeHex(string.IsNullOrEmpty(fillRaw) ? surfaceColor : fillRaw, surfaceColor);
        var strokeRaw = GetString(el.Style, "borderColor", string.Empty);
        var stroke = string.Equals(strokeRaw, "transparent", StringComparison.OrdinalIgnoreCase)
            ? "none"
            : SanitizeHex(string.IsNullOrEmpty(strokeRaw) ? accentColor : strokeRaw, accentColor);
        var strokeWidth = (float)GetDecimal(el.Style, "borderWidthPt", el.Type == "shape_line" ? 1.5m : 1m) * 1.4f;
        var borderStyle = GetString(el.Style, "borderStyle", "solid");
        var dashAttr = borderStyle == "dashed" ? """ stroke-dasharray="8,5" """ : borderStyle == "dotted" ? """ stroke-dasharray="2,4" """ : " ";
        var opacity = Math.Clamp((float)GetDecimal(el.Style, "opacity", 100m) / 100f, 0.05f, 1f);
        var radius = (float)GetDecimal(el.Style, "borderRadiusMm", 0m) * 4f;
        var pad = Math.Max(1f, strokeWidth);

        string body = el.Type switch
        {
            "shape_circle" => string.Format(
                inv,
                """<ellipse cx="{0:F2}" cy="{1:F2}" rx="{2:F2}" ry="{3:F2}" fill="{4}" stroke="{5}" stroke-width="{6:F2}"{7}opacity="{8:F2}" />""",
                w / 2f, h / 2f, Math.Max(1f, w / 2f - pad), Math.Max(1f, h / 2f - pad), fill, stroke, strokeWidth, dashAttr, opacity),

            "shape_badge_pill" => string.Format(
                inv,
                """<rect x="{0:F2}" y="{0:F2}" width="{1:F2}" height="{2:F2}" rx="{3:F2}" ry="{3:F2}" fill="{4}" stroke="{5}" stroke-width="{6:F2}"{7}opacity="{8:F2}" />""",
                pad / 2f, Math.Max(1f, w - pad), Math.Max(1f, h - pad), Math.Min(w, h) / 2f, fill, stroke, strokeWidth, dashAttr, opacity),

            "shape_triangle" => BuildPolygon(w, h, [(0.5f, 0.03f), (0.97f, 0.97f), (0.03f, 0.97f)], fill, stroke, strokeWidth, dashAttr, opacity),
            "shape_diamond" => BuildPolygon(w, h, [(0.5f, 0.03f), (0.97f, 0.5f), (0.5f, 0.97f), (0.03f, 0.5f)], fill, stroke, strokeWidth, dashAttr, opacity),
            "shape_pentagon" => BuildPolygon(w, h, [(0.5f, 0.03f), (0.97f, 0.38f), (0.79f, 0.97f), (0.21f, 0.97f), (0.03f, 0.38f)], fill, stroke, strokeWidth, dashAttr, opacity),
            "shape_hexagon" => BuildPolygon(w, h, [(0.25f, 0.03f), (0.75f, 0.03f), (0.97f, 0.5f), (0.75f, 0.97f), (0.25f, 0.97f), (0.03f, 0.5f)], fill, stroke, strokeWidth, dashAttr, opacity),
            "shape_star" => BuildPolygon(w, h, [
                (0.5f, 0.03f), (0.62f, 0.36f), (0.97f, 0.36f), (0.69f, 0.58f), (0.79f, 0.95f),
                (0.5f, 0.72f), (0.21f, 0.95f), (0.31f, 0.58f), (0.03f, 0.36f), (0.38f, 0.36f)
            ], fill, stroke, strokeWidth, dashAttr, opacity),
            "shape_parallelogram" => BuildPolygon(w, h, [(0.16f, 0.04f), (0.97f, 0.04f), (0.84f, 0.96f), (0.03f, 0.96f)], fill, stroke, strokeWidth, dashAttr, opacity),
            "shape_arrow_right" => BuildPolygon(w, h, [
                (0.03f, 0.25f), (0.65f, 0.25f), (0.65f, 0.04f), (0.97f, 0.5f),
                (0.65f, 0.96f), (0.65f, 0.75f), (0.03f, 0.75f)
            ], fill, stroke, strokeWidth, dashAttr, opacity),
            "shape_callout" => BuildPolygon(w, h, [
                (0.03f, 0.04f), (0.97f, 0.04f), (0.97f, 0.78f), (0.34f, 0.78f),
                (0.18f, 0.96f), (0.20f, 0.78f), (0.03f, 0.78f)
            ], fill, stroke, strokeWidth, dashAttr, opacity),

            "shape_line" => BuildLineElement(el, w, h, primaryColor, strokeWidth, opacity),

            _ => string.Format(
                inv,
                """<rect x="{0:F2}" y="{0:F2}" width="{1:F2}" height="{2:F2}" rx="{3:F2}" ry="{3:F2}" fill="{4}" stroke="{5}" stroke-width="{6:F2}"{7}opacity="{8:F2}" />""",
                pad / 2f, Math.Max(1f, w - pad), Math.Max(1f, h - pad), radius, fill, stroke, strokeWidth, dashAttr, opacity)
        };

        return string.Format(
            inv,
            """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {0:F2} {1:F2}" width="{0:F2}" height="{1:F2}">{2}</svg>""",
            w, h, body);
    }

    private static string BuildPolygon(float w, float h, (float X, float Y)[] pts, string fill, string stroke, float strokeWidth, string dashAttr, float opacity)
    {
        var inv = CultureInfo.InvariantCulture;
        var ptStr = string.Join(" ", pts.Select(p => string.Format(inv, "{0:F2},{1:F2}", p.X * w, p.Y * h)));
        return string.Format(
            inv,
            """<polygon points="{0}" fill="{1}" stroke="{2}" stroke-width="{3:F2}"{4}opacity="{5:F2}" />""",
            ptStr, fill, stroke, strokeWidth, dashAttr, opacity);
    }

    private static string BuildLineElement(LayoutElement el, float w, float h, string primaryColor, float strokeWidth, float opacity)
    {
        var inv = CultureInfo.InvariantCulture;
        var isVertical = string.Equals(GetString(el.Props, "orientation", "horizontal"), "vertical", StringComparison.OrdinalIgnoreCase);
        var isDashed = string.Equals(GetString(el.Props, "lineStyle", "solid"), "dashed", StringComparison.OrdinalIgnoreCase);
        var dashAttr = isDashed ? """ stroke-dasharray="6,4" """ : " ";
        var lineStroke = SanitizeHex(GetString(el.Style, "borderColor", primaryColor), primaryColor);
        return isVertical
            ? string.Format(inv, """<line x1="{0:F2}" y1="0" x2="{0:F2}" y2="{1:F2}" stroke="{2}" stroke-width="{3:F2}"{4}opacity="{5:F2}" />""", w / 2f, h, lineStroke, strokeWidth, dashAttr, opacity)
            : string.Format(inv, """<line x1="0" y1="{0:F2}" x2="{1:F2}" y2="{0:F2}" stroke="{2}" stroke-width="{3:F2}"{4}opacity="{5:F2}" />""", h / 2f, w, lineStroke, strokeWidth, dashAttr, opacity);
    }

    private sealed record TableColSpec(string Key, string Label, float Weight, string Align);

    private static void RenderCustomizableLineItemsTable(
        IContainer container,
        JsonElement props,
        Invoice invoice,
        string headerBg,
        string headerText,
        string zebraBg,
        string borderColor,
        bool isCompact)
    {
        var cols = ParseProductColumns(props, isCompact);
        var layoutVariant = GetString(props, "layoutVariant", "striped");
        var showHeader = !(props.ValueKind == JsonValueKind.Object && props.TryGetProperty("showHeader", out var sh) && sh.ValueKind == JsonValueKind.False);
        var cellPad = layoutVariant == "compact" ? 2.5f : 4f;
        var isGrid = layoutVariant == "grid";
        var isMinimal = layoutVariant == "minimal";
        var isBoxed = layoutVariant == "boxed";

        var target = isBoxed ? container.Border(0.75f).BorderColor(borderColor) : container;

        target.Table(table =>
        {
            table.ColumnsDefinition(def =>
            {
                foreach (var c in cols) def.RelativeColumn(Math.Max(0.5f, c.Weight));
            });

            if (showHeader)
            {
                table.Header(header =>
                {
                    foreach (var c in cols)
                    {
                        IContainer cell = header.Cell();
                        if (isMinimal)
                            cell = cell.BorderBottom(1f).BorderColor(headerBg).Padding(cellPad);
                        else
                            cell = cell.Background(headerBg).Padding(cellPad);

                        if (isGrid) cell = cell.Border(0.5f).BorderColor(borderColor);
                        ApplyHorizontalAlign(cell, c.Align).Text(c.Label).Bold().FontSize(8f).FontColor(isMinimal ? headerBg : headerText);
                    }
                });
            }

            var idx = 0;
            foreach (var item in invoice.Items.OrderBy(i => i.SortOrder))
            {
                var rowNum = idx + 1;
                var rowBg = (layoutVariant == "striped" || isBoxed) && idx % 2 == 1 ? zebraBg : "#FFFFFF";
                idx++;

                foreach (var c in cols)
                {
                    var cell = table.Cell().Background(rowBg).Padding(cellPad);
                    if (isGrid) cell = cell.Border(0.5f).BorderColor(borderColor);
                    else if (isMinimal) cell = cell.BorderBottom(0.5f).BorderColor(borderColor);

                    var val = c.Key switch
                    {
                        "rowNumber" => rowNum.ToString(),
                        "code" => item.ProductCodeSnapshot,
                        "name" => item.ProductNameSnapshot,
                        "description" => item.DescriptionSnapshot ?? "-",
                        "uom" => item.UnitOfMeasurementSnapshot,
                        "qty" => $"{item.Quantity:0.##}",
                        "unitPrice" => CurrencyCatalog.FormatAmount(item.UnitPrice, invoice.Currency),
                        "discount" => item.DiscountAmount > 0 ? $"{item.DiscountAmount:0.##}%" : "-",
                        "taxRate" => $"{item.TaxRate:0.##}%",
                        "total" => CurrencyCatalog.FormatAmount(item.LineTotal, invoice.Currency),
                        _ => string.Empty
                    };

                    var txt = ApplyHorizontalAlign(cell, c.Align).Text(val).FontSize(8f);
                    if (c.Key is "name" or "total") txt.SemiBold();
                }
            }
        });
    }

    private static List<TableColSpec> ParseProductColumns(JsonElement props, bool isCompact)
    {
        var result = new List<TableColSpec>();
        if (props.ValueKind == JsonValueKind.Object &&
            props.TryGetProperty("columnConfigs", out var cfgArr) &&
            cfgArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in cfgArr.EnumerateArray())
            {
                var key = GetString(item, "key", string.Empty);
                if (string.IsNullOrWhiteSpace(key)) continue;
                result.Add(new TableColSpec(
                    key,
                    GetString(item, "label", key),
                    (float)GetDecimal(item, "widthWeight", 1.5m),
                    GetString(item, "align", "left")));
            }
        }

        if (result.Count > 0) return result;

        // Backwards-compatible default columns
        if (isCompact)
        {
            return
            [
                new("name", "Item", 3.0f, "left"),
                new("qty", "Qty", 1.1f, "right"),
                new("total", "Total", 1.8f, "right")
            ];
        }

        return
        [
            new("code", "Code", 1.3f, "left"),
            new("name", "Item", 3.2f, "left"),
            new("qty", "Qty", 1.1f, "right"),
            new("unitPrice", "Price", 1.6f, "right"),
            new("total", "Total", 1.8f, "right")
        ];
    }

    private static void RenderCustomTable(
        IContainer container,
        JsonElement props,
        Invoice invoice,
        ApplicationUser owner,
        JsonElement customer,
        Dictionary<string, string> customFields,
        string headerBg,
        string headerText,
        string zebraBg,
        string borderColor)
    {
        var rows = new List<List<string>>();
        if (props.ValueKind == JsonValueKind.Object && props.TryGetProperty("cells", out var cellsEl) && cellsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var rowEl in cellsEl.EnumerateArray())
            {
                if (rowEl.ValueKind != JsonValueKind.Array) continue;
                rows.Add(rowEl.EnumerateArray().Select(c => c.GetString() ?? string.Empty).ToList());
            }
        }

        if (rows.Count == 0) return;
        var colCount = Math.Max(1, rows.Max(r => r.Count));
        var hasHeader = !(props.ValueKind == JsonValueKind.Object && props.TryGetProperty("hasHeaderRow", out var hr) && hr.ValueKind == JsonValueKind.False);

        container.Table(table =>
        {
            table.ColumnsDefinition(def =>
            {
                for (var c = 0; c < colCount; c++) def.RelativeColumn(1f);
            });

            for (var r = 0; r < rows.Count; r++)
            {
                var isHeader = hasHeader && r == 0;
                var bg = isHeader ? headerBg : (r % 2 == 0 ? zebraBg : "#FFFFFF");
                for (var c = 0; c < colCount; c++)
                {
                    var rawVal = c < rows[r].Count ? rows[r][c] : string.Empty;
                    var resolved = ResolveTokens(rawVal, invoice, owner, customer, customFields);
                    var cell = table.Cell().Background(bg).Border(0.5f).BorderColor(borderColor).Padding(3.5f);
                    var textSpan = cell.Text(resolved).FontSize(8f);
                    if (isHeader) textSpan.Bold().FontColor(headerText);
                }
            }
        });
    }

    private static void RenderTotalsBlock(IContainer container, Invoice invoice, string primaryColor, string accentColor)
    {
        container.Column(c =>
        {
            c.Spacing(2.5f);
            c.Item().Row(r => { r.RelativeItem().Text("Subtotal").FontSize(8.5f); r.AutoItem().Text(CurrencyCatalog.FormatAmount(invoice.Subtotal, invoice.Currency)).FontSize(8.5f); });
            if (invoice.DiscountAmount > 0)
                c.Item().Row(r => { r.RelativeItem().Text("Discount").FontSize(8.5f).FontColor("#E11D48"); r.AutoItem().Text($"-{CurrencyCatalog.FormatAmount(invoice.DiscountAmount, invoice.Currency)}").FontSize(8.5f).FontColor("#E11D48"); });
            c.Item().Row(r => { r.RelativeItem().Text("Tax").FontSize(8.5f); r.AutoItem().Text(CurrencyCatalog.FormatAmount(invoice.TaxAmount, invoice.Currency)).FontSize(8.5f); });
            c.Item().LineHorizontal(0.75f).LineColor(accentColor);
            c.Item().Row(r =>
            {
                r.RelativeItem().Text("Total").Bold().FontSize(9.5f).FontColor(primaryColor);
                r.AutoItem().Text(CurrencyCatalog.FormatAmount(invoice.TotalAmount, invoice.Currency)).Bold().FontSize(9.5f).FontColor(primaryColor);
            });
        });
    }

    private static void RenderDefaultFallback(
        ColumnDescriptor col,
        Invoice invoice,
        ApplicationUser owner,
        JsonElement customer,
        Dictionary<string, string> customFields,
        Dictionary<string, string> customFieldLabels,
        byte[]? logoBytes,
        string primaryColor,
        string accentColor,
        string surfaceColor,
        bool isCompact)
    {
        col.Item().Row(row =>
        {
            row.RelativeItem().Column(left =>
            {
                if (logoBytes is { Length: > 0 })
                    left.Item().Height(36).Image(logoBytes).FitArea();
                left.Item().Text(owner.CompanyName ?? owner.FullName).Bold().FontSize(isCompact ? 11 : 15).FontColor(primaryColor);
                if (!string.IsNullOrWhiteSpace(owner.CompanyAddress))
                    left.Item().Text(owner.CompanyAddress).FontSize(8).FontColor("#475569");
                left.Item().Text(owner.CompanyEmail ?? owner.Email ?? string.Empty).FontSize(isCompact ? 7 : 8.5f).FontColor("#64748B");
            });
            row.RelativeItem().AlignRight().Column(right =>
            {
                right.Item().Text("INVOICE").Bold().FontSize(isCompact ? 12 : 18).FontColor(accentColor);
                right.Item().Text($"# {invoice.InvoiceNumber}").SemiBold().FontColor(primaryColor);
                right.Item().Text($"Issued: {invoice.IssueDate:yyyy-MM-dd}").FontSize(8);
                right.Item().Text($"Due: {invoice.DueDate:yyyy-MM-dd}").FontSize(8);
            });
        });

        col.Item().Background(surfaceColor).Border(0.5f).BorderColor("#BFDBFE").Padding(7).Column(c =>
        {
            c.Item().Text("Bill To").Bold().FontSize(8.5f).FontColor(primaryColor);
            c.Item().Text($"{GetString(customer, "fullName", "Customer")} ({GetString(customer, "customerCode", "")})").SemiBold().FontColor(primaryColor);
        });
        RenderCustomizableLineItemsTable(col.Item(), default, invoice, primaryColor, "#FFFFFF", surfaceColor, "#DBEAFE", isCompact);
        RenderTotalsBlock(col.Item().AlignRight().Width(190).Background(surfaceColor).Border(0.5f).BorderColor("#BFDBFE").Padding(7), invoice, primaryColor, accentColor);

        if (customFields.Count > 0)
        {
            col.Item().Background(surfaceColor).Padding(6).Column(c =>
            {
                c.Item().Text("Additional Details").Bold().FontSize(8.5f).FontColor(primaryColor);
                foreach (var kv in customFields)
                {
                    var fieldLabel = customFieldLabels.TryGetValue(kv.Key, out var lbl) && !string.IsNullOrWhiteSpace(lbl)
                        ? lbl
                        : kv.Key;
                    var resolvedValue = ResolveTokens(kv.Value, invoice, owner, customer, customFields, customFieldLabels, resolveCustomValues: false);
                    c.Item().Text($"{fieldLabel}: {resolvedValue}").FontSize(8);
                }
            });
        }
    }

    private static IContainer ApplyHorizontalAlign(IContainer c, string align) => align.ToLowerInvariant() switch
    {
        "center" => c.AlignCenter(),
        "right" => c.AlignRight(),
        _ => c.AlignLeft()
    };

    private static string ResolveTokens(
        string text,
        Invoice invoice,
        ApplicationUser owner,
        JsonElement customer,
        Dictionary<string, string> customFields,
        Dictionary<string, string>? customFieldLabels = null,
        bool resolveCustomValues = true)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var customerFullName = GetString(customer, "fullName", "");
        var customerCode = GetString(customer, "customerCode", "");
        var customerEmail = GetString(customer, "email", "");
        var customerPhone = GetString(customer, "phoneNumber", "");
        var customerAddress = GetString(customer, "address", "");
        var customerTaxId = GetString(customer, "taxId", "");

        var ownerAddress = owner.CompanyAddress ?? string.Empty;
        var ownerPhone = owner.CompanyPhone ?? string.Empty;
        var ownerEmail = owner.CompanyEmail ?? owner.Email ?? string.Empty;

        var replacements = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["invoice.number"] = invoice.InvoiceNumber,
            ["invoice.issueDate"] = invoice.IssueDate.ToString("yyyy-MM-dd"),
            ["invoice.date"] = invoice.IssueDate.ToString("yyyy-MM-dd"),
            ["invoice.dueDate"] = invoice.DueDate.ToString("yyyy-MM-dd"),
            ["invoice.status"] = invoice.Status.ToString(),
            ["invoice.subtotal"] = CurrencyCatalog.FormatAmount(invoice.Subtotal, invoice.Currency),
            ["invoice.discount"] = CurrencyCatalog.FormatAmount(invoice.DiscountAmount, invoice.Currency),
            ["invoice.tax"] = CurrencyCatalog.FormatAmount(invoice.TaxAmount, invoice.Currency),
            ["invoice.total"] = CurrencyCatalog.FormatAmount(invoice.TotalAmount, invoice.Currency),
            ["company.name"] = owner.CompanyName ?? owner.FullName,
            ["company.address"] = ownerAddress,
            ["company.phone"] = ownerPhone,
            ["company.email"] = ownerEmail,
            ["company.taxId"] = owner.CompanyTaxId ?? string.Empty,
            ["user.name"] = owner.FullName,
            ["user.fullName"] = owner.FullName,
            ["user.address"] = ownerAddress,
            ["user.phone"] = ownerPhone,
            ["user.email"] = ownerEmail,
            ["customer.fullName"] = customerFullName,
            ["customer.name"] = customerFullName,
            ["customer.customerCode"] = customerCode,
            ["customer.code"] = customerCode,
            ["customer.email"] = customerEmail,
            ["customer.phoneNumber"] = customerPhone,
            ["customer.phone"] = customerPhone,
            ["customer.address"] = customerAddress,
            ["customer.taxId"] = customerTaxId
        };

        var otherInfo = TryGetObj(customer, "otherInformation");
        if (otherInfo.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in otherInfo.EnumerateObject())
                replacements[$"customer.other.{prop.Name}"] = prop.Value.GetString() ?? string.Empty;
        }

        if (resolveCustomValues)
        {
            foreach (var kv in customFields)
            {
                var resolvedVal = ResolveTokens(kv.Value, invoice, owner, customer, customFields, customFieldLabels, resolveCustomValues: false);
                replacements[$"custom.{kv.Key}"] = resolvedVal;
                if (customFieldLabels is not null &&
                    customFieldLabels.TryGetValue(kv.Key, out var lbl) &&
                    !string.IsNullOrWhiteSpace(lbl))
                {
                    replacements[$"custom.{lbl.Trim()}"] = resolvedVal;
                }
            }
        }

        return System.Text.RegularExpressions.Regex.Replace(
            text,
            @"\{\{\s*([^{}]+?)\s*\}\}",
            m => replacements.TryGetValue(m.Groups[1].Value.Trim(), out var val) ? val : m.Value);
    }

    private static Dictionary<string, string> ParseCustomFieldLabels(JsonElement templateSnapshot)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var rules = TryGetObj(templateSnapshot, "rules");
        if (rules.ValueKind != JsonValueKind.Object) return map;
        var cfArr = TryGetObj(rules, "customFields");
        if (cfArr.ValueKind != JsonValueKind.Array) return map;

        foreach (var item in cfArr.EnumerateArray())
        {
            var key = GetString(item, "key", string.Empty);
            var label = GetString(item, "label", string.Empty);
            if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(label))
            {
                map[key.Trim()] = label.Trim();
            }
        }
        return map;
    }

    private static bool LayoutReferencesCustomFields(List<LayoutElement> elements)
    {
        foreach (var el in elements)
        {
            if (string.Equals(el.Type, "custom_fields", StringComparison.OrdinalIgnoreCase))
                return true;

            if (el.Props.ValueKind == JsonValueKind.Object)
            {
                var raw = el.Props.GetRawText();
                if (raw.Contains("{{custom.", StringComparison.OrdinalIgnoreCase) ||
                    raw.Contains("{{ custom.", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static string BuildCanvasBackgroundSvg(
        float widthMm,
        float heightMm,
        string startColor,
        string bgType,
        string endColor,
        float angleDeg,
        string? borderColor,
        float borderWidthPt)
    {
        var inv = CultureInfo.InvariantCulture;
        var w = Math.Max(1f, widthMm * 4f);
        var h = Math.Max(1f, heightMm * 4f);
        var rad = angleDeg * Math.PI / 180.0;
        var x2 = 50.0 + 50.0 * Math.Cos(rad);
        var y2 = 50.0 + 50.0 * Math.Sin(rad);
        var x1 = 100.0 - x2;
        var y1 = 100.0 - y2;

        var fillAttr = string.Equals(bgType, "gradient", StringComparison.OrdinalIgnoreCase) ? "url(#bgGrad)" : startColor;
        var strokeAttr = !string.IsNullOrEmpty(borderColor) && borderWidthPt > 0f
            ? string.Format(inv, """ stroke="{0}" stroke-width="{1:F2}" """, borderColor, borderWidthPt * 2f)
            : " ";

        return string.Format(
            inv,
            """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {0:F2} {1:F2}" width="{0:F2}" height="{1:F2}"><defs><linearGradient id="bgGrad" x1="{2:F1}%" y1="{3:F1}%" x2="{4:F1}%" y2="{5:F1}%"><stop offset="0%" stop-color="{6}" /><stop offset="100%" stop-color="{7}" /></linearGradient></defs><rect x="0" y="0" width="{0:F2}" height="{1:F2}" fill="{8}"{9}/></svg>""",
            w, h, x1, y1, x2, y2, startColor, endColor, fillAttr, strokeAttr);
    }

    private sealed record LayoutElement(
        string Type,
        decimal XMm,
        decimal YMm,
        decimal WidthMm,
        decimal HeightMm,
        float RotationDeg,
        int ZIndex,
        JsonElement Style,
        JsonElement Props);

    private static List<LayoutElement> ParseElements(JsonElement layout)
    {
        var list = new List<LayoutElement>();
        if (layout.ValueKind != JsonValueKind.Object) return list;
        if (!layout.TryGetProperty("elements", out var arr) || arr.ValueKind != JsonValueKind.Array) return list;

        var fallbackZ = 1;
        foreach (var item in arr.EnumerateArray())
        {
            if (item.TryGetProperty("visible", out var vis) && vis.ValueKind == JsonValueKind.False)
                continue;

            var type = GetString(item, "type", string.Empty);
            if (string.IsNullOrWhiteSpace(type)) continue;

            list.Add(new LayoutElement(
                type,
                GetDecimal(item, "xMm", 0m),
                GetDecimal(item, "yMm", 0m),
                GetDecimal(item, "widthMm", 100m),
                GetDecimal(item, "heightMm", 20m),
                (float)GetDecimal(item, "rotationDeg", 0m),
                (int)GetDecimal(item, "zIndex", fallbackZ++),
                TryGetObj(item, "style"),
                TryGetObj(item, "props")));
        }

        return list;
    }

    private static string? GetOptionalHex(JsonElement obj, string prop)
    {
        var raw = GetString(obj, prop, string.Empty);
        if (string.IsNullOrWhiteSpace(raw) || string.Equals(raw, "transparent", StringComparison.OrdinalIgnoreCase))
            return null;
        return SanitizeHex(raw, "#172554");
    }

    private static string SanitizeHex(string value, string fallback)
    {
        var v = value.Trim();
        if (v.StartsWith('#') && (v.Length == 4 || v.Length == 7 || v.Length == 9))
        {
            var allHex = true;
            for (var i = 1; i < v.Length; i++)
            {
                var c = v[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                {
                    allHex = false;
                    break;
                }
            }
            if (allHex) return v;
        }
        return fallback;
    }

    private static JsonElement ParseJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            return doc.RootElement.Clone();
        }
        catch
        {
            using var doc = JsonDocument.Parse("{}");
            return doc.RootElement.Clone();
        }
    }

    private static Dictionary<string, string> ParseDict(string json)
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? []; }
        catch { return []; }
    }

    private static JsonElement TryGetObj(JsonElement parent, string propertyName)
    {
        if (parent.ValueKind != JsonValueKind.Object) return default;
        if (parent.TryGetProperty(propertyName, out var child))
            return child;
        foreach (var prop in parent.EnumerateObject())
        {
            if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                return prop.Value;
        }
        return default;
    }

    private static string GetString(JsonElement obj, string prop, string fallback)
    {
        if (obj.ValueKind != JsonValueKind.Object) return fallback;
        if (obj.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.String)
            return val.GetString() ?? fallback;
        foreach (var p in obj.EnumerateObject())
        {
            if (string.Equals(p.Name, prop, StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.String)
                return p.Value.GetString() ?? fallback;
        }
        return fallback;
    }

    private static decimal GetDecimal(JsonElement obj, string prop, decimal fallback)
    {
        if (obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.Number && val.TryGetDecimal(out var dec))
            return dec;
        return fallback;
    }
}
