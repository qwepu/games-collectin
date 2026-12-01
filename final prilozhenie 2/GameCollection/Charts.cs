using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace GameCollection;

public record Slice(string Label, double Value, Color? Tint = null);

public static class Palette
{
    static readonly string[] Hex = { "#4F46E5", "#06B6D4", "#F59E0B", "#10B981", "#EF4444", "#8B5CF6", "#EC4899", "#84CC16", "#F97316", "#14B8A6" };
    public static Color At(int i) => ColorTranslator.FromHtml(Hex[i % Hex.Length]);
}

public abstract class ChartBase : Control
{
    protected List<Slice> Data = new();
    protected ChartBase() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Theme.Surface; Font = Theme.Base; }
    public void SetData(IEnumerable<Slice> d) { Data = d.ToList(); Invalidate(); }

    protected void Setup(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);
    }

    protected void Empty(Graphics g)
    {
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var br = new SolidBrush(Theme.Muted);
        g.DrawString("Пока нет данных", Theme.Base, br, ClientRectangle, sf);
    }

    public static StringFormat Ellipsis(StringAlignment h) => new(StringFormatFlags.NoWrap)
    { Alignment = h, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
}

// Кольцевая диаграмма с легендой
public class DonutChart : ChartBase
{
    public string CenterCaption = "всего";

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; Setup(g);
        double total = Data.Sum(d => d.Value);
        if (Data.Count == 0 || total <= 0) { Empty(g); return; }

        int size = Math.Min(Height - 8, (int)(Width * 0.46));
        if (size < 70) size = Math.Max(Math.Min(Height - 8, Width - 8), 20);
        var rect = new Rectangle(4, (Height - size) / 2, size, size);
        float th = size * 0.2f;
        var arc = Rectangle.Round(new RectangleF(rect.X + th / 2, rect.Y + th / 2, rect.Width - th, rect.Height - th));

        int nz = Data.Count(d => d.Value > 0);
        float start = -90;
        for (int i = 0; i < Data.Count; i++)
        {
            if (Data[i].Value <= 0) continue;
            float sweep = (float)(Data[i].Value / total * 360);
            using var pen = new Pen(Data[i].Tint ?? Palette.At(i), th);
            if (nz > 1) g.DrawArc(pen, arc, start + 1f, Math.Max(sweep - 2f, 0.5f));
            else g.DrawArc(pen, arc, start, 359.9f);
            start += sweep;
        }

        // Центр
        var center = new RectangleF(rect.X, rect.Y, rect.Width, rect.Height);
        using (var f = new Font("Segoe UI Semibold", size * 0.19f, GraphicsUnit.Pixel))
        using (var br = new SolidBrush(Theme.Ink))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString(total.ToString("0"), f, br, new RectangleF(center.X, center.Y + size * 0.26f, center.Width, size * 0.28f), sf);
        using (var f = new Font("Segoe UI", size * 0.09f, GraphicsUnit.Pixel))
        using (var br = new SolidBrush(Theme.Muted))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center })
            g.DrawString(CenterCaption, f, br, new RectangleF(center.X, center.Y + size * 0.55f, center.Width, size * 0.15f), sf);

        // Легенда
        int x0 = rect.Right + 24, rowH = 28, valW = 78;
        int rows = Math.Max(1, Math.Min(Data.Count, (Height - 8) / rowH));
        int y0 = (Height - rows * rowH) / 2;
        int availW = Width - x0 - 6;
        if (availW < 80) return;
        for (int i = 0; i < rows; i++)
        {
            int y = y0 + i * rowH;
            using (var dot = new SolidBrush(Data[i].Tint ?? Palette.At(i)))
            using (var path = Gfx.RoundRect(new RectangleF(x0, y + rowH / 2 - 5, 10, 10), 3))
                g.FillPath(dot, path);
            using (var br = new SolidBrush(Theme.Ink))
            using (var sf = Ellipsis(StringAlignment.Near))
                g.DrawString(Data[i].Label, Theme.Base, br, new RectangleF(x0 + 18, y, availW - 18 - valW, rowH), sf);
            using (var br = new SolidBrush(Theme.Muted))
            using (var sf = Ellipsis(StringAlignment.Far))
                g.DrawString($"{Data[i].Value:0}  ·  {Data[i].Value / total * 100:0}%", Theme.Small, br,
                    new RectangleF(x0 + availW - valW, y, valW, rowH), sf);
        }
    }
}

// Горизонтальные полосы
public class BarChart : ChartBase
{
    public double? Max;
    public bool Multicolor;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; Setup(g);
        if (Data.Count == 0) { Empty(g); return; }
        int n = Math.Max(1, Math.Min(Data.Count, (Height - 4) / 26));
        int rowH = Math.Min(38, (Height - 4) / n);
        int labelW = (int)Math.Min(190, Width * 0.34), valW = 48;
        int trackX = labelW + 8, trackW = Width - trackX - valW - 4;
        if (trackW < 30) return;
        double max = Max ?? Data.Take(n).Max(d => d.Value);
        if (max <= 0) max = 1;

        for (int i = 0; i < n; i++)
        {
            int y = 2 + i * rowH;
            using (var br = new SolidBrush(Theme.Ink))
            using (var sf = Ellipsis(StringAlignment.Near))
                g.DrawString(Data[i].Label, Theme.Base, br, new RectangleF(0, y, labelW, rowH), sf);

            var track = new RectangleF(trackX, y + rowH / 2f - 6, trackW, 12);
            using (var tb = new SolidBrush(Color.FromArgb(238, 240, 244)))
            using (var tp = Gfx.RoundRect(track, 6)) g.FillPath(tb, tp);

            float w = Math.Max(10, (float)(Data[i].Value / max * trackW));
            if (w > trackW) w = trackW;
            var bar = new RectangleF(trackX, track.Y, w, 12);
            var c1 = Data[i].Tint ?? (Multicolor ? Palette.At(i) : Theme.Accent);
            var c2 = ControlPaint.Light(c1, 0.35f);
            using (var bb = new LinearGradientBrush(bar, c1, c2, 0f))
            using (var bp = Gfx.RoundRect(bar, 6)) g.FillPath(bb, bp);

            using (var br = new SolidBrush(Theme.Ink))
            using (var sf = Ellipsis(StringAlignment.Far))
                g.DrawString(Data[i].Value.ToString("0.#"), Theme.Bold, br, new RectangleF(Width - valW, y, valW, rowH), sf);
        }
    }
}

// Вертикальные столбцы
public class ColumnChart : ChartBase
{
    public double? Max;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; Setup(g);
        if (Data.Count == 0) { Empty(g); return; }
        var plot = new Rectangle(6, 24, Width - 12, Height - 24 - 28);
        if (plot.Width < 40 || plot.Height < 40) return;
        double max = Max ?? Data.Max(d => d.Value);
        if (max <= 0) max = 1;

        using (var gp = new Pen(Color.FromArgb(236, 238, 242)))
            for (int k = 0; k <= 3; k++)
            {
                float y = plot.Bottom - plot.Height * k / 3f;
                g.DrawLine(gp, plot.Left, y, plot.Right, y);
            }

        float slot = (float)plot.Width / Data.Count;
        float bw = Math.Min(slot * 0.62f, 46f);
        for (int i = 0; i < Data.Count; i++)
        {
            float x = plot.Left + slot * i + (slot - bw) / 2;
            float h = (float)(Data[i].Value / max * plot.Height);
            if (Data[i].Value > 0) h = Math.Max(h, 6);

            if (h >= 1)
            {
                var bar = new RectangleF(x, plot.Bottom - h, bw, h);
                var c1 = Data[i].Tint ?? Theme.Accent;
                using (var bb = new LinearGradientBrush(new RectangleF(bar.X, bar.Y - 1, bar.Width, bar.Height + 2), ControlPaint.Light(c1, 0.4f), c1, 90f))
                using (var bp = Gfx.RoundRect(bar, Math.Min(7, bw / 2))) g.FillPath(bb, bp);
                using (var br = new SolidBrush(Theme.Ink))
                using (var sf = Ellipsis(StringAlignment.Center))
                    g.DrawString(Data[i].Value.ToString("0.#"), Theme.Small, br, new RectangleF(x - slot / 2 + bw / 2, bar.Y - 20, slot, 18), sf);
            }
            using (var br = new SolidBrush(Theme.Muted))
            using (var sf = Ellipsis(StringAlignment.Center))
                g.DrawString(Data[i].Label, Theme.Small, br, new RectangleF(x - slot / 2 + bw / 2, plot.Bottom + 6, slot, 20), sf);
        }
    }
}

// Карточка с числом (KPI)
public class KpiCard : Control
{
    readonly string title, value, sub; readonly Color color;
    public KpiCard(string title, string value, string sub, string hex)
    {
        this.title = title; this.value = value; this.sub = sub; color = ColorTranslator.FromHtml(hex);
        Size = new Size(200, 108); Margin = new Padding(0, 0, 16, 16); DoubleBuffered = true; BackColor = Theme.Surface;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Theme.Surface);
        using (var pen = new Pen(Theme.Border)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        using (var br = new SolidBrush(color)) g.FillRectangle(br, 0, 0, 5, Height);
        using (var br = new SolidBrush(Theme.Muted)) g.DrawString(title, Theme.Small, br, 20, 14);
        using (var f = new Font("Segoe UI Semibold", 24f, GraphicsUnit.Pixel))
        using (var br = new SolidBrush(Theme.Ink)) g.DrawString(value, f, br, 18, 36);
        using (var br = new SolidBrush(color))
        using (var sf = ChartBase.Ellipsis(StringAlignment.Near))
            g.DrawString(sub, Theme.Small, br, new RectangleF(20, 78, Width - 28, 20), sf);
    }
}

// Белая карточка с заголовком и диаграммой внутри
public class ChartCard : Panel
{
    public ChartCard(string title, Control chart, int height = 300)
    {
        BackColor = Theme.Surface; Height = height; Width = 480; Margin = new Padding(0, 0, 16, 16);
        Padding = new Padding(16, 50, 16, 14);
        chart.Dock = DockStyle.Fill;
        Controls.Add(chart);
        Controls.Add(new Label { Text = title, Font = Theme.Bold, AutoSize = true, Location = new Point(16, 16), ForeColor = Theme.Ink });
        Paint += (s, e) => { using var p = new Pen(Theme.Border); e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1); };
    }
}
