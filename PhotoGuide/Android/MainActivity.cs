using PhotoGuide.Core;
using Session = PhotoGuide.Core.Session;
using Environment = System.Environment;

namespace PhotoGuide.Mobile;

[Activity(Label = "Фото проводник",MainLauncher = true,Exported = true,Theme = "@android:style/Theme.Material.Light.NoActionBar",
    ScreenOrientation = ScreenOrientation.Portrait)]
public sealed class MainActivity : MobileActivity
{
    protected override string Paper => "#F6F7FC";
    protected override string Ink => "#20233B";
    protected override string Accent => "#5152D6";
    protected override string Tile => "#E6E8FA";
    private const string Muted = "#5B6480";
    private const int TreeCode = 900;
    private Session state = new();
    private ScanResult? result;
    private DocumentLibrary library = null!;
    private Photo[] visible = [];
    private GridView gallery = null!;
    private LinearLayout folders = null!;
    private TextView location = null!, stats = null!, message = null!;
    private EditText search = null!;
    private Button format = null!, stars = null!;
    private int generation;
    private bool updating;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Environment.SetEnvironmentVariable("PHOTOGUIDE_HOME",Home);
        state = new();
        var header = Add(Page,Stack(true));
        Add(header,Label("Фото проводник",21,Ink,true),1);
        Add(header,Btn("Папка",PickTree,true));
        Add(header,Btn("•••",Menu),0,6);
        location = Add(Page,Label("",14,Muted,true),0,8);
        var bar = Add(Page,Stack(true),0,6);
        search = Add(bar,new EditText(this) { Hint = "Поиск",TextSize = 16 },1);
        search.SetSingleLine(true);
        search.TextChanged += (_,_) =>
        {
            if (!updating && state.Search != search.Text) { state = state with { Search = search.Text ?? "" }; Render(); }
        };
        format = Add(bar,Btn("Формат",() => Choose("Формат",["Все форматы",..state.Enabled],i =>
        {
            state = state with { Format = i == 0 ? "" : state.Enabled[i-1] };
            Render();
        })),0,5);
        Add(bar,Btn("↕",() => Choose("Сортировка",["Имя","Дата","Размер","Формат","Обратить порядок"],i =>
        {
            state = i == 4 ? state with { Descending = !state.Descending } : state with { Sort = (SortBy)i };
            Render();
        })),0,5);
        stars = Add(bar,Btn("☆",() => { state = state with { StarsOnly = !state.StarsOnly }; Render(); }),0,5);
        var scroll = Add(Page,new HorizontalScrollView(this),0,6);
        folders = Stack(true);
        scroll.AddView(folders);
        message = Add(Page,Label("",13,Muted),0,4);
        gallery = Add(Page,new GridView(this),1,5);
        gallery.SetHorizontalSpacing(Dp(9));
        gallery.SetVerticalSpacing(Dp(10));
        gallery.ItemClick += (_,e) => ShowPhoto(e.Position);
        gallery.ItemLongClick += (_,e) =>
        {
            e.Handled = true;
            state = state.Star(visible[e.Position].Path);
            Render();
        };
        stats = Add(Page,Label("",12,Muted),0,5);
        try
        {
            InstallDemo();
            if (File.Exists(Profile.Settings)) state = Profile.Load(Profile.Settings);
        }
        catch (Exception e) { Notify(e.Message); }
        Scan(state);
    }

    private void InstallDemo()
    {
        if (File.Exists(Path.Combine(Home,".demo-ready"))) return;
        void CopyAssets(string relative)
        {
            string dir = Path.Combine(Profile.Demo,relative);
            Directory.CreateDirectory(dir);
            var location = ("Demo/"+relative).TrimEnd('/');
            foreach (string name in Assets!.List(location) ?? [])
            {
                if (name == ".gitkeep") continue;
                if (Path.GetExtension(name) == "") { CopyAssets(Path.Combine(relative,name)); continue; }
                using var stream = Assets.Open(location + "/" + name);
                using var output = File.Create(Path.Combine(dir,name));
                stream.CopyTo(output);
            }
        }
        CopyAssets("");
        Directory.CreateDirectory(Path.Combine(Profile.Demo,"Пустая"));
        File.WriteAllText(Path.Combine(Home,".demo-ready"),"1");
    }
    private void PickTree()
    {
        var intent = new Intent(Intent.ActionOpenDocumentTree);
        intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantPersistableUriPermission);
        StartActivityForResult(intent,TreeCode);
    }
    protected override void OnActivityResult(int requestCode,Result resultCode,Intent? data)
    {
        base.OnActivityResult(requestCode,resultCode,data);
        if (requestCode != TreeCode || resultCode != Result.Ok || data?.Data == null) return;
        try
        {
            ContentResolver!.TakePersistableUriPermission(data.Data,ActivityFlags.GrantReadUriPermission);
            string tree = data.Data.ToString()!;
            Open(DocumentLibrary.Root(tree),tree);
        }
        catch (Exception e) { Notify(e.Message); }
    }
    private void Open(string folder,string? tree) => Scan(state with
        { Folder = folder, AndroidTree = tree, Search = "", Format = "", StarsOnly = false, Selected = null });
    protected override void SaveState(string path) => Profile.Save(state,path);
    protected override void LoadState(string path) => Scan(Profile.Load(path));

    private async void Scan(Session next)
    {
        int request = ++generation;
        stats.Text = "Чтение папки…";
        try
        {
            var source = new DocumentLibrary(ContentResolver!);
            var index = await Task.Run(() => source.Scan(next));
            if (request != generation || IsDestroyed) return;
            library = source;
            result = index;
            state = next;
            string root = state.AndroidTree == null ? Profile.Demo : DocumentLibrary.Root(state.AndroidTree);
            location.Text = (state.AndroidTree == null ? "Демонстрация" : "Моя папка") + state.Folder[root.Length..];
            folders.RemoveAllViews();
            if (state.Folder != root)
                Add(folders,Btn("↑  Назад",() => Open(Path.GetDirectoryName(state.Folder)!,state.AndroidTree)));
            foreach (var folder in result.Folders)
                Add(folders,Btn("▸  " + Path.GetFileName(folder),() => Open(folder,state.AndroidTree)),0,folders.ChildCount == 0 ? 0 : 6);
            stats.Text = result.Statistics;
            Render();
            int selected = Array.FindIndex(visible,p => p.Path == state.Selected);
            if (selected >= 0) gallery.SetSelection(selected);
        }
        catch (Exception e)
        {
            if (request != generation || IsDestroyed) return;
            stats.Text = "Ошибка открытия папки";
            Notify(e.Message);
            if (result == null && next.Folder != Profile.Demo) Scan(new());
        }
    }

    private void Render()
    {
        if (result == null) return;
        updating = true;
        if (search.Text != state.Search) search.Text = state.Search;
        format.Text = state.Format == "" ? "Формат" : state.Format;
        stars.Text = state.StarsOnly ? "★" : "☆";
        updating = false;
        visible = result.Filter(state);
        message.Text = result.Warnings.Count > 0 ? string.Join("\n",result.Warnings.Take(3)) :
            visible.Length > 0 ? $"Снимков: {visible.Length}     ·     Удерживайте для ★" :
            result.Photos.Count > 0 ? "Нет совпадений" :
            result.Folders.Length > 0 ? "Выберите вложенную папку" : "Папка пуста";
        gallery.SetNumColumns(state.Size <= 160 ? 3 : state.Size > 384 ? 1 : 2);
        gallery.Adapter = new Photos(this,visible);
        try { Profile.Save(state); } catch (Exception e) { Notify(e.Message); }
    }

    private sealed class Photos(MainActivity owner,Photo[] list) : BaseAdapter<Photo>
    {
        public override int Count => list.Length;
        public override Photo this[int position] => list[position];
        public override long GetItemId(int position) => position;
        public override View GetView(int position,View? convertView,ViewGroup? parent)
        {
            var photo = list[position];
            var card = convertView as LinearLayout;
            if (card == null)
            {
                card = owner.Stack();
                card.Background = owner.Shape("#FFFFFF");
                int pad = owner.Dp(6);
                card.SetPadding(pad,pad,pad,pad);
                var image = owner.Add(card,new ImageView(owner),height:owner.Dp(owner.state.Size > 384 ? 218 : 114));
                image.SetScaleType(ImageView.ScaleType.CenterCrop);
                var name = owner.Add(card,owner.Label("",14,owner.Ink,true),0,5);
                name.SetSingleLine(true);
                name.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
                owner.Add(card,owner.Label("",12,Muted),0,3);
            }
            var bytes = photo.Thumbnail.Png;
            using var bmp = BitmapFactory.DecodeByteArray(bytes,0,bytes.Length);
            ((ImageView)card.GetChildAt(0)!).SetImageBitmap(bmp);
            ((TextView)card.GetChildAt(1)!).Text = (owner.state.Favorites.Contains(photo.Path) ? "★ " : "") + photo.Name;
            ((TextView)card.GetChildAt(2)!).Text = $"{photo.Format}  ·  {photo.Size}\n{photo.ModifiedUtc.ToLocalTime():dd.MM.yyyy}";
            return card;
        }
    }

    private void Menu() => Choose("Фото проводник",
        ["Демонстрация","Обновить","Сбросить фильтры","Размер миниатюр","Поддерживаемые форматы",
         "Сохранить сеанс","Загрузить сеанс","Справка"],i =>
    {
        switch (i)
        {
            case 0: Open(Profile.Demo,null); break;
            case 1: Scan(state); break;
            case 2: state = state with { Search = "",Format = "", StarsOnly = false }; Render(); break;
            case 3: Choose("Размер",["Мелкие","Обычные","Крупные"],n => Scan(state with { Size = new[]{160,256,480}[n] })); break;
            case 4:
                Choose("Переключить формат",Formats.All.Select(f => (state.Enabled.Contains(f) ? "✓  " : "     ") + f).ToArray(),n =>
                {
                    string value = Formats.All[n];
                    var enabled = state.Enabled.Contains(value) ? state.Enabled.Where(x => x != value).ToArray() : [..state.Enabled,value];
                    if (enabled.Length == 0) { Notify("Оставьте хотя бы один формат."); return; }
                    Scan(state with { Enabled = enabled, Format = "" });
                });
                break;
            case 5: StateFile(true,"Фото"); break;
            case 6: StateFile(false,"Фото"); break;
            case 7: Explain("Управление","«Папка» открывает системный выбор каталога. Нажмите на изображение для просмотра, удерживайте для избранного. Стрелки меняют кадр, кнопка ▶ запускает слайд-шоу. После изменений в другой программе выберите «Обновить»."); break;
        }
    });

    private void ShowPhoto(int index)
    {
        var dialog = new Dialog(this,global::Android.Resource.Style.ThemeMaterialNoActionBarFullscreen);
        var page = Stack();
        page.SetPadding(Dp(12),Dp(30),Dp(12),Dp(42));
        var title = Add(page,Label("",15,"#FFFFFF",true));
        var picture = Add(page,new ImageView(this),1);
        var details = Add(page,Label("",13,"#CCD3DE"),0,8);
        var controls = Add(page,Stack(true),0,10);
        int request = 0;
        bool playing = false, closed = false;
        async void Frame(int direction)
        {
            int active = ++request;
            index = (index + direction + visible.Length)%visible.Length;
            var photo = visible[index];
            state = state with { Selected = photo.Path };
            title.Text = photo.Name;
            details.Text = photo.Details;
            try
            {
                var preview = await Task.Run(() => library.Create(photo.Path,2048));
                if (request != active || closed) return;
                using var frame = BitmapFactory.DecodeByteArray(preview.Png,0,preview.Png.Length);
                picture.SetImageBitmap(frame);
            }
            catch (Exception ex) { if (!closed) Notify(ex.Message); }
        }
        Add(controls,Btn("←",() => Frame(-1)),1);
        var play = Add(controls,Btn("▶",() => {},true),1,6);
        play.Click += (_,_) => { playing = !playing; play.Text = playing ? "Ⅱ" : "▶"; };
        Add(controls,Btn("→",() => Frame(1)),1,6);
        Add(controls,Btn("Закрыть",dialog.Dismiss),1.5f,6);
        dialog.SetContentView(page);
        dialog.DismissEvent += (_,_) =>
        {
            closed = true;
            try { Profile.Save(state); } catch (Exception ex) { Notify(ex.Message); }
        };
        dialog.Show();
        Frame(0);
        async Task AutoPlay()
        {
            while (!closed && !IsDestroyed)
            {
                await Task.Delay(state.Seconds*1000);
                if (!closed && playing && !IsDestroyed) Frame(1);
            }
        }
        _ = AutoPlay();
    }
}
