namespace Corners.Desktop;

public sealed partial class MainWindow : Window
{
    private Match game;
    private BoardView board = null!;
    private readonly Grid host = Layout("*","*");
    private readonly StackPanel summary = Stack(14), history = Stack(9);
    private readonly TextBlock status = Text("",14,Muted);
    private readonly TextBlock number = Text("",13,Muted,true);
    private readonly Button undo, hint;
    private readonly DispatcherTimer thinking = new() { Interval = TimeSpan.FromMilliseconds(675) };
    private readonly TextBlock mode = Text("",14,Muted);

    public MainWindow(string[] args)
    {
        Title = "Уголки";
        Width = 1090; Height = 768; MinWidth = 720; MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        string? warning = null;
        try { game = Startup.Open(args); }
        catch (Exception e) { game = new(); warning = e.Message; }
        var canvas = Layout("620,26,372","64,22,620");
        canvas.Width = 1018; canvas.Height = 706;
        var header = canvas.Put(Layout("Auto,*,Auto,Auto,Auto,Auto","*"));
        Grid.SetColumnSpan(header,3);
        header.ColumnSpacing = 10;
        var logo = header.Put(Layout("17,17","17,17"));
        logo.VerticalAlignment = V.Center;
        logo.RowSpacing = logo.ColumnSpacing = 4;
        for (int i = 0; i < 4; i++)
            logo.Put(new Border { Background = B(i == 1 ? Mint : i == 2 ? Amber : "#394962"),
                CornerRadius = new(5) }, i%2,i/2);
        var brand = header.Put(Stack(1),1);
        brand.Margin = new(6,0,0,0);
        brand.VerticalAlignment = V.Center;
        brand.Children.Add(Text("Уголки",29,White,true));
        brand.Children.Add(mode);
        header.Put(Btn("Правила",Help,"help","F1"),2);
        header.Put(Btn("Загрузить",() => _ = FileDialog(false),"load","Ctrl+O"),3);
        header.Put(Btn("Сохранить",() => _ = FileDialog(true),"save","Ctrl+S"),4);
        header.Put(Btn("Новая партия",() => Configure(true),"plus","Ctrl+N",true),5);
        canvas.Put(host,0,2);
        var right = canvas.Put(Layout("*","Auto,Auto,*,Auto"),2,2);
        right.RowSpacing = 16;
        right.Put(Box(summary,22));
        var actions = right.Put(Layout("*,*","Auto"),0,1);
        actions.ColumnSpacing = 12;
        hint = actions.Put(Btn("Подсказка",() => board.Suggest(),"hint","H"));
        undo = actions.Put(Btn("Отменить ход",Undo,"undo","Ctrl+Z"),1);
        var log = Layout("*","Auto,*");
        log.RowSpacing = 16;
        var logTitle = log.Put(Layout("*,Auto","Auto"));
        logTitle.Put(Text("История ходов",17,White,true));
        logTitle.Put(number,1);
        log.Put(new ScrollViewer { Content = history },0,1);
        right.Put(Box(log),0,2);
        var foot = right.Put(Layout("*,Auto","Auto"),0,3);
        foot.Put(status);
        foot.Put(Btn("",() => Configure(false),"settings","Параметры • Ctrl+P"),1);
        Content = new Viewbox { Child = canvas, Margin = new(25), Stretch = Stretch.Uniform };
        thinking.Tick += (_,_) =>
        {
            thinking.Stop();
            if (!game.ComputerTurn) return;
            Startup.Reply(game);
            board.Animate(game.History[^1].Move);
        };
        Opened += (_,_) =>
        {
            Attach(game);
            if (warning != null) status.Text = "Ошибка: " + warning;
            else if (args.Contains("--hint")) board.Suggest();
            if (args.Contains("--help")) Help();
        };
        Closed += (_,_) => thinking.Stop();
        AddHandler(KeyDownEvent, (_,e) =>
        {
            if (e.Key == Key.F1) Help();
            else if (e.KeyModifiers == KeyModifiers.Control)
            {
                switch (e.Key)
                {
                    case Key.Z: Undo(); break;
                    case Key.S: _ = FileDialog(true); break;
                    case Key.O: _ = FileDialog(false); break;
                    case Key.N: Configure(true); break;
                    case Key.P: Configure(false); break;
                    default: return;
                }
            }
            else if (e.Key == Key.H) board.Suggest();
            else if (!board.Handle(e.Key)) return;
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    private void Undo()
    {
        board.Clear();
        game.Undo();
    }

    private void Attach(Match next)
    {
        thinking.Stop();
        game.Changed -= Updated;
        game = next;
        game.Changed += Updated;
        host.Children.Clear();
        board = host.Put(new BoardView(game));
        board.Message += value => { status.Text = value; ToolTip.SetTip(status,value); };
        board.Played += (from,to) =>
        {
            game.Play(from,to);
            board.Animate(game.History[^1].Move);
        };
        Refresh();
    }
    private void Updated(object? sender, EventArgs args) => Refresh();

    private void Refresh()
    {
        thinking.Stop();
        Background = B(game.Settings.Palette == Palette.Ocean ? "#092B36" : Night);
        mode.Text = game.Board.Rules + "    ·    " + (game.Settings.Mode == Mode.Local ? "Два игрока" : "ПК · " +
            Levels[(int)game.Settings.Level]);
        summary.Children.Clear();
        var turn = Stack(12,true);
        var current = game.Winner ?? game.Current;
        string label = game.Draw ? "Ничья" : game.Winner != null ? "Победа" : "Сейчас ходят";
        var tag = Text(label.ToUpperInvariant(),11,Muted,true);
        tag.LetterSpacing = 1.6;
        summary.Children.Add(tag);
        if (!game.Draw) turn.Children.Add(Dot(Tone(current),21));
        turn.Children.Add(Text(game.Draw ? "Партия окончена" : NameOf(current),27,game.Draw ? White : Tone(current),true));
        summary.Children.Add(turn);
        summary.Children.Add(new Border { Height = 1, Background = B(Stroke), Margin = new(0,2,0,0) });
        foreach (Side side in Enum.GetValues<Side>())
        {
            int score = game.Board.Score(side);
            var row = Layout("Auto,*,Auto","Auto,Auto");
            row.ColumnSpacing = 9; row.RowSpacing = 8;
            row.Put(Dot(Tone(side)));
            row.Put(Text(NameOf(side) + (game.Settings.Mode == Mode.Local ? "" :
                side == Side.Amber ? "   ·   вы" : "   ·   компьютер"),14),1);
            row.Put(Text($"{score} / {game.Board.Goal}",14,Muted,true),2);
            var track = row.Put(Layout(string.Join(",", Enumerable.Repeat("*",game.Board.Goal)),"Auto"),0,1);
            Grid.SetColumnSpan(track,3);
            track.ColumnSpacing = 5;
            for (int i = 0; i < game.Board.Goal; i++) track.Put(new Border { Height = 6, CornerRadius = new(3),
                Background = B(i < score ? Tone(side) : "#36445A") },i);
            summary.Children.Add(row);
        }
        undo.IsEnabled = game.History.Count > 0;
        hint.IsEnabled = !game.Finished && !game.ComputerTurn;
        history.Children.Clear();
        number.Text = game.History.Count.ToString();
        if (game.History.Count == 0)
        {
            var intro = Text("Здесь появятся сделанные ходы.",14,Muted);
            intro.Margin = new(0,26);
            intro.HorizontalAlignment = H.Center;
            history.Children.Add(intro);
        }
        for (int i = game.History.Count - 1; i >= 0; i--)
        {
            var item = game.History[i];
            var row = Layout("36,Auto,*,Auto","Auto");
            row.ColumnSpacing = 10;
            row.Put(Text($"{i+1}.",14,Muted));
            row.Put(Dot(Tone(item.Player),10),1);
            row.Put(Text(NameOf(item.Player),14),2);
            row.Put(Text(item.Move.ToString(),15,White,true),3);
            ToolTip.SetTip(row,string.Join(" → ",item.Move.Route));
            history.Children.Add(row);
        }
        status.Text = game.Finished ? "Партия завершена" : game.ComputerTurn ? "Компьютер выбирает ход…" : "Выберите свою фишку";
        board.InvalidateVisual();
        if (game.ComputerTurn) thinking.Start();
        try { GameFiles.Save(game,GameFiles.AutoSave); }
        catch (Exception ex) { Error(ex.Message); }
    }
    private void Error(string text)
    {
        status.Text = "Ошибка: " + text;
        ToolTip.SetTip(status,text);
    }
}
