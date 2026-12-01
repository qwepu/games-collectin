using System.Data;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace GameCollection;

public static class Gfx
{
    public static GraphicsPath RoundRect(RectangleF r, float rad)
    {
        var p = new GraphicsPath(); float d = Math.Max(rad * 2, 0.1f);
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
}

public static class PosterUtil
{
    public const int W = 360, H = 520;           // хранимый размер постера (2:3)
    const int TW = 180, TH = 260;                // миниатюра для галереи
    static readonly Dictionary<int, Image> thumbs = new();

    static readonly (string a, string b)[] Grads =
    {
        ("#4F46E5", "#7C3AED"), ("#0EA5E9", "#2563EB"), ("#F59E0B", "#EF4444"), ("#10B981", "#059669"),
        ("#EC4899", "#8B5CF6"), ("#14B8A6", "#0EA5E9"), ("#F97316", "#DB2777"), ("#6366F1", "#06B6D4")
    };

    // Файл -> уменьшенный JPEG 360x520 (обрезка по центру) для хранения в БД
    public static byte[] FromFile(string path)
    {
        if (new FileInfo(path).Length > 20 * 1024 * 1024)
            throw new InvalidOperationException("Файл слишком большой (максимум 20 МБ).");
        try
        {
            using var src = Image.FromFile(path);
            double target = (double)W / H, sr = (double)src.Width / src.Height;
            Rectangle crop = sr > target
                ? new Rectangle((src.Width - (int)(src.Height * target)) / 2, 0, (int)(src.Height * target), src.Height)
                : new Rectangle(0, (src.Height - (int)(src.Width / target)) / 2, src.Width, (int)(src.Width / target));
            using var bmp = new Bitmap(W, H);
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(src, new Rectangle(0, 0, W, H), crop, GraphicsUnit.Pixel);
            }
            using var ms = new MemoryStream();
            var enc = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using var ep = new EncoderParameters(1);
            ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 85L);
            bmp.Save(ms, enc, ep);
            return ms.ToArray();
        }
        catch (Exception ex) when (ex is OutOfMemoryException || ex is ArgumentException)
        {
            throw new InvalidOperationException("Не удалось открыть изображение. Выберите файл JPG, PNG, BMP или GIF.");
        }
    }

    static Bitmap Decode(byte[] b)
    {
        using var ms = new MemoryStream(b);
        using var img = Image.FromStream(ms);
        return new Bitmap(img);
    }

    // Полноразмерная картинка для карточки (постер или сгенерированная заглушка)
    public static Image Full(byte[] bytes, string title, string genre)
    {
        if (bytes != null && bytes.Length > 0)
            try { return Decode(bytes); } catch { }
        var bmp = new Bitmap(W, H);
        using var g = Graphics.FromImage(bmp);
        DrawPlaceholder(g, new Rectangle(0, 0, W, H), title, genre);
        return bmp;
    }

    // Миниатюра для галереи (кешируется)
    public static Image Thumb(int id, byte[] bytes, string title, string genre)
    {
        if (thumbs.TryGetValue(id, out var im)) return im;
        var bmp = new Bitmap(TW, TH);
        using (var g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            bool done = false;
            if (bytes != null && bytes.Length > 0)
                try { using var src = Decode(bytes); g.DrawImage(src, 0, 0, TW, TH); done = true; } catch { }
            if (!done) DrawPlaceholder(g, new Rectangle(0, 0, TW, TH), title, genre);
        }
        thumbs[id] = bmp;
        return bmp;
    }

    public static void Invalidate(int id) { if (thumbs.Remove(id, out var im)) im.Dispose(); }

    // Красивая заглушка: градиент по жанру, крупная буква и название
    public static void DrawPlaceholder(Graphics g, Rectangle r, string title, string genre)
    {
        var old = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.SetClip(r, CombineMode.Intersect);

        int h = 0; foreach (char c in genre ?? "") h = unchecked(h * 31 + c);
        var (a, b) = Grads[(h & 0x7fffffff) % Grads.Length];
        using (var br = new LinearGradientBrush(r, ColorTranslator.FromHtml(a), ColorTranslator.FromHtml(b), 55f))
            g.FillRectangle(br, r);
        using (var w = new SolidBrush(Color.FromArgb(30, 255, 255, 255)))
        {
            g.FillEllipse(w, r.X - r.Width / 3, r.Y + r.Height / 8, r.Width, r.Width);
            g.FillEllipse(w, r.X + r.Width / 2, r.Y - r.Width / 4, r.Width, r.Width);
        }

        string letter = string.IsNullOrWhiteSpace(title) ? "?" : title.Trim().Substring(0, 1).ToUpper();
        using (var f = new Font("Segoe UI", r.Width * 0.45f, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var br = new SolidBrush(Color.FromArgb(60, 255, 255, 255)))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString(letter, f, br, new RectangleF(r.X, r.Y + r.Height * 0.05f, r.Width, r.Height * 0.6f), sf);

        var bottom = new Rectangle(r.X, r.Y + (int)(r.Height * 0.55), r.Width, (int)(r.Height * 0.45) + 1);
        using (var br = new LinearGradientBrush(bottom, Color.FromArgb(0, 0, 0, 0), Color.FromArgb(160, 0, 0, 0), 90f))
            g.FillRectangle(br, bottom);

        using (var f = new Font("Segoe UI", Math.Max(9f, r.Width / 12f), FontStyle.Bold, GraphicsUnit.Pixel))
        using (var br = new SolidBrush(Color.White))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Far, Trimming = StringTrimming.EllipsisWord })
            g.DrawString(title ?? "", f, br, new RectangleF(r.X + r.Width * 0.08f, r.Y + r.Height * 0.62f, r.Width * 0.84f, r.Height * 0.33f), sf);

        using (var f = new Font("Segoe UI", Math.Max(8f, r.Width / 20f), FontStyle.Bold, GraphicsUnit.Pixel))
        using (var br = new SolidBrush(Color.FromArgb(225, 255, 255, 255)))
            g.DrawString((genre ?? "").ToUpper(), f, br, r.X + r.Width * 0.08f, r.Y + r.Height * 0.04f);
        g.Restore(old);
    }
}

// Картинка со скруглёнными углами
public class PosterBox : Control
{
    public Image Img;
    public PosterBox() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Theme.Surface; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.Clear(Parent?.BackColor ?? Theme.Surface);
        var r = new RectangleF(0, 0, Width - 1, Height - 1);
        using var path = Gfx.RoundRect(r, 12);
        g.SetClip(path);
        if (Img != null) g.DrawImage(Img, r);
        g.ResetClip();
        using var pen = new Pen(Theme.Border); g.DrawPath(pen, path);
    }
}

// Плитка игры в галерее
public class PosterTile : Control
{
    public int GameId; public string TitleText, Sub; public double? Avg; public Image Thumb;
    bool hover, selected;
    public bool Selected { get => selected; set { selected = value; Invalidate(); } }

    public PosterTile() { Size = new Size(184, 308); Margin = new Padding(6); DoubleBuffered = true; Cursor = Cursors.Hand; }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Parent?.BackColor ?? Theme.Bg);

        using (var path = Gfx.RoundRect(new RectangleF(1, 1, Width - 3, Height - 3), 12))
        {
            using (var br = new SolidBrush(selected ? Theme.Select : Theme.Surface)) g.FillPath(br, path);
            using (var pen = new Pen(selected ? Theme.Accent : hover ? Color.FromArgb(165, 180, 252) : Theme.Border, selected ? 2f : 1f))
                g.DrawPath(pen, path);
        }

        float pw = Width - 18, ph = pw * 260f / 180f;
        var pr = new RectangleF(9, 9, pw, ph);
        using (var pp = Gfx.RoundRect(pr, 8))
        {
            g.SetClip(pp);
            if (Thumb != null) g.DrawImage(Thumb, pr);
            g.ResetClip();
        }

        if (Avg != null)
        {
            string txt = "★ " + Avg.Value.ToString("0.0");
            var sz = g.MeasureString(txt, Theme.Small);
            var cr = new RectangleF(pr.Right - sz.Width - 14, pr.Y + 8, sz.Width + 6, 20);
            using var cp = Gfx.RoundRect(cr, 10);
            using (var cb = new SolidBrush(Color.FromArgb(200, 17, 24, 39))) g.FillPath(cb, cp);
            g.DrawString(txt, Theme.Small, Brushes.White, cr.X + 3, cr.Y + 2);
        }

        using (var br = new SolidBrush(Theme.Ink))
        using (var sf = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter })
            g.DrawString(TitleText, Theme.Bold, br, new RectangleF(10, pr.Bottom + 8, Width - 20, 22), sf);
        using (var br = new SolidBrush(Theme.Muted))
        using (var sf = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter })
            g.DrawString(Sub, Theme.Small, br, new RectangleF(10, pr.Bottom + 30, Width - 20, 18), sf);
    }
}

// Галерея постеров
public class GalleryView : FlowLayoutPanel
{
    public event Action<int?> SelectedChanged;
    public event Action Open;
    public int? SelectedId { get; private set; }
    PosterTile current;

    public GalleryView()
    {
        Dock = DockStyle.Fill; AutoScroll = true; WrapContents = true; FlowDirection = FlowDirection.LeftToRight;
        BackColor = Theme.HeaderBg; Padding = new Padding(8); DoubleBuffered = true;
    }

    // Колонки: 0 Id, 1 Название, 2 Жанр, 3 Платформа, 4 Год, 5 Ср. оценка, 6 Описание, "poster"
    public void SetItems(DataTable dt)
    {
        var keep = SelectedId;
        SuspendLayout();
        while (Controls.Count > 0) { var c = Controls[0]; Controls.RemoveAt(0); c.Dispose(); }
        current = null;
        PosterTile first = null, match = null;
        foreach (DataRow r in dt.Rows)
        {
            int id = Convert.ToInt32(r[0]);
            string title = Convert.ToString(r[1]), genre = Convert.ToString(r[2]);
            var t = new PosterTile
            {
                GameId = id, TitleText = title,
                Sub = genre + (r[4] is DBNull ? "" : "  ·  " + r[4]),
                Avg = r[5] is DBNull ? null : Convert.ToDouble(r[5]),
                Thumb = PosterUtil.Thumb(id, r["poster"] as byte[], title, genre)
            };
            t.Click += (s, e) => Choose((PosterTile)s);
            t.DoubleClick += (s, e) => Open?.Invoke();
            Controls.Add(t);
            first ??= t; if (keep == id) match = t;
        }
        ResumeLayout();
        Choose(match ?? first);
    }

    void Choose(PosterTile t)
    {
        if (current != null) current.Selected = false;
        current = t;
        if (t != null) t.Selected = true;
        SelectedId = t?.GameId;
        SelectedChanged?.Invoke(SelectedId);
        Focus();
    }
}

// Карточка выбранной игры: постер, рейтинг, описание
public class GameCard : Panel
{
    readonly PosterBox poster = new() { Size = new Size(252, 364), Margin = new Padding(0, 0, 0, 14) };
    readonly Label lblTitle = new() { Font = Theme.H2, AutoSize = true, MaximumSize = new Size(252, 0), Margin = new Padding(0, 0, 0, 4) };
    readonly Label lblMeta = new() { ForeColor = Theme.Muted, AutoSize = true, MaximumSize = new Size(252, 0), Margin = new Padding(0, 0, 0, 8) };
    readonly Label lblRating = new() { ForeColor = Theme.Warn, Font = Theme.Bold, AutoSize = true, MaximumSize = new Size(252, 0), Margin = new Padding(0, 0, 0, 2) };
    readonly Label lblOwners = new() { ForeColor = Theme.Muted, Font = Theme.Small, AutoSize = true, Margin = new Padding(0, 0, 0, 12) };
    readonly Label lblDesc = new() { AutoSize = true, MaximumSize = new Size(252, 0), ForeColor = Theme.Ink };
    readonly Label lblEmpty = new()
    { Text = "Выберите игру в списке, чтобы увидеть постер, оценку и описание.", ForeColor = Theme.Muted, AutoSize = true, MaximumSize = new Size(240, 0), Margin = new Padding(0, 40, 0, 0) };
    readonly System.Windows.Forms.Timer timer = new() { Interval = 150 };
    int? pending;

    public GameCard()
    {
        BackColor = Theme.Surface; Padding = new Padding(16); AutoScroll = true;
        var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Top };
        flow.Controls.AddRange(new Control[] { poster, lblTitle, lblMeta, lblRating, lblOwners, lblDesc, lblEmpty });
        Controls.Add(flow);
        SetVisible(false);
        timer.Tick += (s, e) => { timer.Stop(); Ui.Try(() => ShowGame(pending)); };
        Paint += (s, e) => { using var p = new Pen(Theme.Border); e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1); };
    }

    void SetVisible(bool has)
    {
        poster.Visible = lblTitle.Visible = lblMeta.Visible = lblRating.Visible = lblOwners.Visible = lblDesc.Visible = has;
        lblEmpty.Visible = !has;
    }

    // Небольшая задержка, чтобы не дёргать БД при быстром листании
    public void Queue(int? id) { pending = id; timer.Stop(); timer.Start(); }

    void ShowGame(int? id)
    {
        DataTable dt = null;
        if (id != null)
            dt = Db.Query(@"
                select g.title, ge.name as genre, p.name as platform, g.release_year, g.description, g.poster,
                       (select round(avg(rating), 1) from user_games where game_id = g.id) as avgr,
                       (select count(rating) from user_games where game_id = g.id) as rc,
                       (select count(*) from user_games where game_id = g.id) as owners
                from games g join genres ge on ge.id = g.genre_id join platforms p on p.id = g.platform_id
                where g.id = @i", ("i", id.Value));
        bool has = dt != null && dt.Rows.Count > 0;
        SetVisible(has);
        if (!has) return;

        var r = dt.Rows[0];
        string title = Convert.ToString(r["title"]), genre = Convert.ToString(r["genre"]);
        var old = poster.Img;
        poster.Img = PosterUtil.Full(r["poster"] as byte[], title, genre);
        old?.Dispose(); poster.Invalidate();

        lblTitle.Text = title;
        lblMeta.Text = genre + "  ·  " + r["platform"] + (r["release_year"] is DBNull ? "" : "  ·  " + r["release_year"]);
        if (r["avgr"] is DBNull) { lblRating.Text = "Пока нет оценок"; lblRating.ForeColor = Theme.Muted; }
        else
        {
            double avg = Convert.ToDouble(r["avgr"]);
            int stars = (int)Math.Round(avg / 2);
            lblRating.ForeColor = Theme.Warn;
            lblRating.Text = new string('★', stars) + new string('☆', 5 - stars) + $"  {avg:0.0} / 10";
        }
        lblOwners.Text = $"Оценок: {r["rc"]}  ·  В коллекциях: {r["owners"]}";
        lblDesc.Text = r["description"] is DBNull || string.IsNullOrWhiteSpace((string)r["description"]) ? "Описание отсутствует." : (string)r["description"];
    }
}
