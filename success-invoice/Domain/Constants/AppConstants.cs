using SuccessInvoice.Domain.Enums;

namespace SuccessInvoice.Domain.Constants;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string User = "User";
}

public static class PaginationDefaults
{
    public const int DefaultPageNumber = 1;
    public const int DefaultPageSize = 10;
    public static readonly int[] AllowedPageSizes = [10, 25, 50, 100];
}

public static class JobTitleCatalog
{
    public static readonly IReadOnlyList<string> Options =
    [
        "Business Owner / Founder",
        "Finance & Accounting",
        "Operations Manager",
        "Sales & Marketing",
        "Freelancer / Consultant",
        "Project Manager",
        "Administrator",
        "IT / Software Engineer",
        "Procurement / Supply Chain",
        "Other"
    ];
}

public static class PaperSizeCatalog
{
    public static readonly IReadOnlyDictionary<PageSizePreset, (decimal WidthMm, decimal HeightMm, string Label)> Presets =
        new Dictionary<PageSizePreset, (decimal, decimal, string)>
        {
            [PageSizePreset.A4] = (210m, 297m, "A4 (210 × 297 mm)"),
            [PageSizePreset.A5] = (148m, 210m, "A5 (148 × 210 mm)"),
            [PageSizePreset.A6] = (105m, 148m, "A6 (105 × 148 mm)"),
            [PageSizePreset.Letter] = (215.9m, 279.4m, "US Letter (215.9 × 279.4 mm)"),
            [PageSizePreset.HalfLetter] = (139.7m, 215.9m, "Half Letter (139.7 × 215.9 mm)"),
            [PageSizePreset.Thermal80mm] = (80m, 200m, "Thermal Receipt 80mm (80 × 200 mm)"),
            [PageSizePreset.Thermal58mm] = (58m, 200m, "Thermal Receipt 58mm (58 × 200 mm)"),
            [PageSizePreset.Custom] = (210m, 297m, "Custom Dimensions")
        };

    public static (decimal WidthMm, decimal HeightMm) Resolve(
        PageSizePreset preset,
        decimal? customWidthMm,
        decimal? customHeightMm,
        PageOrientation orientation)
    {
        var (w, h) = preset == PageSizePreset.Custom && customWidthMm.HasValue && customHeightMm.HasValue
            ? (customWidthMm.Value, customHeightMm.Value)
            : (Presets[preset].WidthMm, Presets[preset].HeightMm);

        return orientation == PageOrientation.Landscape && w < h ? (h, w) : (w, h);
    }
}

