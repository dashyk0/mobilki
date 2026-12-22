namespace PhotoGuide.Desktop;

public sealed class Viewer : Window
{
    private readonly Image image = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock caption = Text("",14,White);
    private readonly DispatcherTimer timer = new();
    private readonly Photo[] files;
    private int index, generation;
    private readonly Button toggle;
    private Bitmap? frame;
    public string LastPath => files[index].Path;

    public Viewer(Photo[] photos, int start, int seconds, bool play)
    {
        files = photos;
        index = start;
        Background = B("#0D101A");
        WindowState = WindowState.FullScreen;
        var layout = Layout("*","*,Auto");
        layout.Put(image);
        var bar = layout.Put(Layout("*,Auto,Auto,Auto,Auto","Auto"),0,1);
        bar.Margin = new(24,14);
        bar.ColumnSpacing = 10;
        bar.Put(caption);
        bar.Put(Btn("",() => Step(-1),"left",White),1);
        toggle = bar.Put(Btn("",Toggle,bg: White),2);
        toggle.Width = 120;
        bar.Put(Btn("",() => Step(1),"right",White),3);
        bar.Put(Btn("",Close,"close",White),4);
        Content = layout;
        timer.Interval = TimeSpan.FromSeconds(seconds);
        timer.Tick += (_,_) => Step(1);
        Opened += (_,_) => { Step(0); SetPlay(play); };
        Closed += (_,_) => { generation++; timer.Stop(); frame?.Dispose(); };
        AddHandler(KeyDownEvent, (_,e) =>
        {
            switch (e.Key)
            {
                case Key.Escape: Close(); break;
                case Key.Left: Step(-1); break;
                case Key.Right: Step(1); break;
                case Key.Space: Toggle(); break;
                default: return;
            }
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }
    private void Toggle() => SetPlay(!timer.IsEnabled);
    private void SetPlay(bool play)
    {
        timer.IsEnabled = play;
        toggle.Content = play ? "Пауза" : "Слайд-шоу";
    }

    private async void Step(int delta)
    {
        index = (index + delta + files.Length) % files.Length;
        var current = files[index];
        int request = ++generation;
        caption.Text = $"{index+1} / {files.Length}     {current.Name}     ·     {current.Details}";
        try
        {
            var preview = await Task.Run(() => new ImageReader().Create(current.Path,4096));
            if (request != generation) return;
            using var input = new MemoryStream(preview.Png);
            frame?.Dispose();
            frame = new Bitmap(input);
            image.Source = frame;
        }
        catch (Exception)
        {
            if (request != generation) return;
            image.Source = null;
            caption.Text = "Не удалось открыть " + current.Name;
        }
    }
}
