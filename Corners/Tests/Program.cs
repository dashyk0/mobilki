using Corners.Core;
using Corners.Desktop;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

static void Check(bool condition,string name)
{
    if (!condition) throw new Exception("Ошибка: " + name);
    Console.WriteLine("OK  " + name);
}
var home = Path.Combine(Path.GetTempPath(),"Corners-" + Guid.NewGuid());
Environment.SetEnvironmentVariable("CORNERS_HOME",home);
try
{
    var game = new Match(new(Mode.Local));
    void Play(string from,string to) => game.Play(Cell.Parse(from),Cell.Parse(to));
    Check(game.Board.Pieces(Side.Amber).Count() == 9 && game.Board.Pieces(Side.Mint).Count() == 9, "Расстановка");
    var start = game.Board.LegalMoves(Side.Amber).ToArray();
    Check(start.Length == 12 && start.Count(m => m.From.Distance(m.To) == 2) == 6, "Шаги и прыжки");
    int changes = 0;
    game.Changed += (_,_) => changes++;
    foreach (var code in new[]{"A1A2","C3D4","F6F5","C3C5"})
    {
        bool blocked = false;
        try { Play(code[..2],code[2..]); } catch (InvalidOperationException) { blocked = true; }
        Check(blocked && game.History.Count == 0, "Отклонён ход " + code);
    }
    Play("B2","B4");
    Play("G7","G5");
    Check(changes == 2 && game.Current == Side.Amber,"События и смена хода");
    var route = game.Board.MovesFrom(Cell.Parse("A2")).ToArray();
    Check(!route.Any(m => m.To == Cell.Parse("C2")), "Нет прыжка через свободную клетку");
    var sequence = game.Board.LegalMoves(Side.Amber).First(m => m.Route.Count >= 3);
    game.Play(sequence.From,sequence.To);
    Check(game.Board[sequence.To] == Side.Amber && game.Board.Pieces(Side.Amber).Count() == 9, "Составной прыжок без взятия");
    GameFiles.Save(game,GameFiles.AutoSave);
    var loaded = GameFiles.Load(GameFiles.AutoSave);
    Check(loaded.Snapshot().Moves.SequenceEqual(game.Snapshot().Moves) && loaded.Settings == game.Settings, "Загрузка JSON");
    game.Undo();
    Check(game.History.Count == 2 && game.Board[sequence.From] == Side.Amber, "Отмена");
    foreach (var level in Enum.GetValues<Level>())
    {
        var move = new Strategy(level).Choose(game);
        Check(game.Board.LegalMoves(game.Current).Any(m => m.From == move.From && m.To == move.To), "Компьютер " + level);
    }
    bool invalid = false;
    try { Match.Restore(new(1,new(),["A1H8"])); } catch (InvalidOperationException) { invalid = true; }
    Check(invalid, "Проверка ошибочного сохранения");
    var ai = Startup.Open(["--new","--mode","computer","--move","B2","B4"]);
    Startup.Reply(ai); ai.Undo();
    Check(ai.History.Count == 0 && ai.Current == Side.Amber, "Отмена пары ходов");

    game = new(new(Mode.Local));
    for (int i = 0; i < 2; i++)
    {
        Play("C3","C4"); Play("F6","F5"); Play("C4","C3"); Play("F5","F6");
    }
    Check(game.Draw && game.Finished, "Троекратное повторение");
    game.Undo();
    Check(!game.Finished, "Отмена ничьей");
    var bot = new Strategy(Level.Hard);
    game = new(new(Mode.Local));
    while (!game.Finished && game.History.Count < 180)
    {
        var m = bot.Choose(game);
        game.Play(m.From,m.To);
    }
    Check(game.Winner is { } winner && game.Board.Score(winner) == 9, "Партия до победы, ходов: " + game.History.Count);
    Check(Match.Restore(game.Snapshot()).Winner == game.Winner, "Восстановление победы");

    var old = Path.Combine(home,"legacy.json");
    File.WriteAllText(old,"""{"Version":1,"Settings":{"Mode":"Local","Level":"Normal","Palette":"Night","ShowTargets":true},"Moves":["B2B4"]}""");
    var legacy = GameFiles.Load(old);
    Check(legacy.Board is { Layout: Formation.Classic, Diagonals: false } && legacy.History.Count == 1, "Сохранение версии 1");
    var diagonal = Startup.Open(["--new","--mode","local","--diagonals","on"]);
    bool Can(string from,string to) => diagonal.Board.MovesFrom(Cell.Parse(from)).Any(m => m.To == Cell.Parse(to));
    Check(Can("C3","D4") && Can("B2","D4") && !Can("C3","E5"),"Диагональный шаг и прыжок только через фишку");
    diagonal.Play(Cell.Parse("B2"),Cell.Parse("D4"));
    diagonal.Play(Cell.Parse("G7"),Cell.Parse("G5"));
    var mixed = diagonal.Board.MovesFrom(Cell.Parse("B1")).First(m => m.To == Cell.Parse("D5"));
    Check(mixed.Route.Count >= 3, "Серия прыжков с диагональю");
    foreach (var layout in Enum.GetValues<Formation>())
    foreach (bool diagonals in new[] {false,true})
    {
        int count = layout switch { Formation.Mini => 4, Formation.Triangle => 10, _ => 9 };
        game = Startup.Open(["--new","--mode","local","--layout",layout.ToString(),"--diagonals",diagonals?"on":"off"]);
        var b = game.Board;
        Check(b.Goal == count && b.Diagonals == diagonals && b.Layout == layout &&
            b[Cell.Parse(layout == Formation.Mirror ? "H1" : "A1")] == Side.Amber &&
            Enum.GetValues<Side>().All(s => b.Pieces(s).Count() == count && b.Score(s) == 0 &&
                b[b.Target(s)] == Board.Opponent(s)), b.Rules);
        var first = bot.Choose(game);
        game.Play(first.From,first.To);
        GameFiles.Save(game,GameFiles.AutoSave);
        var reopened = GameFiles.Load(GameFiles.AutoSave);
        Check(reopened.Settings == game.Settings && reopened.Board.Rules == b.Rules &&
            Board.Cells.All(c => reopened.Board[c] == b[c]), "Восстановление · " + b.Rules);
        reopened.Undo();
        Check(Board.Cells.All(c => reopened.Board[c] == b.Home(c)), "Отмена · " + b.Rules);
        while (!game.Finished && game.History.Count < 180)
        {
            var choice = bot.Choose(game);
            game.Play(choice.From,choice.To);
        }
        Check(game.Winner is { } w && game.Board.Score(w) == count, "Победа · " + b.Rules + " · " + game.History.Count);
    }

    AppBuilder.Configure<App>().UseSkia().WithInterFont().UseHeadless(new() { UseHeadlessDrawing = false }).SetupWithoutStarting();
    var window = new MainWindow(["--new","--mode","local"]);
    window.Show();
    Dispatcher.UIThread.RunJobs();
    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    var board = window.GetVisualDescendants().OfType<BoardView>().Single();
    void Tap(string label)
    {
        var c = Cell.Parse(label);
        var point = board.TranslatePoint(new Point(65+70*c.X,65+70*c.Y),window)!.Value;
        window.MouseMove(point);
        window.MouseDown(point,MouseButton.Left);
        window.MouseUp(point,MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }
    Tap("B2"); Tap("B4");
    Check(GameFiles.Load(GameFiles.AutoSave).Snapshot().Moves.Single() == "B2B4", "Ход мышью и автосохранение");
    Tap("G7"); Tap("G5"); Tap("B4");
    Thread.Sleep(220);
    Dispatcher.UIThread.RunJobs();
    if (args.Length > 0) window.CaptureRenderedFrame()!.Save(args[0]);
    window.Close();

    window = new MainWindow(["--new","--mode","local","--layout","triangle","--diagonals","on"]);
    window.Show();
    Dispatcher.UIThread.RunJobs();
    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    board = window.GetVisualDescendants().OfType<BoardView>().Single();
    Tap("B1");
    Dispatcher.UIThread.RunJobs();
    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    if (args.Length > 1) window.CaptureRenderedFrame()!.Save(args[1]);
    Tap("D3");
    var savedRules = GameFiles.Load(GameFiles.AutoSave);
    Check(savedRules.Board.Goal == 10 && savedRules.Snapshot().Moves.Single() == "B1D3",
        "Треугольник и диагональный прыжок мышью");
    window.Close();
}
finally { if (Directory.Exists(home)) Directory.Delete(home,true); }
