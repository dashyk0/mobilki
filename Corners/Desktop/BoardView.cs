using System.Globalization;
using System.Diagnostics;

namespace Corners.Desktop;

public sealed class BoardView : Control
{
    private const int MarginSize = 30, Tile = 70;
    public const int Edge = MarginSize * 2 + Tile * 8;
    private readonly Match game;
    private Cell? selected, hovered, keyboard;
    private Move[] choices = [];
    private Move? hint, moving;
    private readonly Stopwatch time = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    public event Action<Cell,Cell>? Played;
    public event Action<string>? Message;

    public BoardView(Match game)
    {
        this.game = game;
        Width = Height = Edge;
        Focusable = true;
        timer.Tick += (_,_) =>
        {
            if (time.ElapsedMilliseconds >= Duration) StopAnimation();
            InvalidateVisual();
        };
        DetachedFromVisualTree += (_,_) => StopAnimation();
        PointerPressed += (_,e) =>
        {
            Focus();
            keyboard = null;
            if (Hit(e.GetPosition(this)) is { } cell) Pick(cell);
        };
        PointerMoved += (_,e) =>
        {
            hovered = Hit(e.GetPosition(this));
            InvalidateVisual();
        };
        PointerExited += (_,_) => { hovered = null; InvalidateVisual(); };
    }

    public void Clear()
    {
        selected = null;
        choices = [];
        hint = null;
        keyboard = null;
        StopAnimation();
        InvalidateVisual();
    }
    private double Duration => moving == null ? 0 : Math.Min(650, (moving.Route.Count - 1) * 180);

    public void Animate(Move move)
    {
        Clear();
        moving = move;
        time.Restart();
        timer.Start();
    }

    private void StopAnimation()
    {
        time.Reset();
        moving = null;
        timer.Stop();
    }

    public void Suggest()
    {
        if (game.Finished || game.ComputerTurn) return;
        hint = new Strategy(Level.Hard).Choose(game);
        selected = hint.From;
        choices = game.Board.MovesFrom(hint.From).ToArray();
        Message?.Invoke("Подсказка    " + string.Join(" → ",hint.Route));
        InvalidateVisual();
    }

    public bool Handle(Key key)
    {
        var c = keyboard ?? selected ?? game.Board.Pieces(game.Current).First();
        var next = key switch
        {
            Key.Left => c.Add(new(-1,0)), Key.Right => c.Add(new(1,0)),
            Key.Up => c.Add(new(0,-1)), Key.Down => c.Add(new(0,1)),
            _ => c
        };
        if (key == Key.Escape) { Clear(); Message?.Invoke("Выберите свою фишку"); }
        else if (key is Key.Enter or Key.Space) Pick(c);
        else if (next != c) keyboard = next.Valid ? next : c;
        else return false;
        InvalidateVisual();
        return true;
    }

    private void Pick(Cell c)
    {
        if (game.Finished || game.ComputerTurn) return;
        hint = null;
        if (c == selected)
        {
            Clear();
            Message?.Invoke("Выберите свою фишку");
        }
        else if (game.Board[c] == game.Current)
        {
            selected = c;
            choices = game.Board.MovesFrom(c).ToArray();
            Message?.Invoke(choices.Length == 0 ? "Эта фишка заблокирована" : $"{c}    ·    Выберите клетку для хода");
        }
        else if (choices.Any(m => m.To == c) && selected is { } from) Played?.Invoke(from, c);
        else Message?.Invoke(selected == null ? "Выберите фишку своего цвета" : "Сюда ходить нельзя");
        InvalidateVisual();
    }

    private static Cell? Hit(Point point)
    {
        var cell = new Cell((int)Math.Floor((point.X - MarginSize) / Tile), (int)Math.Floor((point.Y - MarginSize) / Tile));
        return cell.Valid ? cell : null;
    }
    private static Point Center(Cell cell) => new(MarginSize + (cell.X + 0.5)*Tile, MarginSize + (cell.Y + 0.5)*Tile);

    public override void Render(DrawingContext ctx)
    {
        base.Render(ctx);
        bool ocean = game.Settings.Palette == Palette.Ocean;
        ctx.DrawRectangle(B(ocean ? "#143F4C" : Surface), new Pen(B(ocean ? "#316370" : Stroke)),new Rect(0,0,Edge,Edge),22,22);
        var normal = new[] { B(ocean ? "#285663" : "#334158"), B(ocean ? "#214C5A" : "#2A374C") };
        var amber = new[] { B("#66503C"), B("#594634") };
        var mint = new[] { B("#235655"), B("#1E4B4F") };
        var turn = game.History.LastOrDefault();
        var accent = Tone(game.Current);
        foreach (var cell in Board.Cells)
        {
            var center = Center(cell);
            var squares = game.Board.Home(cell) switch { Side.Amber => amber, Side.Mint => mint, _ => normal };
            var rect = new Rect(center.X - 33.6,center.Y - 33.6,67.2,67.2);
            ctx.DrawRectangle(squares[(cell.X+cell.Y)%2], null,rect,8,8);
            if (turn != null && (cell == turn.Move.From || cell == turn.Move.To))
                ctx.DrawRectangle(B("#2AFFFFFF"),new Pen(B("#75FFFFFF"),1.5),rect,8,8);
            if (hovered == cell) ctx.DrawRectangle(B("#16FFFFFF"),null,rect,8,8);
            if (selected == cell || keyboard == cell)
                ctx.DrawRectangle(null,new Pen(B(keyboard == cell ? White : accent),2.7),rect.Deflate(1.5),8,8);
            if (choices.Any(m => m.To == cell) && (game.Settings.ShowTargets || cell == hint?.To))
            {
                ctx.DrawEllipse(B(accent),null,center,6,6);
                ctx.DrawEllipse(null,new Pen(B(accent),1.6),center,13,13);
            }
            if (game.Board[cell] is { } side && cell != moving?.To) Piece(ctx,center,side);
        }
        if (hint != null)
        {
            for (int i = 1; i < hint.Route.Count; i++)
                ctx.DrawLine(new Pen(B(White),2.8,DashStyle.Dash), Center(hint.Route[i-1]), Center(hint.Route[i]));
            ctx.DrawEllipse(null,new Pen(B(White),2.5),Center(hint.To),23,23);
        }
        if (moving != null)
        {
            var path = moving.Route;
            double t = Math.Clamp(time.Elapsed.TotalMilliseconds / Duration,0,1) * (path.Count-1);
            int i = Math.Min((int)t,path.Count-2);
            double u = (1 - Math.Cos((t-i) * Math.PI)) * 0.5;
            var a = Center(path[i]);
            var b = Center(path[i+1]);
            double lift = (Math.Abs(path[i].X-path[i+1].X) == 2 || Math.Abs(path[i].Y-path[i+1].Y) == 2 ? 14 : 3) * Math.Sin(u * Math.PI);
            Piece(ctx,new Point(a.X+(b.X-a.X)*u,a.Y+(b.Y-a.Y)*u-lift),game.Board[moving.To]!.Value);
        }
        void Label(string s, double x, double y)
        {
            var text = new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface("avares://Avalonia.Fonts.Inter/Assets#Inter"),13,B("#A6B7CD"));
            ctx.DrawText(text,new(x-text.Width/2,y-text.Height/2));
        }
        for (int i = 0; i < 8; i++)
        {
            double mid = MarginSize + (i+0.5)*Tile;
            string rank = (8-i).ToString(), file = ((char)('A'+i)).ToString();
            Label(file,mid,15); Label(file,mid,Edge-15);
            Label(rank,15,mid); Label(rank,Edge-15,mid);
        }
    }

    private static void Piece(DrawingContext ctx, Point c, Side side)
    {
        bool gold = side == Side.Amber;
        string dark = gold ? "#994314" : "#087B72";
        var top = new LinearGradientBrush
        {
            StartPoint = new(0.3,0,RelativeUnit.Relative), EndPoint = new(0.65,1,RelativeUnit.Relative),
            GradientStops = new()
            {
                new GradientStop(Color.Parse(gold ? "#FFE89B" : "#B2FFEB"),0),
                new GradientStop(Color.Parse(gold ? "#FFBD4A" : "#4FE3C7"),0.58),
                new GradientStop(Color.Parse(gold ? "#F49728" : "#25BBA8"),1)
            }
        };
        ctx.DrawEllipse(B("#44060913"), null,new(c.X,c.Y+4),26,25.5);
        ctx.DrawEllipse(B(dark), null,new(c.X,c.Y+2),24,24);
        ctx.DrawEllipse(top, new Pen(B(gold ? "#FFD676" : "#8BFFE1"),1.5),new(c.X,c.Y-1.5),23.5,23.5);
        ctx.DrawEllipse(null,new Pen(B("#5CFFFFFF"),1.6),new(c.X,c.Y-1),16.4,16.4);
        ctx.DrawEllipse(null,new Pen(B(gold ? "#55915710" : "#55407766"),1.6),new(c.X,c.Y-2.3),16.4,16.4);
    }
}
