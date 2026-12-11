using Avalonia;
using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Threading;
using Avalonia.Interactivity;
using Wallpaper;
using MySql.Data.MySqlClient;
using System.Globalization;

try {
var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "catalog.db");
var repo = Repository.Local(file);
var server = Environment.GetEnvironmentVariable("WALLPAPER_EMPTY_TEST_SERVER");
if (server == "3399")
{
    var settings = new MySqlConnectionStringBuilder
    {
        Server = "127.0.0.1",
        Port = 3399,
        UserID = "root",
        Password = Environment.GetEnvironmentVariable("WALLPAPER_TEST_PASSWORD"),
        CharacterSet = "utf8mb4"
    };
    using var db = new MySqlConnection(settings.ConnectionString);
    db.Open();
    using var check = new MySqlCommand("SELECT COUNT(*) FROM information_schema.schemata WHERE schema_name='nash_decor'", db);
    if (Convert.ToInt32(check.ExecuteScalar()) != 0)
        throw new Exception("База уже существует. Тест остановлен.");
    Repository.Initialize(settings.ConnectionString);
    settings.Database = "nash_decor";
    repo = new Repository(settings.ConnectionString);
}
void Check(bool ok, string label)
{
    if (!ok) throw new Exception(label);
    Console.WriteLine("OK " + label);
}
Check(repo.Load().Count == 20 && repo.Load(1).Single().Cost == 13242.25m, "20 products, cost");
Check(repo.Materials().Count == 20 && repo.Load().Sum(p => p.Materials.Count) == 80, "20 materials, 80 rows");
Check(repo.Rules().Factors[1] == 5.5m && repo.Rules().Types.Single(t => t.Id == 1).Defect == 0.7m, "rates");
decimal[] totals = [13242.25m,13574.92m,9340.38m,4753.2m,11310.23m,10052.88m,3350.68m,2191.2m,14089m,6821.9m,13043.9m,4088.26m,9977.24m,5839.85m,4475.7m,4362.25m,7411.9m,15208.9m,2469.7m,1322.5m];
Check(repo.Load().All(p => p.Cost == totals[p.Id-1]), "all 20 amounts");
Check(Product.CalculateCost([new(1, "a", "u", 0.004m, 1), new(2, "b", "u", 0.001m, 1)]) == 0.01m, "round once");
Check(!Product.TryNumber("-1", 10, out _) && !Product.TryNumber("0.001", 10, out _), "price validation");
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
var w = new MainWindow(file);
w.Show();
T Get<T>(string name) where T : Control => w.FindControl<T>(name)!;
void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
void Press(string label) => Click(w.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.Content as string == label));
void Pump(Func<bool> done)
{
    for (int i = 0; i < 800; i++)
    {
        Dispatcher.UIThread.RunJobs();
        if (done()) return;
        Thread.Sleep(10);
    }
    throw new Exception("Timeout " + w.Title + string.Join(" ",w.OwnedWindows.SelectMany(x => x.GetVisualDescendants().OfType<TextBlock>()).Select(x => x.Text)));
}
void Ready() => Pump(() => Get<Grid>("Page").IsEnabled);
Window Dialog(string title)
{
    Pump(() => w.OwnedWindows.Count > 0);
    var d = w.OwnedWindows.First();
    Check(d.Title == title, d.Title + " " + string.Join(" ", d.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text)));
    return d;
}
void Confirm(string title, bool yes = true)
{
    Dialog(title).Close(yes);
    Dispatcher.UIThread.RunJobs();
}
void Set(string field, string value) => Get<TextBox>(field).Text = value;
void Shot(Window window, string name)
{
    Dispatcher.UIThread.RunJobs();
    window.UpdateLayout();
    window.CaptureRenderedFrame()?.Dispose();
    Dispatcher.UIThread.RunJobs();
    window.CaptureRenderedFrame()!.Save(name + ".png");
}
Ready();
if (server == "3399")
{
    Press("База данных");
    Dispatcher.UIThread.RunJobs();
    w.UpdateLayout();
    Shot(w, "login");
    Set("Port", "3399");
    Set("Password", Environment.GetEnvironmentVariable("WALLPAPER_TEST_PASSWORD"));
    Press("Подключиться");
    Ready();
}
Check(w.OwnedWindows.Count == 0 && Get<Grid>("Catalog").IsVisible, "open catalog");
Shot(w, "catalog");
var first = repo.Load(1).Single();
Set("Search", "1549922");
Dispatcher.UIThread.RunJobs();
Check(Get<ItemsControl>("Cards").ItemCount == 1, "search");
Press("Материалы");
var details = Dialog("Материалы — " + first.Name);
Shot(details, "composition");
details.Close();
Ready();
Set("Search", "");
Dispatcher.UIThread.RunJobs();
using var logo = Avalonia.Platform.AssetLoader.Open(new Uri("avares://Wallpaper/Assets/logo.png"));
using var output = new MemoryStream();
logo.CopyTo(output);
var photo = output.ToArray();
var changed = first with { Photo = photo };
repo.Save(changed);
Check(repo.Load(1).Single().Photo.SequenceEqual(photo), "photo roundtrip");
var bad = first with { Name = "rollback" };
bad.Materials.Add(new(98765, "missing", "x", 1, 1));
try { repo.Save(bad); throw new Exception("FK expected"); }
catch (Microsoft.Data.Sqlite.SqliteException e) when (e.SqliteErrorCode == 19) { }
catch (MySqlException e) when (e.Number == 1452) { }
Check(repo.Load(1).Single().Name == first.Name && repo.Load(1).Single().Cost == 13242.25m, "transaction rollback");
Press("+ Добавить продукцию");
Ready();
Press("Сохранить");
Confirm("Ошибка");
Ready();
Set("Article", "1549922");
Set("ProductName", "Белый мрамор");
Get<ComboBox>("Types").SelectedIndex = 0;
Set("RollWidth", "1,06");
Set("PartnerPrice", "1500.00");
TextBox Amount() => Get<StackPanel>("Amounts").GetVisualDescendants().OfType<TextBox>().First();
Amount().Text = "-1";
Press("Сохранить");
Confirm("Ошибка");
Ready();
Amount().Text = "2,5";
Dispatcher.UIThread.RunJobs();
Check(Get<TextBlock>("Details").Text.Contains("250,00"), "live cost");
Press("Сохранить");
Confirm("Информация");
Ready();
var p = repo.Load().First();
Check(p.Name == "Белый мрамор" && p.Cost == 4250 && p.Width == 1.06m, "add duplicate article");
Click(w.GetVisualDescendants().OfType<Button>().First(b => b.DataContext is Product x && x.Id == p.Id && b.Content is Grid));
Ready();
Check(Amount().Text == "2,5", "prefill");
Amount().Text = "3";
Press("Назад");
Confirm("Предупреждение", false);
Get<ScrollViewer>("EditorScroll").ScrollToEnd();
Shot(w, "editor");
Press("Сохранить");
Confirm("Предупреждение");
Confirm("Информация");
Ready();
Check(Get<ItemsControl>("Cards").ItemsSource.Cast<Product>().First().Cost == 5100, "edit and refresh");
Press("Материалы");
var modal = Dialog("Материалы — Белый мрамор");
Shot(modal, "materials");
modal.Close();
Ready();
Press("Расчёт закупки");
Ready();
Press("Рассчитать");
Confirm("Ошибка");
Check(Get<TextBox>("Factor").Text == "5,5" && Get<TextBox>("Defect").Text == "0,7", "default rates");
Check(Get<TextBox>("CalcStock").Text == "2500", "stock from DB");
Get<ComboBox>("StockItem").SelectedIndex = 1;
Check(Get<TextBox>("CalcStock").Text == "3000", "switch material");
Set("CalcCount", "10");
Set("CalcFirst", "0,77");
Set("CalcSecond", "10");
Set("CalcStock", "5");
Dispatcher.UIThread.RunJobs();
Press("Рассчитать");
Dispatcher.UIThread.RunJobs();
Check(Get<TextBlock>("CalcResult").Text.Contains("422"), "purchase");
Shot(w, "purchase");
repo.SaveRules(1, 5.5m, "Бумага", 0.7m);
Check(repo.Rules().Types.Count == 4 && repo.Load().Count == 21 && repo.Load(1).Single().Photo.SequenceEqual(photo), "preserve rates and photo");
w.Close();
var edited = repo.Load(p.Id).Single();
edited.Materials.Clear();
repo.Save(edited);
Check(repo.Load(p.Id).Single().Cost == 0 && repo.Load(1).Single().Cost == 13242.25m, "remove only selected links");
if (repo.IsLocal)
{
    Check(Repository.Local(file).Load().Count == 21, "local restart");
    Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    File.Delete(file);
    Directory.Delete(Path.GetDirectoryName(file)!);
}
Console.WriteLine("PASS " + (repo.IsLocal ? "SQLite" : "MySQL"));

} catch(Exception ex) { Console.Error.WriteLine(ex); Environment.ExitCode = 1; }

