using Corners.Core;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;
if (args.Contains("--help"))
{
    Console.WriteLine(Startup.Usage);
    Console.WriteLine("--play   Интерактивная игра. Введите B2 B4, hint, undo, save путь, load путь, quit.");
    return 0;
}
try
{
    var match = Startup.Open(args);
    while (true)
    {
        Startup.Reply(match);
        GameFiles.Save(match, GameFiles.AutoSave);
        Console.WriteLine(match.Board.Rules);
        Console.WriteLine("  A B C D E F G H");
        for (int y = 0; y < 8; y++)
        {
            Console.Write(8 - y);
            for (int x = 0; x < 8; x++)
                Console.Write(match.Board[new(x,y)] switch { Side.Amber => " A", Side.Mint => " M", _ => " ·" });
            Console.WriteLine();
        }
        Console.WriteLine($"A — янтарные {match.Board.Score(Side.Amber)}/{match.Board.Goal}    M — мятные {match.Board.Score(Side.Mint)}/{match.Board.Goal}");
        Console.WriteLine(match.Draw ? "Ничья" : (match.Finished ? "Победа: " : "Ход: ") +
            ((match.Winner ?? match.Current) == Side.Amber ? "янтарные" : "мятные"));
        if (args.Contains("--hint") && !match.Finished)
            Console.WriteLine("Подсказка: " + new Strategy(Level.Hard).Choose(match));
        if (args.Length > 0 && !args.Contains("--play")) break;
        Console.Write("Ход (B2 B4), hint, undo, save, load, new, quit > ");
        var command = Console.ReadLine()?.Trim();
        if (command == null || command == "quit") break;
        var words = command.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        try
        {
            switch (command)
            {
                case "new": match = new(match.Settings); break;
                case "undo": match.Undo(); break;
                case "hint": Console.WriteLine("Подсказка: " + new Strategy(Level.Hard).Choose(match)); break;
                default:
                    if (words.Length != 2) throw new ArgumentException("Введите две клетки или команду.");
                    if (words[0] == "save") GameFiles.Save(match, words[1]);
                    else if (words[0] == "load") match = GameFiles.Load(words[1]);
                    else match.Play(Cell.Parse(words[0]), Cell.Parse(words[1]));
                    break;
            }
        }
        catch (Exception ex) { Console.WriteLine("Ошибка: " + ex.Message); }
    }
    return 0;
}
catch (Exception ex) { Console.Error.WriteLine("Ошибка: " + ex.Message); return 1; }
