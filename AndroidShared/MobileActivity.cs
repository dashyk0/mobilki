global using Android.App;
global using Android.Content;
global using Android.Content.PM;
global using Android.Graphics;
global using Android.Graphics.Drawables;
global using Android.OS;
global using Android.Views;
global using Android.Widget;
global using MobileShared;
global using AColor = Android.Graphics.Color;
global using Uri = Android.Net.Uri;
global using Path = System.IO.Path;
global using View = Android.Views.View;
global using Button = Android.Widget.Button;

namespace MobileShared;

public abstract class MobileActivity : Activity
{
    protected abstract string Paper { get; }
    protected abstract string Ink { get; }
    protected abstract string Accent { get; }
    protected abstract string Tile { get; }
    protected string Home => FilesDir!.AbsolutePath;
    protected LinearLayout Page = null!;
    protected int Dp(float n) => (int)(Resources!.DisplayMetrics!.Density * n + 0.5f);
    protected const int Fill = ViewGroup.LayoutParams.MatchParent, Wrap = ViewGroup.LayoutParams.WrapContent;
    protected static AColor C(string hex) => AColor.ParseColor(hex);

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Page = Stack();
        Page.SetBackgroundColor(C(Paper));
        Page.SetPadding(Dp(14),Dp(14),Dp(14),Dp(12));
        Page.SetOnApplyWindowInsetsListener(new Insets(this));
        SetContentView(Page);
    }

    private sealed class Insets(MobileActivity owner) : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(View? v, WindowInsets? insets)
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(30) && insets != null)
            {
                var bars = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout());
                v!.SetPadding(bars.Left+owner.Dp(14),bars.Top+owner.Dp(12),bars.Right+owner.Dp(14),bars.Bottom+owner.Dp(8));
            }
            return insets!;
        }
    }

    protected LinearLayout Stack(bool horizontal = false)
    {
        var group = new LinearLayout(this) { Orientation = horizontal ? Orientation.Horizontal : Orientation.Vertical };
        if (horizontal) group.SetGravity(GravityFlags.CenterVertical);
        return group;
    }

    protected T Add<T>(LinearLayout parent,T child,float weight = 0, int gap = 0, int? height = null) where T:View
    {
        bool row = parent.Orientation == Orientation.Horizontal;
        var param = new LinearLayout.LayoutParams(row ? weight > 0 ? 0 : Wrap : Fill,
            height ?? (!row && weight > 0 ? 0 : Wrap),weight);
        if (row) param.LeftMargin = Dp(gap); else param.TopMargin = Dp(gap);
        parent.AddView(child,param);
        return child;
    }

    protected GradientDrawable Shape(string hex, int radius = 12)
    {
        var shape = new GradientDrawable();
        shape.SetCornerRadius(Dp(radius));
        shape.SetColor(C(hex));
        return shape;
    }

    protected TextView Label(string text,float size = 15,string? color = null,bool bold = false)
    {
        var label = new TextView(this) { Text = text,TextSize = size };
        label.SetTextColor(C(color ?? Ink));
        if (bold) label.SetTypeface(Typeface.Default,TypefaceStyle.Bold);
        return label;
    }

    protected Button Btn(string text,Action click,bool primary = false)
    {
        var b = new Button(this) { Text = text,TextSize = 13,Background = Shape(primary ? Accent : Tile) };
        b.SetAllCaps(false);
        b.SetTextColor(C(primary ? Paper : Ink));
        b.SetTypeface(Typeface.Default,TypefaceStyle.Bold);
        b.SetMinWidth(0); b.SetMinimumWidth(0);
        b.SetPadding(Dp(9),Dp(6),Dp(9),Dp(6));
        b.Click += (_,_) => { try { click(); } catch (Exception ex) { Notify(ex.Message); } };
        return b;
    }

    protected void Notify(string text) => Toast.MakeText(this,text,ToastLength.Long)?.Show();
    protected void Choose(string title, string[] items, Action<int> select) =>
        new AlertDialog.Builder(this).SetTitle(title)!.SetItems(items,(_,e) =>
        {
            try { select(e.Which); } catch (Exception ex) { Notify(ex.Message); }
        })!.SetNegativeButton("Отмена",(_,_) => {})!.Show();

    protected void Explain(string title,string message) => new AlertDialog.Builder(this)
        .SetTitle(title)!.SetMessage(message)!.SetPositiveButton("Понятно",(_,_) => {})!.Show();

    protected abstract void SaveState(string path);
    protected abstract void LoadState(string path);
    private const int SaveCode = 571, LoadCode = 572;
    protected void StateFile(bool save,string name)
    {
        var intent = new Intent(save ? Intent.ActionCreateDocument : Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/json");
        if (save) intent.PutExtra(Intent.ExtraTitle,name+".json");
        StartActivityForResult(intent,save ? SaveCode : LoadCode);
    }
    protected override void OnActivityResult(int requestCode,Result resultCode,Intent? data)
    {
        base.OnActivityResult(requestCode,resultCode,data);
        if (resultCode != Result.Ok || data?.Data == null || requestCode is not (SaveCode or LoadCode)) return;
        try
        {
            var file = Path.Combine(CacheDir!.AbsolutePath,"transfer.json");
            if (requestCode == SaveCode)
            {
                SaveState(file);
                using var output = ContentResolver!.OpenOutputStream(data.Data,"wt") ?? throw new IOException("Не удалось открыть файл.");
                using var input = File.OpenRead(file);
                input.CopyTo(output);
                Notify("Сохранено");
            }
            else
            {
                using (var input = ContentResolver!.OpenInputStream(data.Data))
                using (var output = File.Create(file)) input!.CopyTo(output);
                LoadState(file);
            }
        }
        catch (Exception ex) { Notify("Ошибка: " + ex.Message); }
    }
}
