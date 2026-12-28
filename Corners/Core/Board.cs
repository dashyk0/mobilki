namespace Corners.Core;

public enum Side { Amber, Mint }
public enum Mode { Local, Computer }
public enum Level { Easy, Normal, Hard }
public enum Formation { Classic, Mirror, Triangle, Mini }
public enum Palette { Night, Ocean }

public readonly record struct Cell(int X, int Y)
{
    public bool Valid => X is >= 0 and < 8 && Y is >= 0 and < 8;
    public Cell Add(Cell direction) => new(X + direction.X, Y + direction.Y);
    public int Distance(Cell other) => Math.Abs(other.X - X) + Math.Abs(other.Y - Y);
    public override string ToString() => $"{(char)('A' + X)}{8 - Y}";

    public static Cell Parse(string value)
    {
        if (value.Length == 2)
        {
            var cell = new Cell(char.ToUpperInvariant(value[0]) - 'A', '8' - value[1]);
            if (cell.Valid) return cell;
        }
        throw new FormatException($"Ожидается клетка от A1 до H8, получено «{value}».");
    }
}

public sealed record Move(Cell From, Cell To, IReadOnlyList<Cell> Route)
{
    public override string ToString() => $"{From} → {To}";
}

public sealed class Board
{
    private static readonly Cell[] Straight = [new(1,0), new(0,-1), new(-1,0), new(0,1)];
    private static readonly Cell[] AllDirections = [..Straight, new(1,1), new(1,-1), new(-1,-1), new(-1,1)];
    private readonly Cell[] directions;
    public Formation Layout { get; }
    public bool Diagonals { get; }
    public int Goal { get; }
    public string LayoutName => NameOf(Layout);
    public string Rules => $"{LayoutName} · {(Diagonals ? "с диагоналями" : "без диагоналей")}";
    public static string NameOf(Formation layout) => layout switch
    {
        Formation.Classic => "Классика 3×3",
        Formation.Mirror => "Зеркало 3×3",
        Formation.Triangle => "Треугольник",
        Formation.Mini => "Мини 2×2",
        _ => throw new ArgumentOutOfRangeException(nameof(layout))
    };
    private readonly Side?[,] pieces = new Side?[8,8];
    public Side? this[Cell cell] => pieces[cell.X, cell.Y];
    public static IReadOnlyList<Cell> Cells { get; } = Array.AsReadOnly(
        (from y in Enumerable.Range(0, 8) from x in Enumerable.Range(0, 8) select new Cell(x,y)).ToArray());

    public Cell Target(Side side)
    {
        int x = Layout == Formation.Mirror ? 0 : 7;
        return side == Side.Amber ? new(x,0) : new(7-x,7);
    }

    // Distances from the left and bottom edges of the canonical starting corner.
    private bool InCorner(int x,int y) => Layout switch
    {
        Formation.Mini => x < 2 && y < 2,
        Formation.Triangle => x + y < 4,
        _ => x < 3 && y < 3
    };

    public Side? Home(Cell c)
    {
        if (!c.Valid) return null;
        int x = Layout == Formation.Mirror ? 7-c.X : c.X;
        if (InCorner(x,7-c.Y)) return Side.Amber;
        if (InCorner(7-x,c.Y)) return Side.Mint;
        return null;
    }
    public static Side Opponent(Side side) => side == Side.Amber ? Side.Mint : Side.Amber;
    public int Score(Side side) => Cells.Count(c => this[c] == side && Home(c) == Opponent(side));
    public IEnumerable<Cell> Pieces(Side side) => Cells.Where(c => this[c] == side);
    public IEnumerable<Move> LegalMoves(Side side) => Pieces(side).SelectMany(MovesFrom);

    public Board(Formation layout = Formation.Classic, bool diagonals = false)
    {
        if (!Enum.IsDefined(layout)) throw new ArgumentOutOfRangeException(nameof(layout));
        Layout = layout;
        Diagonals = diagonals;
        directions = diagonals ? AllDirections : Straight;
        Goal = Cells.Count(c => Home(c) == Side.Amber);
        foreach (var c in Cells) pieces[c.X, c.Y] = Home(c);
    }

    internal void Apply(Move move)
    {
        pieces[move.To.X, move.To.Y] = this[move.From];
        pieces[move.From.X, move.From.Y] = null;
    }

    public Board After(Move move)
    {
        var next = new Board(Layout, Diagonals);
        Array.Copy(pieces, next.pieces, pieces.Length);
        next.Apply(move);
        return next;
    }

    // A step ends the turn. Only jumps take part in the breadth-first search.
    public IEnumerable<Move> MovesFrom(Cell start)
    {
        if (!start.Valid || this[start] == null) yield break;
        foreach (var d in directions)
        {
            var dest = start.Add(d);
            if (dest.Valid && this[dest] == null)
                yield return new(start, dest, new[] { start, dest });
        }
        var seen = new HashSet<Cell> { start };
        var pending = new Queue<Cell[]>();
        pending.Enqueue([start]);
        while (pending.TryDequeue(out var path))
        {
            foreach (var d in directions)
            {
                var over = path[^1].Add(d);
                var dest = over.Add(d);
                // The moving piece has vacated its initial square.
                if (!dest.Valid || over == start || this[over] == null ||
                    this[dest] != null || !seen.Add(dest)) continue;
                Cell[] route = [..path, dest];
                pending.Enqueue(route);
                yield return new(start, dest, route);
            }
        }
    }

    internal string Key(Side turn) => turn + string.Concat(Cells.Select(c =>
        this[c] switch { Side.Amber => 'A', Side.Mint => 'M', _ => '.' }));
}
