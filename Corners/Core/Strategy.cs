using System.Numerics;

namespace Corners.Core;

public interface IStrategy
{
    Move Choose(Match match);
}

public sealed class Strategy(Level level) : IStrategy
{
    public Move Choose(Match match)
    {
        if (match.Finished) throw new InvalidOperationException("Партия завершена.");
        var side = match.Current;
        var opponent = Board.Opponent(side);
        var options = match.Board.LegalMoves(side).ToArray();
        if (level == Level.Easy) return options[Random.Shared.Next(options.Length)];
        var target = match.Board.Target(side);
        var goals = Board.Cells.Where(c => match.Board.Home(c) == opponent).ToArray();

        int Evaluate(Move move)
        {
            var next = match.Board.After(move);
            if (next.Score(side) == next.Goal) return 100000;
            int progress = move.From.Distance(target) - move.To.Distance(target);
            int score = 6 * progress + 5 * next.Score(side) - 60 * match.Visits(next, opponent);
            if (level == Level.Hard)
            {
                // Reserve a different target for each piece; avoid crowding one corner.
                score -= 12 * AssignmentCost(next.Pieces(side).ToArray(), goals);
                score -= next.Pieces(side).Count(c => next.Home(c) == side) * 5;
                score += 3 * next.LegalMoves(side)
                    .Max(m => m.From.Distance(target) - m.To.Distance(target));
                score -= 3 * next.LegalMoves(opponent)
                    .Max(m => m.To.Distance(target) - m.From.Distance(target));
            }
            return score;
        }
        return options.MaxBy(Evaluate)!;
    }

    // dp[mask] is the best cost of placing the first popcount(mask) pieces.
    private static int AssignmentCost(Cell[] pieces, Cell[] goals)
    {
        Span<int> dp = stackalloc int[1 << goals.Length];
        dp.Fill(1000);
        dp[0] = 0;
        for (int mask = 0; mask < dp.Length - 1; mask++)
        {
            int i = BitOperations.PopCount((uint)mask);
            for (int j = 0; j < goals.Length; j++)
            {
                int next = mask | (1 << j);
                if (mask != next)
                    dp[next] = Math.Min(dp[next], dp[mask] + pieces[i].Distance(goals[j]));
            }
        }
        return dp[^1];
    }
}

public static class Startup
{
    public const string Usage = """
        --new                  Начать заново
        --mode local|computer  Вдвоём или с компьютером
        --level easy|normal|hard
        --layout classic|mirror|triangle|mini
        --diagonals on|off     Диагонали для шагов и прыжков
        --theme night|ocean
        --load путь.json       Открыть сохранение
        --move B2 B4           Сделать ход (можно повторять)
        --save путь.json       Сохранить партию
        --hint                 Подсказка
        """;

    public static Match Open(string[] args)
    {
        bool custom = args.Contains("--layout") || args.Contains("--diagonals");
        if (custom && args.Contains("--load"))
            throw new ArgumentException("Сохранённая партия загружается со своими правилами.");
        var match = !custom && !args.Contains("--new") && !args.Contains("--load") && File.Exists(GameFiles.AutoSave)
            ? GameFiles.Load(GameFiles.AutoSave) : new Match();
        string? save = null;
        for (int i = 0; i < args.Length; i++)
        {
            string Value() => ++i < args.Length ? args[i] : throw new ArgumentException("Не задано значение.");
            T Read<T>() where T : struct, Enum => Enum.TryParse<T>(Value(), true, out var v) && Enum.IsDefined(v)
                ? v : throw new ArgumentException("Недопустимый параметр.");
            switch (args[i])
            {
                case "--new": match = new(match.Settings); break;
                case "--layout":
                case "--diagonals":
                    if (match.History.Count != 0)
                        throw new ArgumentException("Задайте правила до первого хода.");
                    match = new(args[i] == "--layout"
                        ? match.Settings with { Layout = Read<Formation>() }
                        : match.Settings with { Diagonals = Value().ToLowerInvariant() switch
                            {
                                "on" => true, "off" => false,
                                _ => throw new ArgumentException("Для диагоналей укажите on или off.")
                            } });
                    break;
                case "--load": match = GameFiles.Load(Value()); break;
                case "--mode": match.Configure(match.Settings with { Mode = Read<Mode>() }); break;
                case "--level": match.Configure(match.Settings with { Level = Read<Level>() }); break;
                case "--theme": match.Configure(match.Settings with { Palette = Read<Palette>() }); break;
                case "--move":
                    Reply(match);
                    match.Play(Cell.Parse(Value()), Cell.Parse(Value()));
                    break;
                case "--hint": case "--help": case "--play": break;
                case "--save": save = Value(); break;
                default: throw new ArgumentException($"Неизвестный параметр {args[i]}");
            }
        }
        if (save != null) GameFiles.Save(match, save);
        return match;
    }

    public static void Reply(Match match)
    {
        if (!match.ComputerTurn) return;
        var move = new Strategy(match.Settings.Level).Choose(match);
        match.Play(move.From, move.To);
    }
}
