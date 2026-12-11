using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Wallpaper;

public sealed class MaterialsWindow : Window
{
    public MaterialsWindow(Product product)
    {
        Title = $"Материалы — {product.Name}";
        Width = 740;
        Height = 660;
        MinWidth = 390;
        MinHeight = 280;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var list = new StackPanel { Margin = new Thickness(24), Spacing = 9 };
        list.Children.Add(new TextBlock
        {
            Text = product.Heading,
            FontSize = 28,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap
        });
        list.Children.Add(new TextBlock { Text = $"Артикул {product.Article}    •    Расход на один рулон" });
        foreach (var item in product.Materials)
        {
            var row = new DockPanel();
            var quantity = new TextBlock { Text = item.QuantityText, Margin = new Thickness(18,0,0,0), FontWeight = FontWeight.SemiBold };
            DockPanel.SetDock(quantity, Dock.Right);
            row.Children.Add(quantity);
            row.Children.Add(new TextBlock
            {
                Text = $"{item.Name}   ·   {item.Price:N2}\u00A0₽/{item.Unit}",
                TextWrapping = TextWrapping.Wrap
            });
            list.Children.Add(new Border
            {
                Background = Brush.Parse("#BBD9B2"),
                Padding = new Thickness(14,7),
                CornerRadius = new CornerRadius(5),
                Child = row
            });
        }
        if (product.Materials.Count == 0)
            list.Children.Add(new TextBlock { Text = "Состав пока не указан." });
        var footer = new DockPanel { Margin = new Thickness(24, 8, 24, 14) };
        var back = new Button { Content = "Назад" };
        back.Classes.Add("primary");
        back.Click += (_, _) => Close();
        DockPanel.SetDock(back, Dock.Right);
        footer.Children.Add(back);
        footer.Children.Add(new TextBlock { Text = $"Итого   {product.CostText}", FontSize = 26 });
        DockPanel.SetDock(footer, Dock.Bottom);
        var page = new DockPanel();
        page.Children.Add(footer);
        page.Children.Add(new ScrollViewer { Content = list });
        Content = page;
    }
}
