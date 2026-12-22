using PhotoGuide.Core;
using System.Diagnostics;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;

const string help = """
    --list                 Список и статистика
    --preview N            Показать миниатюру
    --star N               Добавить или убрать звезду
    --open N               Системный просмотрщик
    --copy N папка         Копировать без перезаписи
    --delete N             Удалить с подтверждением
    --shell                Интерактивный режим
    N — номер в списке либо полное имя файла без пути.

    Команды в интерактивном режиме
    cd папка | up | demo | find текст | format png | sort size | reverse
    star N | stars | reset | preview N | open N | copy N папка | delete N
    size 320 | enable jpg,png | save файл | load файл | ls | help | quit
    """;
void Help() => Console.WriteLine(Startup.Usage + "\n" + help);
if (args.Contains("--help")) { Help(); return 0; }
try
{
    var session = Startup.Open(args);
    var catalog = new Catalog(new ImageReader());
    var scan = catalog.Scan(session);
    var shell = args.Length == 0 || args.Contains("--shell");

    void Display()
    {
        Console.WriteLine($"\n{session.Folder}");
        foreach (var sub in scan.Folders) Console.WriteLine("[папка] " + Path.GetFileName(sub));
        var visible = scan.Filter(session);
        for (int i = 0; i < visible.Length; i++)
        {
            var f = visible[i];
            char star = session.Favorites.Contains(f.Path) ? '★' : ' ';
            Console.WriteLine($"{i+1,3} {star} {f.Name,-24} {f.Details}");
        }
        if (visible.Length == 0)
            Console.WriteLine(scan.Photos.Count > 0 ? "Совпадений нет." :
                scan.Folders.Length == 0 && scan.Warnings.Count == 0 ? "Папка пуста." : "Нет доступных изображений.");
        foreach (var warning in scan.Warnings) Console.WriteLine("! " + warning);
        Console.WriteLine(scan.Statistics);
    }

    bool Confirm(string action)
    {
        Console.Write($"{action}? Для подтверждения введите ДА: ");
        return string.Equals(Console.ReadLine()?.Trim(), "ДА", StringComparison.OrdinalIgnoreCase);
    }

    void Action(string operation, string value, string? destination = null)
    {
        var list = scan.Filter(session);
        var f = int.TryParse(value, out int n) && n >= 1 && n <= list.Length
            ? list[n - 1] : list.FirstOrDefault(p => p.Name == value)
                ?? throw new ArgumentException("Укажите номер или имя из текущего списка.");
        session = session with { Selected = f.Path };
        switch (operation)
        {
            case "preview":
                Console.WriteLine(f.Name + "   " + f.Details);
                Console.Write(ImageReader.TextPreview(f.Thumbnail, 60,
                    !Console.IsOutputRedirected && Environment.GetEnvironmentVariable("NO_COLOR") == null));
                break;
            case "open": Process.Start(new ProcessStartInfo(f.Path) { UseShellExecute = true }); break;
            case "star": session = session.Star(f.Path); break;
            case "copy":
                if (string.IsNullOrWhiteSpace(destination)) throw new ArgumentException("Укажите папку назначения.");
                Catalog.Copy(f, destination, Confirm($"Скопировать {f.Path} в {Path.GetFullPath(destination)}"));
                break;
            case "delete":
                if (Confirm($"Безвозвратно удалить {f.Path}"))
                {
                    Catalog.Delete(f, true);
                    if (session.Favorites.Contains(f.Path)) session = session.Star(f.Path);
                    session = session with { Selected = null };
                    scan = catalog.Scan(session);
                }
                break;
        }
    }

    foreach (string op in new[] { "star", "preview", "open", "copy", "delete" })
    {
        int i = Array.IndexOf(args, "--" + op);
        if (i >= 0) Action(op, args[i+1], op == "copy" ? args[i+2] : null);
    }
    int save = Array.IndexOf(args, "--save");
    if (save >= 0) Profile.Save(session, args[save+1]);
    Profile.Save(session);
    Display();
    if (shell) Console.WriteLine("Введите help для справки.");
    while (shell)
    {
        Console.Write("\nФото > ");
        var line = Console.ReadLine()?.Trim();
        if (line == null || line == "quit") break;
        var words = line.Split(' ', 2, StringSplitOptions.TrimEntries);
        string arg = words.Length == 2 ? words[1] : "";
        var previous = session;
        try
        {
            switch (words[0])
            {
                case "cd": session = session.Navigate(arg); break;
                case "up": session = session.Navigate(".."); break;
                case "demo": session = session.Navigate(Profile.Demo); break;
                case "find": session = session with { Search = arg }; break;
                case "format": session = session with { Format = Formats.Normalize(arg) }; break;
                case "sort": session = session with { Sort = Enum.Parse<SortBy>(arg, true) }; break;
                case "reverse": session = session with { Descending = !session.Descending }; break;
                case "stars": session = session with { StarsOnly = !session.StarsOnly }; break;
                case "reset": session = session with { StarsOnly = false, Format = "", Search = "" }; break;
                case "size": session = session with { Size = int.Parse(arg) }; break;
                case "enable": session = session with { Enabled = arg.Split(',').Select(Formats.Normalize).Distinct().ToArray(), Format = "" }; break;
                case "load": session = Profile.Load(arg); break;
                case "save": Profile.Save(session, arg); break;
                case "ls": break;
                case "help": case "?": Help(); continue;
                case "preview": case "open": case "star": case "delete": Action(words[0], arg); break;
                case "copy":
                    var parts = arg.Split(' ', 2);
                    Action("copy", parts[0], parts.ElementAtOrDefault(1)); break;
                default: Console.WriteLine("Неизвестная команда. Справка: help"); continue;
            }
            session.Validate();
            if (words[0] is "cd" or "up" or "demo" or "size" or "enable" or "load" or "ls")
                scan = catalog.Scan(session);
            Profile.Save(session);
            if (words[0] != "preview") Display();
        }
        catch (Exception ex) { session = previous; Console.WriteLine("Ошибка: " + ex.Message); }
    }
    return 0;
}
catch (Exception ex) { Console.Error.WriteLine("Ошибка: " + ex.Message); return 1; }
