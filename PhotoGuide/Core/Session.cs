using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhotoGuide.Core;

public enum SortBy { Name, Date, Size, Format }

public sealed record Session
{
    public string? AndroidTree { get; init; }
    public int Version { get; init; } = 1;
    public string Folder { get; init; } = Profile.Demo;
    public string Search { get; init; } = "";
    public string Format { get; init; } = "";
    public string[] Enabled { get; init; } = [.. Formats.All];
    public int Size { get; init; } = 256;
    public SortBy Sort { get; init; }
    public bool Descending { get; init; }
    public bool StarsOnly { get; init; }
    public string[] Favorites { get; init; } = [];
    public string? Selected { get; init; }
    public int Seconds { get; init; } = 3;

    public Session Navigate(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Укажите путь к папке.");
        string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path, Folder));
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("Папка не найдена: " + folder);
        return this with { Folder = folder, Search = "", Format = "", StarsOnly = false, Selected = null };
    }
    public Session Star(string path) => this with
    {
        Favorites = Favorites.Contains(path) ? Favorites.Where(p => p != path).ToArray() : [..Favorites, path]
    };
    public Session Validate()
    {
        if (Version != 1 || !Path.IsPathFullyQualified(Folder) || Search == null || Format == null
            || Size is < 96 or > 512 || Seconds is < 1 or > 60 || Favorites == null
            || Favorites.Any(string.IsNullOrWhiteSpace) || Enabled is not {Length: > 0}
            || Enabled.Any(f => !Formats.All.Contains(f)) || !Enum.IsDefined(Sort)
            || (Format != "" && !Enabled.Contains(Format)))
            throw new InvalidDataException("Проверьте формат настроек, размер (96–512) и список форматов.");
        return this;
    }
}

public static class Formats
{
    public static IReadOnlyList<string> All { get; } = ["JPEG", "PNG", "WEBP", "BMP", "GIF"];
    public static string Normalize(string value) => value.Trim().TrimStart('.').ToUpperInvariant() switch
    {
        "JPG" or "JPE" => "JPEG",
        "*" => "",
        var ext => ext
    };
}

public static class Profile
{
    public static string Home => Path.GetFullPath(Environment.GetEnvironmentVariable("PHOTOGUIDE_HOME")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhotoGuide"));
    public static string Demo => Path.Combine(Home, "Демонстрация");
    public static string Settings => Path.Combine(Home, "session.json");
    public static string Database => Path.Combine(Home, "thumbnails.db");

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, Converters = { new JsonStringEnumConverter() }
    };

    public static void Prepare()
    {
        Directory.CreateDirectory(Home);
        var source = Path.Combine(AppContext.BaseDirectory, "Demo");
        if (!Directory.Exists(source) || File.Exists(Path.Combine(Home, ".demo-ready"))) return;
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(Demo, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (Path.GetFileName(file) != ".gitkeep" && !File.Exists(target)) File.Copy(file, target);
        }
        Directory.CreateDirectory(Path.Combine(Demo, "Пустая"));
        File.WriteAllText(Path.Combine(Home, ".demo-ready"), "1");
    }

    public static Session Load(string path)
    {
        var session = JsonSerializer.Deserialize<Session>(File.ReadAllText(path), Json);
        return session?.Validate() ?? throw new InvalidDataException("Файл состояния пуст.");
    }

    public static void Save(Session session, string? path = null)
    {
        path = Path.GetFullPath(path ?? Settings);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(session.Validate(), Json));
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}

public static class Startup
{
    public const string Usage = """
        --demo                 Демонстрационная папка
        --folder путь          Открыть папку
        --search текст         Часть имени
        --format PNG           Фильтр (* — все)
        --sort name|date|size|format
        --desc / --asc         Порядок сортировки
        --favorites            Только избранное в папке
        --reset                Сбросить фильтры
        --size 256             Миниатюры (96–512)
        --enable jpg,png,webp  Разрешённые форматы
        --load путь.json / --save путь.json
        """;
    public static Session Open(string[] args)
    {
        Profile.Prepare();
        var s = File.Exists(Profile.Settings) && !args.Contains("--load")
            ? Profile.Load(Profile.Settings) : new Session();
        for (int i = 0; i < args.Length; i++)
        {
            string Value() => ++i < args.Length ? args[i] : throw new ArgumentException("Укажите значение параметра.");
            switch (args[i])
            {
                case "--load": s = Profile.Load(Value()); break;
                case "--demo": s = s.Navigate(Profile.Demo); break;
                case "--folder": s = s.Navigate(Path.GetFullPath(Value())); break;
                case "--search": s = s with { Search = Value() }; break;
                case "--format": s = s with { Format = Formats.Normalize(Value()) }; break;
                case "--sort": s = s with { Sort = Enum.Parse<SortBy>(Value(), true) }; break;
                case "--desc": s = s with { Descending = true }; break;
                case "--asc": s = s with { Descending = false }; break;
                case "--favorites": s = s with { StarsOnly = true }; break;
                case "--reset": s = s with { StarsOnly = false, Format = "", Search = "" }; break;
                case "--size": s = s with { Size = int.Parse(Value()) }; break;
                case "--enable":
                    s = s with { Enabled = Value().Split(',').Select(Formats.Normalize).Distinct().ToArray(), Format = "" };
                    break;
                case "--save": case "--open": case "--preview": case "--star": case "--delete": Value(); break;
                case "--copy": Value(); Value(); break;
                case "--help": case "--shell": case "--list": break;
                default: throw new ArgumentException($"Неизвестный параметр {args[i]}");
            }
        }
        return s.Validate();
    }
}
