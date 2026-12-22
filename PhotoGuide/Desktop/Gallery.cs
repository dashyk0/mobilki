using Avalonia.Interactivity;
namespace PhotoGuide.Desktop;

public sealed partial class MainWindow
{
    private int Columns() => Math.Clamp((int)(scroll.Bounds.Width / Math.Clamp(state.Size, 180, 420)), 2, 9);

    private void RenderList()
    {
        columns = Columns();
        visible = result.Filter(state);
        cards.Clear();
        listing.Children.Clear();
        scroll.Offset = default;
        count.Text = $"Показано {visible.Length} из {result.Photos.Count}";
        if (result.Warnings.Count > 0)
        {
            var warning = Text(string.Join("\n", result.Warnings.Take(5)) +
                (result.Warnings.Count > 5 ? $"\nЕщё {result.Warnings.Count - 5}…" : ""),13,"#8D5915");
            warning.TextWrapping = TextWrapping.Wrap;
            listing.Children.Add(new Border { Background = B("#FFF0D6"), CornerRadius = new(10), Padding = new(14), Child = warning });
        }
        if (visible.Length == 0)
        {
            var msg = result.Photos.Count > 0 ? "Нет совпадений. Измените поиск или фильтр."
                : result.Folders.Length + result.Warnings.Count == 0 ? "Папка пуста" : "В этой папке нет доступных изображений";
            var empty = Text(msg,17,Muted);
            empty.Margin = new(0,76,0,0);
            empty.HorizontalAlignment = H.Center;
            listing.Children.Add(empty);
        }
        for (int i = 0; i < visible.Length; i += columns)
        {
            var line = Layout(string.Join(",", Enumerable.Repeat("*",columns)), "Auto");
            line.ColumnSpacing = 15;
            listing.Children.Add(line);
            for (int j = 0; j < columns && i+j < visible.Length; j++)
                line.Put(Card(visible[i+j]),j);
        }
        Select(Selected ?? visible.FirstOrDefault());
    }

    private Border Card(Photo photo)
    {
        if (!images.TryGetValue(photo.Path, out var bmp))
        {
            using var stream = new MemoryStream(photo.Thumbnail.Png);
            bmp = images[photo.Path] = new Bitmap(stream);
        }
        var body = Stack();
        var picture = new Image { Source = bmp, Stretch = Stretch.UniformToFill, HorizontalAlignment = H.Stretch };
        var crop = new Border
        {
            Height = Math.Clamp(state.Size * 0.62,110,280),
            CornerRadius = new(10), ClipToBounds = true, Child = picture, Background = B(Paper)
        };
        body.Children.Add(crop);
        var row = Layout("*,Auto","Auto");
        row.Margin = new(7,4,0,0);
        row.Put(Text(photo.Name,14,Ink,true));
        bool marked = state.Favorites.Contains(photo.Path);
        var favorite = row.Put(Btn("", () => Change(state.Star(photo.Path)), marked ? "filled" : "star",
            fg: marked ? "#E6A417" : Muted, tip: "Избранное • F"),1);
        favorite.Height = 32;
        favorite.Padding = new(6);
        body.Children.Add(row);
        var meta = Text($"{photo.Format}   ·   {photo.Size}   ·   {photo.ModifiedUtc.ToLocalTime():dd.MM.yyyy}",12,Muted);
        meta.Margin = new(7,0,4,7);
        body.Children.Add(meta);
        var card = new Border { Child = body, Background = B(White), Padding = new(5),
            BorderThickness = new(2), CornerRadius = new(15), Cursor = new Cursor(StandardCursorType.Hand) };
        cards[photo.Path] = card;
        ToolTip.SetTip(crop, photo.Details + "\nДвойной щелчок — открыть");
        card.PointerPressed += (_,e) =>
        {
            if (favorite.IsPointerOver) return;
            Focus();
            Select(photo);
            if (e.ClickCount == 2) View(false);
        };
        return card;
    }

    private void Select(Photo? item)
    {
        state = state with { Selected = item?.Path };
        foreach (var (file,card) in cards)
            card.BorderBrush = file == state.Selected ? B(Purple) : Brushes.White;
        selection.Text = item == null ? "Нет выбранного изображения" : $"{item.Name}    ·    {item.Resolution}    ·    {item.Size}";
        actions.IsEnabled = item != null;
    }

    private void Shortcuts(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F1) Help();
        else if (e.KeyModifiers == KeyModifiers.Control)
        {
            switch (e.Key)
            {
                case Key.O: _ = Choose(); break;
                case Key.S: _ = SessionFile(true); break;
                case Key.L: _ = SessionFile(false); break;
                case Key.F: search.Focus(); search.SelectAll(); break;
                default: return;
            }
        }
        else if (e.Key == Key.F5) _ = Refresh(state);
        else if (e.Key == Key.F6) View(true);
        else if (e.Key == Key.Up && e.KeyModifiers == KeyModifiers.Alt) Navigate("..");
        else if (e.Key == Key.Escape) Change(state with { Format = "", Search = "", StarsOnly = false });
        else if (e.Source is TextBox || path.IsFocused || search.IsFocused || sort.IsDropDownOpen || format.IsDropDownOpen) return;
        else if (Selected is { } selected)
        {
            int delta = e.Key switch { Key.Right => 1, Key.Left => -1, Key.Up => -columns, Key.Down => columns, _ => 0 };
            if (delta != 0)
            {
                var next = visible[Math.Clamp(Array.IndexOf(visible,selected) + delta, 0, visible.Length - 1)];
                Select(next);
                cards[next.Path].BringIntoView();
            }
            else if (e.Key == Key.Enter) View(false);
            else if (e.Key == Key.Delete) _ = FileAction(true);
            else if (e.Key == Key.F) Change(state.Star(selected.Path));
            else return;
        }
        else return;
        e.Handled = true;
    }
}
