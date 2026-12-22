using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;

namespace PhotoGuide.Desktop;

public sealed partial class MainWindow : Window
{
    private readonly Catalog catalog = new(new ImageReader());
    private Session state = new();
    private ScanResult result = new([], [], [], 0, 0, 0);
    private readonly TextBox path = new() { CornerRadius = new(8), Height = 38, VerticalContentAlignment = V.Center, BorderBrush = B(Line), Background = B(White) };
    private readonly TextBox search = new() { Watermark = "Поиск по имени", CornerRadius = new(8), Height = 38, VerticalContentAlignment = V.Center, BorderBrush = B(Line), Background = B(White) };
    private readonly ComboBox format = new() { Height = 38, CornerRadius = new(8), BorderBrush = B(Line), Background = B(White), HorizontalAlignment = H.Stretch };
    private readonly ComboBox sort = new() { ItemsSource = new[] { "По имени","По дате","По размеру","По формату" }, Height = 38, CornerRadius = new(8), BorderBrush = B(Line), Background = B(White), HorizontalAlignment = H.Stretch };
    private readonly TextBlock heading = Text("", 27, Ink, true), count = Text("", 13, Muted);
    private readonly TextBlock statistics = Text("", 12, Muted), selection = Text("", 13, Muted);
    private readonly StackPanel folders = Stack(2), listing = Stack(16), actions = Stack(6, true);
    private readonly ScrollViewer scroll = new();
    private readonly Button direction, stars;
    private readonly Dictionary<string, Bitmap> images = [];
    private readonly Dictionary<string, Border> cards = [];
    private Photo[] visible = [];
    private bool updating, busy;
    private int columns;
    private CancellationTokenSource? scanning;
    private FileSystemWatcher? watcher;
    private readonly DispatcherTimer delay = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private Photo? Selected => visible.FirstOrDefault(p => p.Path == state.Selected);

    public MainWindow(string[] args)
    {
        Title = "Фото проводник";
        Width = 1250; Height = 830; MinWidth = 930; MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = B(Paper);

        stars = Nav("Избранное", "star", () => Change(state with { StarsOnly = !state.StarsOnly }));
        direction = Btn("", () => Change(state with { Descending = !state.Descending }), "asc", White, Ink, "Изменить порядок");
        var root = Layout("222,*", "*");
        root.Put(Sidebar());
        var main = root.Put(Layout("*", "Auto,Auto,Auto,*,Auto,Auto"), 1);
        main.Margin = new Thickness(26,22,26,14);
        var address = main.Put(Layout("Auto,*,Auto,Auto", "Auto"));
        address.ColumnSpacing = 8;
        address.Put(Btn("", () => Navigate(".."), "up", White, Ink, "На уровень выше • Alt+↑"));
        address.Put(path,1);
        address.Put(Btn("", () => _ = Refresh(state), "refresh", White, Ink, "Обновить • F5"),2);
        address.Put(Btn("Слайд-шоу", () => View(true), "play", Purple, White, "F6"),3);

        var title = main.Put(Layout("*,Auto","Auto"),0,1);
        title.Margin = new(0,22,0,16);
        title.Put(heading);
        title.Put(count,1);
        var tools = main.Put(Layout("*,161,155,Auto,Auto","Auto"),0,2);
        tools.ColumnSpacing = 10;
        tools.Margin = new(0,0,0,20);
        search.InnerLeftContent = new Border { Child = Icon("search",Muted), Margin = new(12,0,0,0) };
        tools.Put(search);
        tools.Put(format,1);
        tools.Put(sort,2);
        tools.Put(direction,3);
        tools.Put(Btn("Сбросить", () => Change(state with { Search = "", Format = "", StarsOnly = false }), fg: Purple),4);

        main.Put(scroll,0,3);
        scroll.Content = listing;
        scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        scroll.SizeChanged += (_,_) => { if (columns != Columns()) RenderList(); };
        var bottom = main.Put(Layout("*,Auto","Auto"),0,4);
        bottom.Margin = new(0,12,0,6);
        bottom.Put(selection);
        bottom.Put(actions,1);
        actions.Children.Add(Btn("Открыть", () => View(false), "expand", White, Ink, "Enter"));
        actions.Children.Add(Btn("Копировать", () => _ = FileAction(false), "copy", White));
        actions.Children.Add(Btn("", () => _ = FileAction(true), "trash", White, "#B44450", "Удалить • Del"));
        main.Put(statistics,0,5);
        Content = root;

        path.KeyDown += (_,e) => { if (e.Key == Key.Enter) { Navigate(path.Text ?? ""); e.Handled = true; } };
        search.TextChanged += (_,_) =>
        {
            if (!updating && search.Text != state.Search) Change(state with { Search = search.Text ?? "" });
        };
        format.SelectionChanged += (_,_) =>
        {
            if (!updating && format.SelectedIndex >= 0)
                Change(state with { Format = format.SelectedIndex == 0 ? "" : (string)format.SelectedItem! });
        };
        sort.SelectionChanged += (_,_) =>
        {
            if (!updating && sort.SelectedIndex >= 0) Change(state with { Sort = (SortBy)sort.SelectedIndex });
        };
        delay.Tick += (_,_) => { delay.Stop(); _ = Refresh(state); };
        AddHandler(KeyDownEvent, Shortcuts, RoutingStrategies.Tunnel);
        Opened += async (_,_) =>
        {
            try
            {
                var start = Startup.Open(args);
                await Refresh(start);
                int save = Array.IndexOf(args,"--save");
                if (save >= 0) Profile.Save(state, args[save+1]);
                if (args.Contains("--help")) Help();
            }
            catch (Exception ex)
            {
                await Refresh(new());
                Error(ex.Message);
            }
        };
        Closed += (_,_) =>
        {
            scanning?.Cancel();
            watcher?.Dispose();
            delay.Stop();
            DisposeImages();
            if (Directory.Exists(state.Folder)) Persist();
        };
    }

    private static Button Nav(string label, string icon, Action action)
    {
        var button = Btn(label,action,icon, fg: "#404562");
        button.HorizontalAlignment = H.Stretch;
        button.HorizontalContentAlignment = H.Left;
        ToolTip.SetTip(button,label);
        return button;
    }
    private Control Sidebar()
    {
        var panel = Layout("*", "Auto,*,Auto");
        panel.Margin = new(16,23,16,16);
        var top = panel.Put(Stack(4));
        var brand = Stack(10,true);
        brand.Margin = new(5,0,0,24);
        brand.Children.Add(new Border { Background = B(Purple), CornerRadius = new(11), Width = 36, Height = 36, Child = Icon("album",White,24) });
        brand.Children.Add(Text("Фото проводник",16,Ink,true));
        top.Children.Add(brand);
        var choose = Btn("Открыть папку", () => _ = Choose(), "folder", Pale, Purple, "Ctrl+O");
        choose.HorizontalAlignment = H.Stretch;
        top.Children.Add(choose);
        void Section(string title)
        {
            var label = Text(title, 11, Muted,true);
            label.Margin = new(12,23,0,7);
            label.LetterSpacing = 1.2;
            top.Children.Add(label);
        }
        Section("БИБЛИОТЕКА");
        top.Children.Add(Nav("Демонстрация","album",() => Navigate(Profile.Demo)));
        top.Children.Add(stars);
        Section("ВЛОЖЕННЫЕ ПАПКИ");
        panel.Put(new ScrollViewer { Content = folders },0,1);
        var foot = panel.Put(Stack(1),0,2);
        foot.Children.Add(new Border { Height = 1, Background = B(Line), Margin = new(4,12) });
        foot.Children.Add(Nav("Сохранить сеанс","save", () => _ = SessionFile(true)));
        foot.Children.Add(Nav("Загрузить сеанс","load", () => _ = SessionFile(false)));
        foot.Children.Add(Nav("Настройки","adjust",Options));
        foot.Children.Add(Nav("Справка     F1","help",Help));
        return new Border { Child = panel, Background = B(White), BorderBrush = B(Line), BorderThickness = new(0,0,1,0) };
    }

    private void Change(Session next)
    {
        state = next;
        SyncControls();
        RenderList();
        Persist();
    }

    private void SyncControls()
    {
        updating = true;
        path.Text = state.Folder;
        if (search.Text != state.Search) search.Text = state.Search;
        if (format.ItemsSource is not string[] items || !items.Skip(1).SequenceEqual(state.Enabled))
            format.ItemsSource = new[] { "Все форматы" }.Concat(state.Enabled).ToArray();
        format.SelectedIndex = Array.IndexOf(state.Enabled, state.Format) + 1;
        sort.SelectedIndex = (int)state.Sort;
        direction.Content = Icon(state.Descending ? "desc" : "asc");
        stars.Background = state.StarsOnly ? B(Pale) : Brushes.Transparent;
        heading.Text = state.StarsOnly ? "Избранное в папке" : new DirectoryInfo(state.Folder).Name;
        updating = false;
    }

    private void Navigate(string folder)
    {
        try { _ = Refresh(state.Navigate(folder)); }
        catch (Exception e) { Error(e.Message); }
    }

    private async Task Refresh(Session next)
    {
        scanning?.Cancel();
        var source = scanning = new();
        busy = true;
        statistics.Text = "Чтение папки…";
        var original = state;
        try
        {
            var data = await Task.Run(() => catalog.Scan(next, source.Token));
            if (source.IsCancellationRequested) return;
            result = data;
            if (next != original) state = next;
            DisposeImages();
            folders.Children.Clear();
            foreach (var sub in result.Folders)
                folders.Children.Add(Nav(System.IO.Path.GetFileName(sub), "folder", () => Navigate(sub)));
            if (result.Folders.Length == 0) folders.Children.Add(Text("   Нет вложенных папок",12,Muted));
            Watch();
            Change(state);
            statistics.Text = result.Statistics;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!source.IsCancellationRequested)
            {
                if (!Directory.Exists(state.Folder)) state = new();
                SyncControls();
                Error(ex.Message);
            }
        }
        finally { if (scanning == source) busy = false; }
    }

    private void Watch()
    {
        watcher?.Dispose();
        try
        {
            watcher = new FileSystemWatcher(state.Folder)
                { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size };
            void Schedule(object sender, FileSystemEventArgs e)
            {
                if (e.FullPath.StartsWith(Profile.Settings) || e.FullPath.StartsWith(Profile.Database)) return;
                Dispatcher.UIThread.Post(() =>
                {
                    if (sender != watcher || !IsVisible) return;
                    delay.Stop();
                    delay.Start();
                });
            }
            watcher.Changed += Schedule;
            watcher.Created += Schedule;
            watcher.Deleted += Schedule;
            watcher.Renamed += Schedule;
            watcher.EnableRaisingEvents = true;
        }
        catch (IOException) { watcher?.Dispose(); watcher = null; }
    }

    private void Persist()
    {
        try { Profile.Save(state); }
        catch (Exception ex) { Error(ex.Message); }
    }
    private void DisposeImages()
    {
        foreach (var bmp in images.Values) bmp.Dispose();
        images.Clear();
    }
    private void Error(string message) => statistics.Text = "Ошибка: " + message;
}
