namespace PhotoGuide.Desktop;

public sealed partial class MainWindow
{
    private async Task<string?> PickFolder(string title)
    {
        var paths = await StorageProvider.OpenFolderPickerAsync(new() { Title = title });
        return paths.FirstOrDefault()?.TryGetLocalPath();
    }

    private async Task Choose()
    {
        try { if (await PickFolder("Выберите папку") is { } folder) Navigate(folder); }
        catch (Exception ex) { Error(ex.Message); }
    }

    private async Task SessionFile(bool save)
    {
        try
        {
            if (save)
            {
                var output = await StorageProvider.SaveFilePickerAsync(new()
                {
                    Title = "Сохранить сеанс", SuggestedFileName = "Фото.json", DefaultExtension = "json",
                    FileTypeChoices = [JsonType], ShowOverwritePrompt = true
                });
                if (output?.TryGetLocalPath() is not { } file) return;
                Profile.Save(state,file);
                statistics.Text = "Сеанс сохранён в " + file;
            }
            else
            {
                var input = await StorageProvider.OpenFilePickerAsync(new() { Title = "Загрузить сеанс", FileTypeFilter = [JsonType] });
                if (input.FirstOrDefault()?.TryGetLocalPath() is { } file) await Refresh(Profile.Load(file));
            }
        }
        catch (Exception ex) { Error(ex.Message); }
    }

    private async Task FileAction(bool delete)
    {
        if (busy || Selected is not { } photo) return;
        try
        {
            var dest = delete ? "" : await PickFolder("Куда скопировать?");
            if (dest == null) return;
            string action = delete ? "Удалить" : "Копировать";
            var dialog = Dialog(action);
            var panel = Stack(17);
            panel.Children.Add(Text(action + " «" + photo.Name + "»?",18,Ink,true));
            var info = Text(delete ? "Файл будет удалён с диска без возможности восстановления." : "В папку " + dest);
            info.TextWrapping = TextWrapping.Wrap;
            panel.Children.Add(info);
            var bar = Stack(10,true);
            bar.HorizontalAlignment = H.Right;
            bar.Children.Add(Btn("Отмена",() => dialog.Close(false),bg: White));
            bar.Children.Add(Btn(action,() => dialog.Close(true),bg: delete ? "#B3334B" : Purple,fg: White));
            panel.Children.Add(bar);
            dialog.Content = panel;
            if (!await dialog.ShowDialog<bool>(this)) return;
            if (delete)
            {
                Catalog.Delete(photo,true);
                if (state.Favorites.Contains(photo.Path)) state = state.Star(photo.Path);
                await Refresh(state);
            }
            else
            {
                Catalog.Copy(photo,dest,true);
                statistics.Text = "Скопировано в " + dest;
            }
        }
        catch (Exception ex) { Error(ex.Message); }
    }

    private void Options()
    {
        var dialog = Dialog("Настройки",525);
        var panel = Stack(14);
        panel.Children.Add(Text("Параметры галереи",21,Ink,true));
        NumericUpDown Number(int current,int min,int max,int step) => new()
            { Value = current, Minimum = min, Maximum = max, Increment = step, FormatString = "0" };
        var size = Number(state.Size,96,512,32);
        var seconds = Number(state.Seconds,1,60,1);
        panel.Children.Add(Text("Размер миниатюры в пикселях"));
        panel.Children.Add(size);
        panel.Children.Add(Text("Смена кадра в слайд-шоу, секунд"));
        panel.Children.Add(seconds);
        panel.Children.Add(Text("Показывать форматы"));
        var boxes = Formats.All.Select(f => new CheckBox { Content = f, IsChecked = state.Enabled.Contains(f) }).ToArray();
        var row = new WrapPanel();
        foreach (var b in boxes) row.Children.Add(b);
        panel.Children.Add(row);
        var message = Text("Эти настройки применяются и в консоли.",13,Muted);
        panel.Children.Add(message);
        panel.Children.Add(Btn("Применить",() =>
        {
            var enabled = boxes.Where(b => b.IsChecked == true).Select(b => (string)b.Content!).ToArray();
            if (enabled.Length == 0) { message.Text = "Выберите хотя бы один формат."; return; }
            var next = state with { Size = (int)(size.Value ?? 256), Seconds = (int)(seconds.Value ?? 3),
                Enabled = enabled, Format = enabled.Contains(state.Format) ? state.Format : "" };
            dialog.Close();
            _ = Refresh(next);
        },bg: Purple,fg: White));
        dialog.Content = panel;
        _ = dialog.ShowDialog(this);
    }

    private void Help()
    {
        var dialog = Dialog("Справка", 570);
        var panel = Stack(12);
        panel.Children.Add(Text("Управление",21,Ink,true));
        panel.Children.Add(Text("""
            Ctrl+O    открыть папку                  Alt+↑    на уровень выше
            Ctrl+F    поиск по имени                Esc    сбросить фильтры
            Стрелки    выбор фото                  F    избранное
            Enter или двойной щелчок    открыть на весь экран
            F5    обновить     F6    слайд-шоу     Del    удалить
            Ctrl+S    сохранить сеанс             Ctrl+L    загрузить
            В просмотре    ← → листать, пробел — пауза, Esc — выход
            """,14,Muted));
        panel.Children.Add(Text("Параметры запуска",17,Ink,true));
        panel.Children.Add(Text(Startup.Usage,14,Muted));
        panel.Children.Add(Text("Дополнительные команды консоли — PhotoGuide.Cli --help",13,Purple));
        panel.Children.Add(Btn("Закрыть",dialog.Close,bg: Purple,fg: White));
        dialog.Content = panel;
        _ = dialog.ShowDialog(this);
    }

    private async void View(bool play)
    {
        if (Selected == null || busy) return;
        var viewer = new Viewer(visible, Array.IndexOf(visible,Selected), state.Seconds, play);
        await viewer.ShowDialog(this);
        if (visible.FirstOrDefault(p => p.Path == viewer.LastPath) is { } last)
        {
            Select(last);
            cards[last.Path].BringIntoView();
            Persist();
        }
    }
}
