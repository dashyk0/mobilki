namespace Corners.Desktop;

public sealed partial class MainWindow
{
    private static readonly string[] Levels = ["Лёгкий","Средний","Сложный"];

    private void Configure(bool restart)
    {
        var dialog = Dialog(restart ? "Новая партия" : "Настройки");
        var content = Stack(9);
        content.Children.Add(Text(dialog.Title!,23,White,true));
        ComboBox Field(string name, string[] values, int selected)
        {
            content.Children.Add(Text(name,14,Muted));
            var field = new ComboBox { ItemsSource = values, SelectedIndex = selected, HorizontalAlignment = H.Stretch };
            content.Children.Add(field);
            return field;
        }
        var modeBox = Field("Соперник", ["Второй игрок","Компьютер"], (int)game.Settings.Mode);
        var difficulty = Field("Сложность",Levels,(int)game.Settings.Level);
        difficulty.IsEnabled = modeBox.SelectedIndex == 1;
        modeBox.SelectionChanged += (_,_) => difficulty.IsEnabled = modeBox.SelectedIndex == 1;
        var theme = Field("Палитра",["Ночная","Океан"],(int)game.Settings.Palette);
        var targets = new CheckBox { Content = "Показывать доступные ходы", IsChecked = game.Settings.ShowTargets };
        content.Children.Add(targets);
        ComboBox? layout = null;
        var diagonal = new CheckBox { Content = "Диагональные шаги и прыжки", IsChecked = game.Board.Diagonals };
        if (restart)
        {
            layout = Field("Стартовая расстановка", ["Классика 3×3 · 9 фишек", "Зеркало 3×3 · 9 фишек",
                "Треугольник · 10 фишек", "Мини 2×2 · 4 фишки"], (int)game.Board.Layout);
            content.Children.Add(diagonal);
            content.Children.Add(Text("Текущая партия будет заменена.",14,Amber));
        }
        else content.Children.Add(Text(game.Board.Rules + " · изменить в новой партии",13,Muted));
        content.Children.Add(Btn(restart ? "Начать игру" : "Применить",() =>
        {
            var settings = new Preferences((Mode)modeBox.SelectedIndex,(Level)difficulty.SelectedIndex,
                (Palette)theme.SelectedIndex,targets.IsChecked == true,
                (Formation)(layout?.SelectedIndex ?? (int)game.Board.Layout),diagonal.IsChecked == true);
            if (restart) Attach(new(settings));
            else { board.Clear(); game.Configure(settings); }
            dialog.Close();
        },restart ? "plus" : "settings",primary:true));
        dialog.Content = new ScrollViewer { Content = content, MaxHeight = 600 };
        _ = dialog.ShowDialog(this);
    }

    private async Task FileDialog(bool save)
    {
        try
        {
            var json = new FilePickerFileType("Партия") { Patterns = ["*.json"] };
            if (save)
            {
                var dest = await StorageProvider.SaveFilePickerAsync(new()
                {
                    SuggestedFileName = "Уголки.json", DefaultExtension = "json", FileTypeChoices = [json], ShowOverwritePrompt = true
                });
                if (dest?.TryGetLocalPath() is not { } file) return;
                GameFiles.Save(game,file);
                status.Text = "Партия сохранена";
            }
            else
            {
                var files = await StorageProvider.OpenFilePickerAsync(new() { FileTypeFilter = [json] });
                if (files.FirstOrDefault()?.TryGetLocalPath() is { } file) Attach(GameFiles.Load(file));
            }
        }
        catch (Exception e) { Error(e.Message); }
    }

    private void Help()
    {
        var dialog = Dialog("Справка");
        dialog.Width = 600;
        var panel = Stack(14);
        panel.Children.Add(Text("Как играть",23,White,true));
        var text = Text("""
            Переведите все свои фишки в противоположный угол. Расстановка и диагонали задаются в новой партии. Выберите фишку, затем клетку назначения.

            Можно шагнуть на соседнюю свободную клетку или прыгнуть через одну фишку любого цвета на пустую клетку за ней. Ходите по вертикали и горизонтали. Если включены диагонали, по ним можно шагать и прыгать. Можно выполнить несколько прыжков за ход. Выберите конечную клетку сразу.

            Третье повторение позиции с тем же игроком на ходу или отсутствие ходов означает ничью.
            """,14);
        text.TextWrapping = TextWrapping.Wrap;
        panel.Children.Add(text);
        panel.Children.Add(Text("""
            Стрелки и Enter — выбор и ход        Esc — снять выделение
            H — подсказка        Ctrl+Z — отмена        Ctrl+P — настройки
            Ctrl+N — новая партия    Ctrl+S — сохранить    Ctrl+O — открыть
            """,14,Mint));
        panel.Children.Add(Text("Параметры запуска",17,White,true));
        panel.Children.Add(Text(Startup.Usage,14,Muted));
        panel.Children.Add(Btn("Закрыть",dialog.Close,"help"));
        dialog.Content = new ScrollViewer { Content = panel, MaxHeight = 600 };
        _ = dialog.ShowDialog(this);
    }
}
