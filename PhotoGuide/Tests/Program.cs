using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PhotoGuide.Core;
using PhotoGuide.Desktop;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception("Проверка не пройдена: " + message);
    Console.WriteLine("OK  " + message);
}

var root = Path.Combine(Path.GetTempPath(), "PhotoGuide-tests-" + Guid.NewGuid());
Environment.SetEnvironmentVariable("PHOTOGUIDE_HOME", root);
try
{
    var session = Startup.Open(["--demo"]);
    var catalog = new Catalog(new ImageReader());
    int events = 0;
    catalog.Scanned += (_,_) => events++;
    var first = catalog.Scan(session);
    Check(first.Created == 12 && first.Hits == 0 && first.Warnings.Count == 0, "Создание кэша");
    var second = new Catalog(new NoDecoding()).Scan(session);
    Check(second.Created == 0 && second.Hits == 12, "Кэш доступен другому клиенту без декодирования");
    Check(second.Filter(session with { Format = "PNG", Search = "озер" }).Single().Name == "Озеро.png", "Поиск и фильтр");
    foreach (SortBy sort in Enum.GetValues<SortBy>())
    {
        var asc = first.Filter(session with { Sort = sort });
        Check(asc.Reverse().SequenceEqual(first.Filter(session with { Sort = sort, Descending = true })), "Порядок " + sort);
    }
    var photo = first.Photos[0];
    var star = session.Star(photo.Path) with { StarsOnly = true, Selected = photo.Path };
    var save = Path.Combine(root, "session-test.json");
    Profile.Save(star, save);
    Check(first.Filter(Profile.Load(save)).Single() == photo && Profile.Load(save).Selected == photo.Path, "Избранное и сеанс");
    var empty = session.Navigate("Пустая");
    Check(catalog.Scan(empty) is { Photos.Count: 0, Warnings.Count: 0 }, "Пустая папка");
    var bad = catalog.Scan(session.Navigate("Проверка"));
    Check(bad.Warnings.Count == 2 && bad.Photos.Count == 0, "Повреждённый PNG и TXT");
    bool rejected = false;
    try { session.Navigate("Не существует"); } catch (DirectoryNotFoundException) { rejected = true; }
    Check(rejected, "Неверный путь");
    Catalog.Copy(photo,empty.Folder,false);
    Check(catalog.Scan(empty).Photos.Count == 0, "Отказ от копирования");
    Catalog.Copy(photo,empty.Folder,true);
    var copy = catalog.Scan(empty).Photos.Single();
    File.SetLastWriteTimeUtc(copy.Path,copy.ModifiedUtc.AddSeconds(20));
    Check(catalog.Scan(empty).Created == 1, "Повторное создание после изменения файла");
    Catalog.Delete(copy,false);
    Check(File.Exists(copy.Path), "Отказ от удаления");
    Catalog.Delete(copy,true);
    Check(catalog.Scan(empty).Removed == 1, "Очистка кэша после удаления");
    Check(events >= 7 && catalog.Scan(session with { Size = 160 }).Created == 12, "События и смена размера");
    catalog.Scan(session);
    Profile.Save(session);
    AppBuilder.Configure<App>().UseSkia().WithInterFont()
        .UseHeadless(new() { UseHeadlessDrawing = false }).SetupWithoutStarting();
    var window = new MainWindow([]);
    window.Show();
    string[] Labels() => window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
    for (int i = 0; i < 200 && !Labels().Any(x => x.Contains("Из кэша: 12")); i++)
    {
        Thread.Sleep(20);
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }
    Check(Labels().Contains("Альпы.jpg") && Labels().Any(x => x.Contains("Из кэша: 12")), "GUI открыл кэш из библиотеки");
    if (args.Length > 0) window.CaptureRenderedFrame()!.Save(args[0]);
    window.GetVisualDescendants().OfType<TextBox>().Single(t => t.Watermark == "Поиск по имени").Text = "Верш";
    Dispatcher.UIThread.RunJobs();
    Check(Labels().Contains("Вершина.jpg") && !Labels().Contains("Альпы.jpg"), "Фильтрация в окне");
    window.Close();
    Check(Profile.Load(Profile.Settings).Search == "Верш", "GUI сохранил настройки");
}
finally
{
    if (Directory.Exists(root)) Directory.Delete(root,true);
}

sealed class NoDecoding : IPreviewGenerator
{
    public Preview Create(string path, int size) => throw new InvalidOperationException("Кэш не использован");
}
