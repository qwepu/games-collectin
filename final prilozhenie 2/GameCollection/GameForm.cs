namespace GameCollection;

// Форма игры / предложения игры. Id отображается, но не редактируется.
public class GameForm : BaseDialog
{
    readonly TextBox tbTitle = new() { MaxLength = 100, PlaceholderText = "Например: The Witcher 3" };
    readonly ComboBox cbGenre, cbPlat;
    readonly NumericUpDown nudYear = new() { Minimum = 1950, Maximum = 2100 };
    readonly TextBox tbDesc = new() { Multiline = true, Height = 90, ScrollBars = ScrollBars.Vertical };
    readonly PosterBox pb = new() { Size = new Size(120, 173) };
    readonly int? id;
    readonly bool checkDup;
    byte[] poster;
    public bool PosterChanged { get; private set; }

    public string GameTitle => tbTitle.Text.Trim();
    public int GenreId => Ui.Sel(cbGenre);
    public int PlatformId => Ui.Sel(cbPlat);
    public int Year => (int)nudYear.Value;
    public string Description => tbDesc.Text.Trim();
    public byte[] Poster => poster;

    public GameForm(string caption, int? id = null, string title = "", int genre = 0, int plat = 0,
                    int? year = null, string desc = "", bool checkDuplicates = false,
                    byte[] poster = null, bool withPoster = false) : base(caption)
    {
        this.id = id; checkDup = checkDuplicates; this.poster = poster;
        cbGenre = Ui.Lookup("select id, name from genres order by name", false);
        cbPlat = Ui.Lookup("select id, name from platforms order by name", false);
        if (genre != 0) cbGenre.SelectedValue = genre;
        if (plat != 0) cbPlat.SelectedValue = plat;
        tbTitle.Text = title; tbDesc.Text = desc;
        nudYear.Value = Math.Clamp(year ?? DateTime.Now.Year, 1950, 2100);

        if (id != null) AddRow("Id", IdBox(id.Value), 100);
        AddRow("Название *", tbTitle);
        AddRow("Жанр *", cbGenre);
        AddRow("Платформа *", cbPlat);
        AddRow("Год выпуска *", nudYear, 100);
        AddRow("Описание", tbDesc);

        if (withPoster)
        {
            var btnPick = Theme.MakeButton("Выбрать файл…", Kind.Secondary, ChoosePoster);
            var btnClear = Theme.MakeButton("Убрать", Kind.Secondary, () => { this.poster = null; PosterChanged = true; RefreshPreview(); });
            btnPick.Margin = btnClear.Margin = new Padding(0, 0, 0, 8);
            var hint = new Label { Text = "JPG, PNG, BMP, GIF.\nМожно перетащить файл\nпрямо на постер.", ForeColor = Theme.Muted, Font = Theme.Small, AutoSize = true };
            var side = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(12, 0, 0, 0) };
            side.Controls.Add(btnPick); side.Controls.Add(btnClear); side.Controls.Add(hint);
            var row = new FlowLayoutPanel { Height = 185 };
            row.Controls.Add(pb); row.Controls.Add(side);

            pb.AllowDrop = true;
            pb.DragEnter += (s, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            pb.DragDrop += (s, e) =>
            {
                if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0) SetPoster(files[0]);
            };
            tbTitle.TextChanged += (s, e) => { if (this.poster == null) RefreshPreview(); };
            cbGenre.SelectedIndexChanged += (s, e) => { if (this.poster == null) RefreshPreview(); };
            AddRow("Постер", row);
            RefreshPreview();
        }
    }

    void ChoosePoster()
    {
        using var d = new OpenFileDialog { Filter = "Изображения|*.jpg;*.jpeg;*.png;*.bmp;*.gif|Все файлы|*.*", Title = "Выберите постер" };
        if (d.ShowDialog(this) == DialogResult.OK) SetPoster(d.FileName);
    }

    void SetPoster(string path)
    {
        try { poster = PosterUtil.FromFile(path); PosterChanged = true; RefreshPreview(); }
        catch (Exception ex) { Ui.Error(Db.Explain(ex)); }
    }

    void RefreshPreview()
    {
        var old = pb.Img;
        pb.Img = PosterUtil.Full(poster, GameTitle.Length == 0 ? "Название игры" : GameTitle, cbGenre.Text);
        old?.Dispose(); pb.Invalidate();
    }

    protected override string Check()
    {
        if (GameTitle.Length == 0) { tbTitle.Focus(); return "Введите название игры — это обязательное поле."; }
        if (GenreId == 0) { cbGenre.Focus(); return "Выберите жанр из списка."; }
        if (PlatformId == 0) { cbPlat.Focus(); return "Выберите платформу из списка."; }
        if (checkDup && Db.Scalar("select 1 from games where lower(title) = lower(@t) and platform_id = @p and id <> @i",
                ("t", GameTitle), ("p", PlatformId), ("i", id ?? 0)) != null)
        { tbTitle.Focus(); return "Игра с таким названием на этой платформе уже есть в каталоге."; }
        return null;
    }
}
