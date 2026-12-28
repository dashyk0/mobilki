using Corners.Core;
using GameBoard = Corners.Core.Board;
using Environment = System.Environment;

namespace Corners.Mobile;

[Activity(Label = "Уголки",MainLauncher = true,Exported = true,Theme = "@android:style/Theme.Material.NoActionBar",
    ScreenOrientation = ScreenOrientation.Portrait)]
public sealed class MainActivity : MobileActivity
{
    protected override string Paper => "#101724";
    protected override string Ink => "#F4F7FF";
    protected override string Accent => "#55E4C6";
    protected override string Tile => "#263449";
    private const string Gold = "#FFC35C";
    private Match game = new();
    private Cell? selected;
    private Move? hint;
    private TextView turn = null!, score = null!, message = null!, log = null!;
    private Field field = null!;
    private int revision;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Environment.SetEnvironmentVariable("CORNERS_HOME",Home);
        try { if (File.Exists(GameFiles.AutoSave)) game = GameFiles.Load(GameFiles.AutoSave); }
        catch (Exception e) { Notify(e.Message); }
        var header = Add(Page,Stack(true));
        Add(header,Label("Уголки",27,Ink,true),1);
        Add(header,Btn("Новая партия",NewGame,true));
        Add(header,Btn("•••",Menu),0,8);
        turn = Add(Page,Label("",21,Gold,true),0,14);
        score = Add(Page,Label("",14,"#BDD1E7"),0,5);
        field = Add(Page,new Field(this),1,8);
        message = Add(Page,Label("",15),0,5);
        log = Add(Page,Label("",13,"#B2BFD1"),0,5);
        var controls = Add(Page,Stack(true),0,12);
        Add(controls,Btn("Подсказка",Suggest),1);
        Add(controls,Btn("Отменить",() => { game.Undo(); Update(); }),1,8);
        Add(controls,Btn("Правила",Rules),1,8);
        Update();
    }

    private void Rules() => Explain("Уголки · " + game.Board.Rules,
        $"Переведите все свои фишки ({game.Board.Goal}) в противоположный угол. Нажмите на свою фишку, затем на свободную клетку. Можно шагнуть на одну клетку или прыгнуть через соседнюю фишку любого цвета. Для серии прыжков коснитесь конечной клетки.\n\nШаги и прыжки по диагонали можно включить при создании партии. Третье повторение позиции с той же очередью хода или отсутствие ходов — ничья.");

    private void NewGame()
    {
        var panel = Stack();
        panel.SetPadding(Dp(22),Dp(8),Dp(22),Dp(8));
        Spinner Options(string label,string[] values,int index)
        {
            Add(panel,Label(label,14,Accent,true),0,10);
            var spinner = Add(panel,new Spinner(this),0,4,Dp(48));
            var adapter = new ArrayAdapter<string>(this,global::Android.Resource.Layout.SimpleSpinnerItem,values);
            adapter.SetDropDownViewResource(global::Android.Resource.Layout.SimpleSpinnerDropDownItem);
            spinner.Adapter = adapter;
            spinner.SetSelection(index);
            return spinner;
        }
        var mode = Options("Соперник",["Вдвоём","Компьютер · лёгкий","Компьютер · средний","Компьютер · сложный"],
            game.Settings.Mode == Mode.Local ? 0 : (int)game.Settings.Level+1);
        var layout = Options("Стартовая расстановка",["Классика 3×3 · 9 фишек","Зеркало 3×3 · 9 фишек",
            "Треугольник · 10 фишек","Мини 2×2 · 4 фишки"],(int)game.Board.Layout);
        var diagonal = Add(panel,new CheckBox(this) { Text = "Диагональные шаги и прыжки", Checked = game.Board.Diagonals },0,10);
        Add(panel,Label("Текущая партия будет заменена.",13,Gold),0,6);
        var scroll = new ScrollView(this);
        scroll.AddView(panel);
        new AlertDialog.Builder(this).SetTitle("Новая партия")!.SetView(scroll)!
            .SetNegativeButton("Отмена",(_,_) => {})!.SetPositiveButton("Начать игру",(_,_) =>
            {
                int i = mode.SelectedItemPosition;
                game = new(game.Settings with { Mode = i == 0 ? Mode.Local : Mode.Computer,
                    Level = i == 0 ? game.Settings.Level : (Level)(i-1),
                    Layout = (Formation)layout.SelectedItemPosition, Diagonals = diagonal.Checked });
                Update();
            })!.Show();
    }

    private void Menu() => Choose("Партия",["Сохранить в файл","Загрузить из файла","Сменить палитру",
        "Включить / скрыть варианты хода","История ходов"],i =>
    {
        switch (i)
        {
            case 0: StateFile(true,"Уголки"); break;
            case 1: StateFile(false,"Уголки"); break;
            case 2:
                game.Configure(game.Settings with { Palette = game.Settings.Palette == Palette.Night ? Palette.Ocean : Palette.Night });
                Update(); break;
            case 3: game.Configure(game.Settings with { ShowTargets = !game.Settings.ShowTargets }); Update(); break;
            case 4:
                Explain("История ходов",game.History.Count == 0 ? "Пока нет ходов." :
                    string.Join("\n",game.History.Select((h,n) => $"{n+1}.  {string.Join(" → ",h.Move.Route)}")));
                break;
        }
    });
    protected override void SaveState(string path) => GameFiles.Save(game,path);
    protected override void LoadState(string path) { game = GameFiles.Load(path); Update(); }

    private void Suggest()
    {
        if (game.ComputerTurn || game.Finished) return;
        hint = new Strategy(Level.Hard).Choose(game);
        selected = hint.From;
        message.Text = "Подсказка    " + string.Join(" → ",hint.Route);
        field.Invalidate();
    }

    private void Pick(Cell cell)
    {
        if (game.ComputerTurn || game.Finished || !cell.Valid) return;
        hint = null;
        if (game.Board[cell] == game.Current)
        {
            selected = selected == cell ? null : cell;
            message.Text = selected == null ? "Выберите фишку" : $"Выбрано {cell}   ·   Укажите цель";
        }
        else if (selected is { } from && game.Board.MovesFrom(from).Any(m => m.To == cell))
        {
            game.Play(from,cell);
            Update();
        }
        else message.Text = "Этот ход недоступен";
        field.Invalidate();
    }

    private async void Update()
    {
        int current = ++revision;
        selected = null; hint = null;
        var side = game.Winner ?? game.Current;
        turn.SetTextColor(C(side == Side.Amber ? Gold : Accent));
        turn.Text = game.Draw ? "Ничья" : (game.Finished ? "Победа · " : "Ход · ") +
            (side == Side.Amber ? "Янтарные" : "Мятные");
        score.Text = $"Янтарные   {game.Board.Score(Side.Amber)} / {game.Board.Goal}       Мятные   {game.Board.Score(Side.Mint)} / {game.Board.Goal}";
        message.Text = game.Finished ? "Партия окончена" : game.ComputerTurn ? "Компьютер думает…" : "Выберите свою фишку";
        log.Text = game.Board.Rules + "\n" + (game.Settings.Mode == Mode.Local ? "Два игрока" : "Против компьютера") +
            (game.History.Count > 0 ? $"     ·     {game.History.Count}.  {game.History[^1].Move}" : "");
        field.Invalidate();
        try { SaveState(GameFiles.AutoSave); } catch (Exception e) { Notify(e.Message); }
        if (!game.ComputerTurn) return;
        await Task.Delay(500);
        if (revision != current || IsDestroyed || IsFinishing || !game.ComputerTurn) return;
        Startup.Reply(game);
        Update();
    }

    private sealed class Field(MainActivity owner) : View(owner)
    {
        private float Unit => Math.Min(Width,Height)/8f;
        private float X0 => (Width-8*Unit)/2f;
        private float Y0 => (Height-8*Unit)/2f;
        public override bool OnTouchEvent(MotionEvent? e)
        {
            if (e?.Action == MotionEventActions.Up)
                owner.Pick(new((int)Math.Floor((e.GetX()-X0)/Unit),(int)Math.Floor((e.GetY()-Y0)/Unit)));
            return true;
        }
        protected override void OnDraw(Canvas canvas)
        {
            base.OnDraw(canvas);
            using var brush = new Paint(PaintFlags.AntiAlias);
            var targets = owner.selected.HasValue && owner.game.Settings.ShowTargets
                ? owner.game.Board.MovesFrom(owner.selected.Value).Select(m => m.To).ToHashSet() : [];
            var ocean = owner.game.Settings.Palette == Palette.Ocean;
            float u = Unit;
            foreach (var c in GameBoard.Cells)
            {
                float x = X0+c.X*u, y = Y0+c.Y*u;
                bool light = (c.X+c.Y)%2 == 0;
                brush.Color = C(c == owner.selected || c == owner.hint?.To ? "#76879E" :
                    owner.game.Board.Home(c) switch {
                        Side.Amber => "#604A36", Side.Mint => "#215453",
                        _ => ocean ? light ? "#285663" : "#214C5A" : light ? "#334158" : "#2A374C" });
                canvas.DrawRoundRect(x+2,y+2,x+u-2,y+u-2,u*.11f,u*.11f,brush);
                x += u/2; y += u/2;
                if (owner.game.Board[c] is { } side)
                {
                    brush.Color = C(side == Side.Amber ? "#AB591A" : "#087C71");
                    canvas.DrawCircle(x,y+.045f*u,u*.34f,brush);
                    brush.Color = C(side == Side.Amber ? Gold : owner.Accent);
                    canvas.DrawCircle(x,y-.025f*u,u*.34f,brush);
                    brush.Color = AColor.Argb(100,255,255,255);
                    brush.SetStyle(Paint.Style.Stroke);
                    brush.StrokeWidth = u*.025f;
                    canvas.DrawCircle(x,y-.025f*u,u*.23f,brush);
                    brush.SetStyle(Paint.Style.Fill);
                }
                else if (targets.Contains(c) || owner.hint?.To == c)
                {
                    brush.Color = C(owner.game.Current == Side.Amber ? Gold : owner.Accent);
                    canvas.DrawCircle(x,y,u*.112f,brush);
                }
            }
        }
    }
}
