using Avalonia.Platform.Storage;
using Avalonia.Media.Imaging;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using MySql.Data.MySqlClient;

namespace Wallpaper;

public partial class MainWindow : Window
{
    private Repository repository = null!;
    private int currentId;
    private bool closing;
    private bool asking;
    private string[] original = [];
    private readonly Dictionary<Material, TextBox> amounts = new();
    private Dictionary<int, decimal> coefficients = new();
    private List<MaterialType> kinds = new();
    private byte[]? photo;
    private byte[]? originalPhoto;

    private List<Product> products = [];
    private List<Material> stockItems = [];
    private readonly string? localFile;

    public MainWindow() : this(null) { }

    public MainWindow(string? localFile)
    {
        this.localFile = localFile;
        InitializeComponent();
        Opened += (_, _) => OpenLocal(this, new RoutedEventArgs());
        StockItem.SelectionChanged += (_, _) => FillStock();
        Closing += OnClosing;
        CalcType.SelectionChanged += (_, _) => LoadFactor();
        CalcMaterial.SelectionChanged += (_, _) => LoadKind();
        foreach (var box in new[] { Factor, Defect, KindName, CalcCount, CalcFirst, CalcSecond, CalcStock })
            box.TextChanged += (_, _) => CalcResult.Text = "Нажмите «Рассчитать».";
    }

    private void Navigate(Control target, string title)
    {
        Login.IsVisible = target == Login;
        SwitchDb.IsVisible = target == Catalog;
        Catalog.IsVisible = target == Catalog;
        Editor.IsVisible = target == Editor;
        Calculator.IsVisible = target == Calculator;

        Heading.Text = title;
        Title = title + " — Наш декор";
    }

    private async Task<bool> Message(string title, string text, bool confirm = false)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 470,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Icon = Icon
        };
        var body = new StackPanel { Margin = new Thickness(24), Spacing = 16 };
        string symbol = confirm ? "⚠" : title == "Ошибка" ? "⛔" : "ⓘ";
        body.Children.Add(new TextBlock
        {
            Text = symbol + "  " + title,
            FontSize = 28,
            Foreground = Brush.Parse(confirm ? "#965100" : title == "Ошибка" ? "#A32525" : "#2D6033")
        });
        body.Children.Add(new ScrollViewer { MaxHeight = 350, Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap } });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        if (confirm)
        {
            var cancel = new Button { Content = "Отмена" };
            cancel.Click += (_, _) => dialog.Close(false);
            buttons.Children.Add(cancel);
        }
        var ok = new Button { Content = confirm ? "Продолжить" : "ОК" };
        ok.Click += (_, _) => dialog.Close(true);
        buttons.Children.Add(ok);
        body.Children.Add(buttons);
        dialog.Content = body;
        return await dialog.ShowDialog<bool>(this);
    }

    private async Task Run(Func<Task> action)
    {
        Page.IsEnabled = false;
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            if (!Catalog.IsVisible && !Editor.IsVisible && !Calculator.IsVisible)
                Navigate(Login, "Выбор базы данных");
            string hint = ex is MySqlException db ? db.Number switch
            {
                1045 => "Проверьте имя пользователя и пароль MySQL.",
                1049 => "База не найдена. При первом запуске отметьте создание базы «Наш декор».",
                1146 or 1054 => "Сверьте имена таблиц и полей с Database/setup.sql.",
                1044 or 1142 => "Проверьте права пользователя MySQL на выбранную базу.",
                _ => "Проверьте службу MySQL, адрес, порт и доступ к базе. Затем повторите действие."
            } : "Проверьте данные и повторите действие.";
            await Message("Ошибка", hint + "\n\n" + ex.Message);
        }
        finally
        {
            Page.IsEnabled = true;
        }
    }

    private void ShowLogin(object? sender, RoutedEventArgs e)
    {
        Navigate(Login, "Выбор базы данных");
    }

    private async void OpenLocal(object? sender, RoutedEventArgs e)
    {
        await Run(async () =>
        {
            repository = await Task.Run(() => Repository.Local(localFile));
            Password.Text = "";
            Search.Text = "";
            await Reload();
        });
    }

    private async void Connect(object? sender, RoutedEventArgs e)
    {
        await Run(async () =>
        {
            string database = DatabaseName.Text?.Trim() ?? "";
            if (!ushort.TryParse(Port.Text, out var port) || port == 0 ||
                string.IsNullOrWhiteSpace(Host.Text) || string.IsNullOrWhiteSpace(UserName.Text) || database == "")
            {
                await Message("Ошибка", "Заполните сервер, пользователя и базу. Порт должен быть целым числом от 1 до 65535.");
                return;
            }
            var settings = new MySqlConnectionStringBuilder
            {
                Server = Host.Text.Trim(),
                Port = port,
                UserID = UserName.Text.Trim(),
                Password = Password.Text ?? "",
                CharacterSet = "utf8mb4",
                ConnectionTimeout = 6,
                UseAffectedRows = false
            };
            if (CreateDemo.IsChecked == true)
            {
                if (database != "nash_decor")
                {
                    await Message("Ошибка", "Для создания базы укажите nash_decor или снимите флажок для подключения к своей базе.");
                    return;
                }
                if (!await Message("Предупреждение", "На выбранном сервере будет создана база nash_decor с 20 товарами и 20 материалами. Продолжить?", true))
                    return;
                await Task.Run(() => Repository.Initialize(settings.ConnectionString));
                CreateDemo.IsChecked = false;
            }
            settings.Database = database;
            repository = new Repository(settings.ConnectionString);
            await Task.Run(repository.Rules);
            Search.Text = "";
            await Reload();
            Password.Text = "";
        });
    }

    private async Task Reload()
    {
        products = await Task.Run(() => repository.Load());
        foreach (var product in products)
            _ = product.Cost;
        ApplyFilter();
        Navigate(Catalog, "Каталог продукции");
    }

    private void Filter(object? sender, TextChangedEventArgs e) => ApplyFilter();

    private void ApplyFilter()
    {
        string query = Search.Text?.Trim() ?? "";
        var rows = products.Where(p => p.Heading.Contains(query, StringComparison.CurrentCultureIgnoreCase)
            || p.Article.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        Cards.ItemsSource = rows;
        CountLabel.Text = rows.Count == 0 ? "Ничего не найдено. Проверьте запрос или очистите поиск."
            : $"Показано {rows.Count} из {products.Count}   ·   {(repository.IsLocal ? "Локальная база" : "MySQL")}";
        ListScroll.Offset = default;
    }

    private async void Refresh(object? sender, RoutedEventArgs e) => await Run(Reload);
    private async void Add(object? sender, RoutedEventArgs e) => await Run(() => OpenEditor(0));

    private async void Edit(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Product product })
            await Run(() => OpenEditor(product.Id));
    }

    private async void ShowMaterials(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: Product selected })
            return;
        await Run(async () =>
        {
            var product = await Task.Run(() => repository.Load(selected.Id).SingleOrDefault())
                ?? throw new InvalidOperationException("Продукт удалён. Обновите список.");
            await new MaterialsWindow(product).ShowDialog(this);
        });
    }

    private async Task OpenEditor(int id)
    {
        var types = await Task.Run(repository.Types);
        if (types.Count == 0)
            throw new InvalidOperationException("Добавьте тип продукции в таблицу product_types.");
        Product? product = null;
        if (id != 0)
            product = await Task.Run(() => repository.Load(id).SingleOrDefault())
                ?? throw new InvalidOperationException("Продукт удалён. Обновите список.");
        currentId = id;
        Article.Text = product?.Article ?? "";
        ProductName.Text = product?.Name ?? "";
        Types.ItemsSource = types;
        Types.SelectedItem = types.FirstOrDefault(t => t.Id == product?.Type.Id);
        PartnerPrice.Text = product?.PartnerPrice.ToString("F2") ?? "";
        RollWidth.Text = product?.Width.ToString("F2") ?? "";
        photo = originalPhoto = product?.Photo;
        DisplayPhoto();
        amounts.Clear();
        Amounts.Children.Clear();
        var allMaterials = await Task.Run(repository.Materials);
        foreach (var item in allMaterials.OrderByDescending(m => product?.Materials.Any(x => x.Id == m.Id) == true))
        {
            var existing = product?.Materials.FirstOrDefault(m => m.Id == item.Id);
            var input = new TextBox
            {
                Width = 170,
                Watermark = "Расход",
                Text = existing?.Quantity.ToString("0.####") ?? ""
            };
            var row = new DockPanel();
            DockPanel.SetDock(input, Dock.Right);
            row.Children.Add(input);
            row.Children.Add(new TextBlock
            {
                Text = item.Label,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            });
            Amounts.Children.Add(row);
            amounts.Add(item, input);
            input.TextChanged += (_, _) => UpdateMaterials();
        }
        UpdateMaterials();
        original = Snapshot();
        EditorScroll.Offset = default;
        Navigate(Editor, id == 0 ? "Добавление продукции" : "Редактирование продукции");
    }

    private void DisplayPhoto()
    {
        Sample.Source = photo != null ? new Bitmap(new MemoryStream(photo))
            : Swatches.For(currentId);
        Sample.IsVisible = Sample.Source != null;
    }

    private void ResetPhoto(object? sender, RoutedEventArgs e)
    {
        photo = null;
        DisplayPhoto();
    }

    private async void PickPhoto(object? sender, RoutedEventArgs e)
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Фото обоев",
                FileTypeFilter = [FilePickerFileTypes.ImageAll]
            });
            if (files.Count == 0)
                return;
            await using var stream = await files[0].OpenReadAsync();
            using var image = Bitmap.DecodeToWidth(stream, 420);
            using var buffer = new MemoryStream();
            image.Save(buffer);
            if (buffer.Length > 3000000 || image.PixelSize.Height > 3000)
                throw new InvalidDataException("Слишком вытянутое изображение.");
            photo = buffer.ToArray();
            DisplayPhoto();
        }
        catch (Exception ex)
        {
            await Message("Ошибка", "Выберите доступный файл PNG или JPEG. " + ex.Message);
        }
    }

    private static bool Number(string? text, int digits, out decimal value)
    {
        string input = (text ?? "").Trim().Replace(',', '.');
        value = 0;
        return System.Text.RegularExpressions.Regex.IsMatch(input, @"^[0-9]+([.][0-9]+)?$")
            && (!input.Contains('.') || input.Length - input.IndexOf('.') - 1 <= digits)
            && decimal.TryParse(input, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
    }

    private List<Material> ReadMaterials(out string? error)
    {
        var items = new List<Material>();
        var errors = new List<string>();
        foreach (var (item, box) in amounts)
        {
            if (string.IsNullOrWhiteSpace(box.Text))
                continue;
            if (!Number(box.Text, 4, out decimal quantity) || quantity <= 0 || quantity > 99999999.9999m)
                errors.Add($"{item.Name} — укажите расход от 0,0001 до 99999999,9999 или очистите поле.");
            else
                items.Add(item with { Quantity = quantity });
        }
        error = errors.Count == 0 ? null : string.Join("\n", errors);
        return items;
    }

    private void UpdateMaterials()
    {
        var items = ReadMaterials(out var error);
        Details.Text = error ?? $"Стоимость материалов на рулон   {Product.CalculateCost(items):N2} ₽";
    }

    private string[] Snapshot() => [Article.Text ?? "",
        ProductName.Text ?? "",
        Types.SelectedIndex.ToString(),
        PartnerPrice.Text ?? "",
        RollWidth.Text ?? "",
        ReferenceEquals(photo, originalPhoto).ToString(),
        .. amounts.Values.Select(b => b.Text ?? "")];

    private void LoadFactor()
    {
        Factor.Text = CalcType.SelectedItem is ProductType t && coefficients.TryGetValue(t.Id, out var f)
            ? f.ToString("0.##########") : "";
        DescribeStock();
    }

    private void LoadKind()
    {
        var kind = CalcMaterial.SelectedItem as MaterialType;
        KindName.Text = kind?.Name ?? "";
        KindName.IsReadOnly = kind != null;
        Defect.Text = kind?.Defect.ToString("0.##########") ?? "";
        StockItem.ItemsSource = stockItems.Where(m => m.TypeId == kind?.Id).ToList();
        StockItem.SelectedIndex = StockItem.ItemCount > 0 ? 0 : -1;
        FillStock();
    }

    private void FillStock()
    {
        var item = StockItem.SelectedItem as Material;
        CalcStock.Text = item?.Stock.ToString("0.####") ?? "0";
        DescribeStock();
    }

    private void DescribeStock()
    {
        string info = StockItem.SelectedItem is Material m
            ? $"   ·   В базе {m.Stock:0.####} {m.Unit}   ·   Минимум {m.Minimum:0.####}   ·   Упаковка {m.Pack:0.####}" : "";
        StockNote.Text = $"Коэффициент {Factor.Text}   ·   Брак {Defect.Text} %{info}";
        CalcResult.Text = "Нажмите «Рассчитать».";
    }

    private async Task RefreshRules(string? selectedName)
    {
        (coefficients, kinds) = await Task.Run(repository.Rules);
        CalcMaterial.ItemsSource = new object[] { "Новый тип" }.Concat(kinds).ToArray();
        CalcMaterial.SelectedIndex = kinds.FindIndex(k => string.Equals(k.Name, selectedName, StringComparison.OrdinalIgnoreCase)) + 1;
        LoadKind();
        LoadFactor();
    }

    private async void OpenCalculator(object? sender, RoutedEventArgs e)
    {
        await Run(async () =>
        {
            stockItems = await Task.Run(repository.Materials);
            CalcType.ItemsSource = await Task.Run(repository.Types);
            CalcType.SelectedIndex = 0;
            await RefreshRules(null);
            if (kinds.Count > 0)
                CalcMaterial.SelectedIndex = 1;
            CalcResult.Text = "Введите параметры для расчёта.";
            CalculatorScroll.Offset = default;
            Navigate(Calculator, "Расчёт закупки материала");
        });
    }

    private async void SaveRules(object? sender, RoutedEventArgs e)
    {
        await Run(async () =>
        {
            string name = KindName.Text?.Trim() ?? "";
            if (CalcType.SelectedItem is not ProductType type || name == ""
                || !Number(Factor.Text, 10, out var factor) || factor <= 0 || factor >= 10000000000m
                || !Number(Defect.Text, 10, out var defect) || defect > 100)
            {
                await Message("Ошибка", "Укажите оба типа, коэффициент больше 0 и меньше 10 млрд, брак от 0 до 100 %. Допускается до 10 дробных знаков.");
                return;
            }
            if (!await Message("Предупреждение", $"Сохранить коэффициент {factor} для «{type.Name}» и брак {defect}% для «{name}»? Прежние нормативы с такими названиями будут заменены.", true))
                return;
            await Task.Run(() => repository.SaveRules(type.Id, factor, name, defect));
            await RefreshRules(name);
            await Message("Информация", "Нормативы сохранены. Теперь можно рассчитать закупку.");
        });
    }

    private async void CalculatePurchase(object? sender, RoutedEventArgs e)
    {
        CalcResult.Text = "Результат   −1";
        if (CalcType.SelectedItem is not ProductType type || CalcMaterial.SelectedItem is not MaterialType kind
            || !Number(Factor.Text, 10, out var f) || !coefficients.TryGetValue(type.Id, out var saved) || f != saved
            || !Number(Defect.Text, 10, out var d) || d != kind.Defect)
        {
            await Message("Ошибка", "Выберите оба типа и сохраните нормативы перед расчётом.");
            return;
        }
        if (!int.TryParse(CalcCount.Text, out var count) || !Number(CalcFirst.Text, 10, out var first)
            || !Number(CalcSecond.Text, 10, out var second) || !Number(CalcStock.Text, 10, out var stock))
        {
            await Message("Ошибка", "Введите целое количество и заполните оба параметра и остаток. Допускается до 10 дробных знаков.");
            return;
        }
        var calculator = new MaterialCalculator(coefficients, kinds.ToDictionary(k => k.Id, k => k.Defect));
        int result = calculator.Calculate(type.Id, kind.Id, count, first, second, stock);
        if (result < 0)
        {
            await Message("Ошибка", "Количество и оба параметра должны быть больше нуля. Остаток не может быть отрицательным. Проверьте диапазон результата.");
            return;
        }
        string unit = (StockItem.SelectedItem as Material)?.Unit ?? "ед.";
        CalcResult.Text = $"К закупке   {result} {unit}\nРасчёт: {first} × {second} × {f} × {count} × (1 + {d}/100) − {stock}.";
    }

    private async Task<bool> CanLeave()
    {
        if (!Editor.IsVisible || Snapshot().SequenceEqual(original))
            return true;
        if (asking)
            return false;
        asking = true;
        bool leave = await Message("Предупреждение", "Несохранённые изменения будут потеряны. Выйти без сохранения?", true);
        asking = false;
        return leave;
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (closing)
            return;
        if (!Page.IsEnabled || asking)
        {
            e.Cancel = true;
            return;
        }
        if (!Editor.IsVisible || Snapshot().SequenceEqual(original))
            return;
        e.Cancel = true;
        if (await CanLeave())
        {
            closing = true;
            Close();
        }
    }

    private async void Back(object? sender, RoutedEventArgs e)
    {
        if (await CanLeave())
            Navigate(Catalog, "Каталог продукции");
    }

    private async void Save(object? sender, RoutedEventArgs e)
    {
        await Run(async () =>
        {
            string article = Article.Text?.Trim() ?? "";
            string name = ProductName.Text?.Trim() ?? "";
            var type = Types.SelectedItem as ProductType;
            var errors = new List<string>();
            if (article.Length == 0)
                errors.Add("Введите артикул.");
            if (name.Length == 0)
                errors.Add("Введите наименование продукции.");
            if (type == null)
                errors.Add("Выберите тип продукции из списка.");
            if (!Product.TryNumber(PartnerPrice.Text, 9999999999.99m, out var price))
                errors.Add("Укажите цену от 0 до 9999999999,99 ₽, максимум два знака после запятой.");
            if (!Product.TryNumber(RollWidth.Text, 999999.99m, out var width))
                errors.Add("Укажите ширину от 0 до 999999,99 м, максимум два знака после запятой.");
            var assigned = ReadMaterials(out var issue);
            if (issue != null)
                errors.Add(issue);
            if (errors.Count > 0)
            {
                await Message("Ошибка", string.Join("\n", errors));
                return;
            }
            if (currentId != 0 && !await Message("Предупреждение", "Сохранить изменения? Прежние значения полей будут заменены.", true))
                return;
            var product = new Product(currentId, article, type!, name, price, width) { Photo = photo };
            product.Materials.AddRange(assigned);
            await Task.Run(() => repository.Save(product));
            Navigate(Catalog, "Каталог продукции");
            Search.Text = "";
            Cards.ItemsSource = null;
            CountLabel.Text = "Запись сохранена. Обновите список.";
            await Reload();
            if (currentId == 0)
                ListScroll.Offset = default;
            await Message("Информация", currentId == 0 ? "Продукция добавлена." : "Изменения сохранены.");
        });
    }
}


