global using Avalonia;
global using Avalonia.Controls;
global using Avalonia.Media;
global using Avalonia.Layout;
global using Avalonia.Input;
global using Avalonia.Platform.Storage;
global using Avalonia.Threading;
global using Corners.Core;
global using static Corners.Desktop.Ui;
global using H = Avalonia.Layout.HorizontalAlignment;
global using V = Avalonia.Layout.VerticalAlignment;

namespace Corners.Desktop;

internal static class Ui
{
    public const string Night = "#101724", Surface = "#1A2537", Stroke = "#304059",
        Raised = "#263449", White = "#F4F7FF", Muted = "#9EADC4", Amber = "#FFC35C", Mint = "#55E4C6";
    public static string Tone(Side s) => s == Side.Amber ? Amber : Mint;
    public static string NameOf(Side s) => s == Side.Amber ? "Янтарные" : "Мятные";
    public static IBrush B(string color) => Brush.Parse(color);
    public static Grid Layout(string columns, string rows) => new()
        { ColumnDefinitions = new(columns), RowDefinitions = new(rows) };
    public static T Put<T>(this Grid grid,T child,int col = 0,int row = 0) where T : Control
    {
        Grid.SetColumn(child,col); Grid.SetRow(child,row);
        grid.Children.Add(child);
        return child;
    }
    public static StackPanel Stack(double gap = 0, bool across = false) => new()
        { Spacing = gap, Orientation = across ? Orientation.Horizontal : Orientation.Vertical };
    public static TextBlock Text(string value,double size = 15,string color = White,bool bold = false) => new()
    {
        Text = value, FontSize = size, Foreground = B(color), FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
        VerticalAlignment = V.Center, TextTrimming = TextTrimming.CharacterEllipsis
    };
    public static Border Box(Control child, int pad = 20, int radius = 18) => new()
        { Child = child, Padding = new(pad), CornerRadius = new(radius), Background = B(Surface), BorderBrush = B(Stroke), BorderThickness = new(1) };
    public static Border Dot(string color, int size = 12) => new()
        { Width = size, Height = size, CornerRadius = new(size/2.0), Background = B(color), VerticalAlignment = V.Center };
    public static Control Icon(string name,string color)
    {
        var path = name switch
        {
            "plus" => "M12,3 V21 M3,12 H21",
            "settings" => "M3,6 H7 M11,6 H21 M3,12 H14 M18,12 H21 M3,18 H7 M11,18 H21 M7,4 H11 V8 H7Z M14,10 H18 V14 H14Z M7,16 H11 V20 H7Z",
            "save" => "M12,2 V15 M6,9 L12,15 18,9 M3,15 V21 H21 V15",
            "load" => "M12,16 V3 M6,9 L12,3 18,9 M3,15 V21 H21 V15",
            "undo" => "M9,5 L3,11 9,17 M3,11 H14 Q21,11 21,18",
            "hint" => "M9,17 Q9,15 7,13 A7,7 0 1 1 17,13 Q15,15 15,17 Z M10,21 H14",
            "help" => "M12,2 A10,10 0 1 1 11.99,2 M9,9 C9,4 18,6 14,11 L12,13 V14 M12,17 V17.5",
            _ => "M3,3 H21 V21 H3Z"
        };
        var c = new Canvas { Width = 24,Height = 24 };
        c.Children.Add(new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(path), Stroke = B(color),
            StrokeThickness = 1.9, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round });
        return new Viewbox { Child = c, Width = 19, Height = 19, VerticalAlignment = V.Center };
    }
    public static Button Btn(string label,Action action,string icon,string? tip = null,bool primary = false)
    {
        var content = Stack(9,true);
        var color = primary ? Night : White;
        content.Children.Add(Icon(icon,color));
        if (label != "") content.Children.Add(Text(label,14,color,true));
        var b = new Button
        {
            Content = content, Height = 43, Padding = new(14,8), CornerRadius = new(11),
            VerticalContentAlignment = V.Center, HorizontalContentAlignment = H.Center,
            HorizontalAlignment = H.Stretch, Background = B(primary ? Mint : Raised),
            BorderBrush = B(primary ? Mint : Stroke), BorderThickness = new(1)
        };
        b.Click += (_,_) => action();
        if (tip != null) ToolTip.SetTip(b,tip);
        return b;
    }
    public static Window Dialog(string title) => new()
    {
        Title = title, Width = 475, SizeToContent = SizeToContent.Height, CanResize = false,
        WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = B(Surface), Padding = new(26)
    };
}
