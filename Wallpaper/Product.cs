using System.Globalization;
using System.Text.RegularExpressions;

namespace Wallpaper;

public record ProductType(int Id, string Name)
{
    public override string ToString() => Name;
}

public record Material(int Id, string Name, string Unit, decimal Quantity, decimal Price,
    int TypeId = 0, decimal Stock = 0, decimal Minimum = 0, decimal Pack = 0)
{
    public string QuantityText => $"{Quantity:0.####} {Unit}";
    public string Label => $"{Name} ({Unit}), {Price:F2} ₽";
    public override string ToString() => Name;
}


public record Product(int Id, string Article, ProductType Type, string Name,
    decimal PartnerPrice, decimal Width)
{
    public List<Material> Materials { get; } = new();
    public byte[]? Photo { get; init; }
    private Avalonia.Media.Imaging.Bitmap? preview;
    public bool HasPhoto => Photo != null || Id is >= 1 and <= 20;
    public Avalonia.Media.IImage? Preview => Photo == null ? Swatches.For(Id) : preview ??= new(new MemoryStream(Photo));
    public decimal Cost => CalculateCost(Materials);
    public string Heading => $"{Type.Name} | {Name}";
    public string ArticleText => $"Артикул   {Article}";
    public string PartnerText => $"Минимальная стоимость для партнёра   {PartnerPrice:N2} ₽";
    public string WidthText => $"Ширина рулона   {Width:F2} м";
    public string CostText => $"{Cost:N2} ₽";

    public static decimal CalculateCost(IEnumerable<Material> materials)
    {
        decimal total = 0;
        foreach (var item in materials)
        {
            if (item.Quantity < 0 || item.Price < 0)
                throw new InvalidDataException("Проверьте цены и расход материалов в базе. Отрицательные значения запрещены.");
            total += item.Quantity * item.Price;
        }
        // Округляем общую сумму один раз, чтобы не терять доли копейки по строкам.
        return Math.Round(total, 2, MidpointRounding.AwayFromZero);
    }

    public static bool TryNumber(string? input, decimal maximum, out decimal value)
    {
        value = 0;
        string text = (input ?? "").Trim().Replace(',', '.');
        return Regex.IsMatch(text, @"^[0-9]+([.][0-9]{1,2})?$")
            && decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)
            && value <= maximum;
    }
}

