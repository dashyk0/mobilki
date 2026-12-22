global using Avalonia;
global using Avalonia.Controls;
global using Avalonia.Media;
global using Avalonia.Layout;
global using Avalonia.Input;
global using Avalonia.Platform.Storage;
global using Avalonia.Threading;
global using PhotoGuide.Core;
global using static PhotoGuide.Desktop.Ui;
global using H = Avalonia.Layout.HorizontalAlignment;
global using V = Avalonia.Layout.VerticalAlignment;
global using Bitmap = Avalonia.Media.Imaging.Bitmap;
using Avalonia.Controls.Shapes;

namespace PhotoGuide.Desktop;

internal static class Ui
{
    public const string Ink = "#20233B", Muted = "#687087", Purple = "#5152D6",
        Line = "#E0E4EE", Pale = "#EFEFFF", White = "#FFFFFF", Paper = "#F7F8FC";
    public static IBrush B(string color) => Brush.Parse(color);
    public static Grid Layout(string cols, string rows) => new()
        { ColumnDefinitions = new(cols), RowDefinitions = new(rows) };
    public static T Put<T>(this Grid grid, T child, int col = 0, int row = 0) where T : Control
    {
        Grid.SetColumn(child,col);
        Grid.SetRow(child,row);
        grid.Children.Add(child);
        return child;
    }
    public static StackPanel Stack(double gap = 0, bool across = false) => new()
        { Spacing = gap, Orientation = across ? Orientation.Horizontal : Orientation.Vertical };
    public static TextBlock Text(string value, double size = 14, string color = Ink, bool bold = false) => new()
    {
        FontSize = size, Text = value, Foreground = B(color), VerticalAlignment = V.Center,
        FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, TextTrimming = TextTrimming.CharacterEllipsis
    };
    public static Control Icon(string name, string color = Ink, double size = 18)
    {
        string path = name switch
        {
            "album" => "M2,5 L22,5 22,20 2,20 Z M2,17 L8,11 12,15 16,10 22,16 M9,8 L9,9",
            "folder" => "M2,5 L9,5 11,8 22,8 22,20 2,20 Z M3,11 L21,11",
            "up" => "M12,21 L12,3 M4,11 L12,3 20,11",
            "adjust" => "M3,5 H9 M13,5 H21 M3,12 H15 M19,12 H21 M3,19 H5 M9,19 H21 M9,3 H13 V7 H9 Z M15,10 H19 V14 H15 Z M5,17 H9 V21 H5 Z",
            "play" => "M5,3 L20,12 5,21 Z",
            "star" or "filled" => "M12,2 L15.1,8.4 22,9.4 17,14.4 18.2,21.5 12,18.1 5.8,21.5 7,14.4 2,9.4 8.9,8.4 Z",
            "save" => "M12,2 V15 M6,9 L12,15 18,9 M3,15 V21 H21 V15",
            "load" => "M12,16 V3 M6,9 L12,3 18,9 M3,15 V21 H21 V15",
            "refresh" => "M21,10 A9,9 0 1 0 21,15 M21,3 V10 H14",
            "help" => "M12,2 A10,10 0 1 1 11.99,2 M9,9 C9,4 18,6 14,11 L12,13 V14 M12,17 V17.5",
            "copy" => "M8,8 H21 V21 H8 Z M4,16 H3 V3 H16 V4",
            "trash" => "M3,6 H21 M5,6 L6,21 H18 L19,6 M9,6 V3 H15 V6 M10,10 V17 M14,10 V17",
            "expand" => "M3,9 V3 H9 M15,3 H21 V9 M21,15 V21 H15 M9,21 H3 V15",
            "asc" => "M6,21 V3 M2,7 L6,3 10,7 M13,6 H16 M13,12 H19 M13,18 H22",
            "desc" => "M6,3 V21 M2,17 L6,21 10,17 M13,6 H22 M13,12 H19 M13,18 H16",
            "left" => "M16,4 L8,12 16,20",
            "right" => "M8,4 L16,12 8,20",
            "close" => "M4,4 L20,20 M20,4 L4,20",
            "search" => "M10,3 A7,7 0 1 1 9.99,3 M15,15 L21,21",
            _ => "M3,3 H21 V21 H3Z"
        };
        var panel = new Canvas { Width = 24, Height = 24 };
        panel.Children.Add(new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(path), Stroke = B(color), StrokeThickness = 1.9,
            StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round,
            Fill = name == "filled" ? B(color) : null
        });
        return new Viewbox { Child = panel, Width = size, Height = size, VerticalAlignment = V.Center };
    }

    public static Button Btn(string label, Action action, string? icon = null,
        string bg = "Transparent", string fg = Ink, string? tip = null)
    {
        var content = Stack(9,true);
        if (icon != null) content.Children.Add(Icon(icon,fg));
        if (label != "") content.Children.Add(Text(label, 13, fg, bg == Purple));
        var btn = new Button
        {
            Content = content, Background = B(bg), CornerRadius = new(8),
            Padding = new Thickness(label == "" ? 8 : 12, 8), Height = 38,
            HorizontalContentAlignment = H.Center, VerticalContentAlignment = V.Center,
            BorderBrush = bg == White ? B(Line) : Brushes.Transparent, BorderThickness = new(1)
        };
        if (tip != null) ToolTip.SetTip(btn,tip);
        btn.Click += (_,_) => action();
        return btn;
    }

    public static Window Dialog(string title, int width = 490) => new()
    {
        Title = title, Width = width, SizeToContent = SizeToContent.Height,
        CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
        Background = B(White), Padding = new(26)
    };

    public static FilePickerFileType JsonType => new("JSON") { Patterns = ["*.json"] };
}
