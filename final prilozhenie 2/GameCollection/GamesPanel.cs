using System.Data;

namespace GameCollection;

public class GamesPanel : ListPanel
{
    const int GalleryLimit = 60;

    readonly TextBox tbSearch = new() { PlaceholderText = "Название или описание…" };
    readonly ComboBox cbGenre = Ui.Lookup("select id, name from genres order by name", true);
    readonly ComboBox cbPlat = Ui.Lookup("select id, name from platforms order by name", true);
    readonly NumericUpDown nudFrom = new() { Minimum = 0, Maximum = 2100 };
    readonly NumericUpDown nudTo = new() { Minimum = 0, Maximum = 2100 };
    readonly ComboBox cbSort1, cbSort2;
    readonly CheckBox chkDesc = DescBox();
    readonly GalleryView gallery = new();
    readonly GameCard card = new();
    readonly Button btnView;
    bool galleryMode = true;

    static readonly Dictionary<string, string> Sorts = new()
    {
        ["Id"] = "g.id", ["Название"] = "g.title", ["Жанр"] = "ge.name", ["Платформа"] = "p.name",
        ["Год"] = "g.release_year", ["Ср. оценка"] = "r.avgr"
    };

    public GamesPanel()
    {
        cbSort1 = SortCombo(Sorts.Keys, false, 1);
        cbSort2 = SortCombo(Sorts.Keys, true, 0);
        AddFilter("Поиск", tbSearch, 230);
        AddFilter("Жанр", cbGenre);
        AddFilter("Платформа", cbPlat);
        AddFilter("Год от (0 — любой)", nudFrom, 110);
        AddFilter("Год до (0 — любой)", nudTo, 110);
        AddFilter("Сортировать по", cbSort1, 140);
        AddFilter("затем по", cbSort2, 140);
        AddFilter(" ", chkDesc);

        AddAction("＋  В мою коллекцию", Kind.Primary, AddToCollection);
        btnView = AddAction("☰  Таблица", Kind.Secondary, ToggleView);
        if (Session.IsManager)
        {
            AddAction("Добавить игру", Kind.Secondary, Add);
            AddAction("Изменить", Kind.Secondary, Edit);
            AddAction("Удалить", Kind.Danger, Delete);
            AddAction("Постеры из папки…", Kind.Secondary, ImportPosters);
            AddAction("Excel: каталог", Kind.Secondary, () => Ui.Export(QueryData(false), "Каталог"));
            AddAction("Excel: по жанрам", Kind.Secondary, GenreReport);
        }

        SetSide(card, 300);
        Grid.SelectionChanged += (s, e) => { if (!galleryMode) card.Queue(Ui.SelectedId(Grid)); };
        gallery.SelectedChanged += id => card.Queue(id);
        gallery.Open += () => Ui.Try(OnOpen);
        Host.Controls.Clear(); Host.Controls.Add(gallery);   // по умолчанию — галерея постеров
        Start();
    }

    void ToggleView()
    {
        galleryMode = !galleryMode;
        btnView.Text = galleryMode ? "☰  Таблица" : "▦  Постеры";
        Host.Controls.Clear(); Host.Controls.Add(galleryMode ? gallery : Grid);
        Reload();
    }

    protected override void ResetFilters()
    {
        tbSearch.Clear(); cbGenre.SelectedIndex = 0; cbPlat.SelectedIndex = 0; nudFrom.Value = 0; nudTo.Value = 0;
        cbSort1.SelectedIndex = 1; cbSort2.SelectedIndex = 0; chkDesc.Checked = false;
    }

    protected override void OnOpen() { if (Session.IsManager) Edit(); }
    protected override int? CurrentId() => galleryMode ? gallery.SelectedId : base.CurrentId();
    protected override void Bind(DataTable dt) { if (galleryMode) gallery.SetItems(dt); else base.Bind(dt); }
    protected override string CountText(DataTable dt) =>
        galleryMode && dt.Rows.Count >= GalleryLimit
            ? $"Показаны первые {GalleryLimit} игр — уточните поиск или переключитесь на таблицу"
            : base.CountText(dt);

    protected override DataTable Query() => QueryData(galleryMode);

    DataTable QueryData(bool forGallery)
    {
        string order = BuildOrder(Sorts, cbSort1, cbSort2, chkDesc, "g.id");
        string extra = forGallery ? ", g.poster as \"poster\"" : "";
        string limit = forGallery ? " limit " + GalleryLimit : "";
        return Db.Query($@"
            select g.id as ""Id"", g.title as ""Название"", ge.name as ""Жанр"", p.name as ""Платформа"",
                   g.release_year as ""Год"", r.avgr as ""Ср. оценка"", g.description as ""Описание""{extra}
            from games g
            join genres ge on ge.id = g.genre_id
            join platforms p on p.id = g.platform_id
            left join lateral (select round(avg(ug.rating), 1) as avgr from user_games ug where ug.game_id = g.id) r on true
            where (@t = '' or g.title ilike '%' || @t || '%' or coalesce(g.description, '') ilike '%' || @t || '%')
              and (@g = 0 or g.genre_id = @g)
              and (@p = 0 or g.platform_id = @p)
              and (@y1 = 0 or g.release_year >= @y1)
              and (@y2 = 0 or g.release_year <= @y2)
            order by {order}{limit}",
            ("t", Ui.Like(tbSearch.Text.Trim())), ("g", Ui.Sel(cbGenre)), ("p", Ui.Sel(cbPlat)),
            ("y1", (int)nudFrom.Value), ("y2", (int)nudTo.Value));
    }

    void Add()
    {
        using var f = new GameForm("Новая игра", checkDuplicates: true, withPoster: true);
        if (f.ShowDialog() != DialogResult.OK) return;
        Db.Exec("insert into games(title, genre_id, platform_id, release_year, description, poster) values (@t,@g,@p,@y,@d,@po)",
            ("t", f.GameTitle), ("g", f.GenreId), ("p", f.PlatformId), ("y", f.Year), ("d", f.Description), ("po", (object)f.Poster));
        Ui.Toast("Игра добавлена в каталог");
        Reload();
    }

    void Edit()
    {
        var id = Pick("игру"); if (id == null) return;
        var r = Db.Query("select * from games where id = @i", ("i", id.Value));
        if (r.Rows.Count == 0) { Ui.Error("Запись не найдена (возможно, её уже удалили)."); Reload(); return; }
        var row = r.Rows[0];
        using var f = new GameForm("Изменение игры", id, (string)row["title"], Convert.ToInt32(row["genre_id"]),
            Convert.ToInt32(row["platform_id"]), Ui.IntOrNull(row["release_year"]), row["description"] as string ?? "",
            true, row["poster"] as byte[], true);
        if (f.ShowDialog() != DialogResult.OK) return;

        var ps = new List<(string, object)>
        { ("t", f.GameTitle), ("g", f.GenreId), ("p", f.PlatformId), ("y", f.Year), ("d", f.Description), ("i", id.Value) };
        string sql = "update games set title=@t, genre_id=@g, platform_id=@p, release_year=@y, description=@d";
        if (f.PosterChanged) { sql += ", poster=@po"; ps.Add(("po", (object)f.Poster)); }
        Db.Exec(sql + " where id=@i", ps.ToArray());
        PosterUtil.Invalidate(id.Value);
        card.Queue(id);
        Ui.Toast("Изменения сохранены");
        Reload();
    }

    void Delete()
    {
        var id = Pick("игру"); if (id == null) return;
        if (!Ui.Confirm("Удалить игру из каталога?\nОна также исчезнет из коллекций пользователей.")) return;
        Db.Exec("delete from games where id = @i", ("i", id.Value));
        PosterUtil.Invalidate(id.Value);
        Ui.Toast("Игра удалена");
        Reload();
    }

    void AddToCollection()
    {
        var id = Pick("игру"); if (id == null) return;
        int n = Db.Exec(@"insert into user_games(user_id, game_id) values (@u, @g)
                          on conflict (user_id, game_id) do nothing", ("u", Session.UserId), ("g", id.Value));
        if (n == 0) Ui.Info("Эта игра уже есть в вашей коллекции.");
        else Ui.Toast("Игра добавлена в вашу коллекцию (статус «В планах»)");
    }

    // Массовая загрузка: имя файла = Id игры (12.jpg) или её название (Portal 2.png)
    void ImportPosters()
    {
        using var fb = new FolderBrowserDialog { Description = "Папка с картинками. Имя файла = Id игры (12.jpg) или её название (Portal 2.png)" };
        if (fb.ShowDialog() != DialogResult.OK) return;
        string[] ext = { ".jpg", ".jpeg", ".png", ".bmp", ".gif" };
        int ok = 0, skipped = 0;
        foreach (var file in Directory.EnumerateFiles(fb.SelectedPath).Where(f => ext.Contains(Path.GetExtension(f).ToLower())))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            object gid = int.TryParse(name, out var n)
                ? Db.Scalar("select id from games where id = @i", ("i", n))
                : Db.Scalar("select id from games where lower(title) = lower(@t) order by id limit 1", ("t", name));
            if (gid == null) { skipped++; continue; }
            try
            {
                var bytes = PosterUtil.FromFile(file);
                Db.Exec("update games set poster = @p where id = @i", ("p", (object)bytes), ("i", Convert.ToInt32(gid)));
                PosterUtil.Invalidate(Convert.ToInt32(gid));
                ok++;
            }
            catch { skipped++; }
        }
        Ui.Toast($"Постеров загружено: {ok}, пропущено: {skipped}");
        Reload();
    }

    void GenreReport() => Ui.Export(Db.Query(@"
        select ge.name as ""Жанр"", count(g.id) as ""Количество игр""
        from genres ge left join games g on g.genre_id = ge.id
        group by ge.name order by 2 desc, 1"), "Жанры");
}
