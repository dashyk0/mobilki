using System.Text.Json;
using System.Text.Json.Serialization;

namespace Corners.Core;

public sealed record Preferences(Mode Mode = Mode.Computer, Level Level = Level.Normal,
    Palette Palette = Palette.Night, bool ShowTargets = true,
    Formation Layout = Formation.Classic, bool Diagonals = false);

public sealed record SavedMatch(int Version, Preferences Settings, string[] Moves);
public sealed record Turn(Side Player, Move Move);

public sealed class Match
{
    private readonly List<Turn> history = [];
    private readonly Dictionary<string, int> occurrences = [];
    public IReadOnlyList<Turn> History => history.AsReadOnly();
    public Side Current { get; private set; } = Side.Amber;
    public Side? Winner { get; private set; }
    public bool Draw { get; private set; }
    public bool Finished => Winner != null || Draw;
    public Board Board { get; }
    public Preferences Settings { get; private set; }
    public bool ComputerTurn => !Finished && Current == Side.Mint && Settings.Mode == Mode.Computer;
    public event EventHandler? Changed;

    public Match(Preferences? settings = null)
    {
        Settings = settings ?? new();
        Board = new Board(Settings.Layout, Settings.Diagonals);
        occurrences[Board.Key(Current)] = 1;
    }

    public void Configure(Preferences settings)
    {
        if (settings.Layout != Board.Layout || settings.Diagonals != Board.Diagonals)
            throw new InvalidOperationException("Правила и расстановка выбираются для новой партии.");
        Settings = settings;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public int Visits(Board board, Side next) => occurrences.GetValueOrDefault(board.Key(next));

    public void Play(Cell from, Cell to)
    {
        if (Finished) throw new InvalidOperationException("Партия завершена.");
        if (!from.Valid || Board[from] != Current)
            throw new InvalidOperationException("Выберите фишку своего цвета.");
        var move = Board.MovesFrom(from).FirstOrDefault(m => m.To == to)
            ?? throw new InvalidOperationException("Такой ход невозможен.");
        history.Add(new(Current, move));
        Board.Apply(move);
        if (Board.Score(Current) == Board.Goal) Winner = Current;
        Current = Board.Opponent(Current);
        var key = Board.Key(Current);
        occurrences[key] = occurrences.GetValueOrDefault(key) + 1;
        Draw = Winner == null && (occurrences[key] >= 3 || !Board.LegalMoves(Current).Any());
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Undo()
    {
        if (history.Count == 0) return;
        do
        {
            occurrences[Board.Key(Current)]--;
            var last = history[^1];
            Board.Apply(new(last.Move.To, last.Move.From, []));
            history.RemoveAt(history.Count - 1);
            Current = last.Player;
        } while (Settings.Mode == Mode.Computer && Current == Side.Mint && history.Count > 0);
        Winner = null;
        Draw = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public SavedMatch Snapshot() => new(2, Settings,
        history.Select(h => $"{h.Move.From}{h.Move.To}").ToArray());

    public static Match Restore(SavedMatch saved)
    {
        if (saved is not { Version: 1 or 2, Settings: not null, Moves: not null }
            || !Enum.IsDefined(saved.Settings.Layout)
            || (saved.Version == 1 && (saved.Settings.Layout != Formation.Classic || saved.Settings.Diagonals))
            || !Enum.IsDefined(saved.Settings.Mode) || !Enum.IsDefined(saved.Settings.Palette)
            || !Enum.IsDefined(saved.Settings.Level))
            throw new InvalidDataException("Неизвестный формат партии.");
        var match = new Match(saved.Settings);
        foreach (string code in saved.Moves)
        {
            if (code is not { Length: 4 }) throw new InvalidDataException("Запись хода повреждена.");
            match.Play(Cell.Parse(code[..2]), Cell.Parse(code[2..]));
        }
        return match;
    }
}

public static class GameFiles
{
    public static string AutoSave => Path.Combine(Environment.GetEnvironmentVariable("CORNERS_HOME")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Corners"), "last.json");
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true, Converters = { new JsonStringEnumConverter() }
    };

    public static Match Load(string file)
    {
        var saved = JsonSerializer.Deserialize<SavedMatch>(File.ReadAllText(file), Options);
        return Match.Restore(saved ?? throw new InvalidDataException("Пустая партия."));
    }
    public static void Save(Match match, string file)
    {
        file = Path.GetFullPath(file);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = file + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(match.Snapshot(), Options));
            File.Move(temp, file, true);
        }
        finally { File.Delete(temp); }
    }
}
