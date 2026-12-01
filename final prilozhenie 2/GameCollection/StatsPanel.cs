using System.Data;

namespace GameCollection;

// Дашборд статистики: «Моя статистика» (для всех) и «Статистика каталога» (менеджер / администратор)
public class StatsPanel : UserControl, IReload
{
    readonly FlowLayoutPanel flow = new() { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true, BackColor = Theme.Bg };
    readonly Button btnMine, btnAll;
    bool global;

    static readonly Dictionary<string, Color> StatusTint = new()
    {
        ["planned"] = ColorTranslator.FromHtml("#9CA3AF"), ["playing"] = ColorTranslator.FromHtml("#2563EB"),
        ["completed"] = ColorTranslator.FromHtml("#16A34A"), ["dropped"] = ColorTranslator.FromHtml("#DC2626")
    };
    static readonly Dictionary<string, Color> SugTint = new()
    {
        ["new"] = ColorTranslator.FromHtml("#F59E0B"), ["accepted"] = ColorTranslator.FromHtml("#16A34A"),
        ["rejected"] = ColorTranslator.FromHtml("#DC2626"), ["received"] = ColorTranslator.FromHtml("#2563EB")
    };
    static readonly Dictionary<string, string> RoleNames = new()
    { ["admin"] = "Администраторы", ["manager"] = "Менеджеры", ["user"] = "Пользователи" };

    public StatsPanel()
    {
        Dock = DockStyle.Fill; BackColor = Theme.Bg; Font = Theme.Base;
        Controls.Add(flow);
        btnMine = Theme.MakeButton("Моя статистика", Kind.Primary, () => Switch(false));
        btnAll = Theme.MakeButton("Статистика каталога", Kind.Secondary, () => Switch(true));
        if (Session.IsManager)
        {
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 12) };
            top.Controls.Add(btnMine); top.Controls.Add(btnAll);
            Controls.Add(top);
        }
        flow.SizeChanged += (s, e) => Relayout();
        Reload();
    }

    void Switch(bool g)
    {
        global = g;
        Style(btnMine, !g); Style(btnAll, g);
        Reload();
    }

    static void Style(Button b, bool active)
    {
        b.BackColor = active ? Theme.Accent : Theme.Surface;
        b.ForeColor = active ? Color.White : Theme.Ink;
        b.FlatAppearance.BorderSize = active ? 0 : 1;
        b.FlatAppearance.MouseOverBackColor = active ? Theme.AccentHover : Theme.Hover;
    }

    public void Reload() => Ui.Try(() =>
    {
        flow.SuspendLayout();
        while (flow.Controls.Count > 0) { var c = flow.Controls[0]; flow.Controls.RemoveAt(0); c.Dispose(); }
        if (global) BuildGlobal(); else BuildMine();
        flow.ResumeLayout();
        Relayout();
    });

    void Relayout()
    {
        int avail = flow.ClientSize.Width - 6;
        var kpis = flow.Controls.OfType<KpiCard>().ToList();
        if (kpis.Count > 0)
        {
            int w = (avail - 16 * kpis.Count) / kpis.Count;
            foreach (var k in kpis) k.Width = Math.Max(w, 170);
        }
        int cw = Math.Max(420, (avail - 32) / 2);
        foreach (var c in flow.Controls.OfType<ChartCard>()) c.Width = cw;
    }

    // ---------- помощники ----------
    static List<Slice> Slices(string sql, (string, object)[] ps = null, Dictionary<string, string> names = null, Dictionary<string, Color> tints = null)
    {
        var dt = Db.Query(sql, ps ?? Array.Empty<(string, object)>());
        var list = new List<Slice>();
        foreach (DataRow r in dt.Rows)
        {
            string key = Convert.ToString(r[0]);
            string label = names != null && names.TryGetValue(key, out var n) ? n : key;
            Color? tint = tints != null && tints.TryGetValue(key, out var c) ? c : null;
            list.Add(new Slice(label, Convert.ToDouble(r[1]), tint));
        }
        return list;
    }

    static string Num(string sql, params (string, object)[] ps)
    {
        var v = Db.Scalar(sql, ps);
        return v == null ? "—" : Convert.ToDecimal(v).ToString("0.#");
    }

    void Kpi(string title, string value, string sub, string hex) => flow.Controls.Add(new KpiCard(title, value, sub, hex));
    void Chart(string title, Control chart, int h = 300) => flow.Controls.Add(new ChartCard(title, chart, h));
    static DonutChart Donut(List<Slice> d, string caption = "всего") { var c = new DonutChart { CenterCaption = caption }; c.SetData(d); return c; }
    static BarChart Bars(List<Slice> d, double? max = null, bool multi = false) { var c = new BarChart { Max = max, Multicolor = multi }; c.SetData(d); return c; }
    static ColumnChart Columns(List<Slice> d, double? max = null) { var c = new ColumnChart { Max = max }; c.SetData(d); return c; }

    // ---------- Моя статистика ----------
    void BuildMine()
    {
        var u = ("u", (object)Session.UserId);
        Kpi("Игр в коллекции", Num("select count(*) from user_games where user_id=@u", u), "всего", "#4F46E5");
        Kpi("Пройдено", Num("select count(*) from user_games where user_id=@u and status='completed'", u), "завершённых игр", "#16A34A");
        Kpi("Играю сейчас", Num("select count(*) from user_games where user_id=@u and status='playing'", u), "в процессе", "#2563EB");
        Kpi("Средняя оценка", Num("select round(avg(rating),1) from user_games where user_id=@u and rating is not null", u), "ваши оценки, из 10", "#F59E0B");

        Chart("Статусы игр", Donut(Slices("select status, count(*) from user_games where user_id=@u group by status order by 2 desc",
            new[] { u }, Ui.Statuses, StatusTint), "игр"));
        Chart("Любимые жанры", Bars(Slices(@"select ge.name, count(*) from user_games ug join games g on g.id=ug.game_id
            join genres ge on ge.id=g.genre_id where ug.user_id=@u group by ge.name order by 2 desc, 1 limit 8", new[] { u }), null, true));

        var dist = Db.Query("select rating::int, count(*) from user_games where user_id=@u and rating is not null group by 1", u)
            .Rows.Cast<DataRow>().ToDictionary(r => Convert.ToInt32(r[0]), r => Convert.ToDouble(r[1]));
        Chart("Как вы оцениваете игры", Columns(Enumerable.Range(1, 10).Select(i => new Slice(i.ToString(), dist.TryGetValue(i, out var v) ? v : 0)).ToList()));

        Chart("Лучшие игры по вашим оценкам", Bars(Slices(@"select g.title, ug.rating from user_games ug join games g on g.id=ug.game_id
            where ug.user_id=@u and ug.rating is not null order by ug.rating desc, g.title limit 8", new[] { u }), 10));
    }

    // ---------- Статистика каталога ----------
    void BuildGlobal()
    {
        Kpi("Игр в каталоге", Num("select count(*) from games"), "всего", "#4F46E5");
        Kpi("Пользователей", Num("select count(*) from users"), "зарегистрировано", "#06B6D4");
        Kpi("Записей в коллекциях", Num("select count(*) from user_games"), "игр у пользователей", "#10B981");
        Kpi("Новых предложений", Num("select count(*) from game_suggestions where status='new'"), "ждут решения", "#F59E0B");
        Kpi("Средняя оценка", Num("select round(avg(rating),1) from user_games where rating is not null"), "по всем играм, из 10", "#EF4444");

        Chart("Игры по жанрам", Bars(Slices(@"select ge.name, count(g.id) from genres ge left join games g on g.genre_id=ge.id
            group by ge.name order by 2 desc, 1 limit 8"), null, true));
        Chart("Игры по платформам", Donut(Slices(@"select p.name, count(g.id) from platforms p left join games g on g.platform_id=p.id
            group by p.name having count(g.id) > 0 order by 2 desc"), "игр"));
        Chart("Игры по десятилетиям выпуска", Columns(Slices(@"select (release_year/10*10)::text || '-е', count(*) from games
            where release_year is not null group by release_year/10*10 order by release_year/10*10")));
        Chart("Топ по средней оценке", Bars(Slices(@"select g.title, round(avg(ug.rating),1) from user_games ug join games g on g.id=ug.game_id
            where ug.rating is not null group by g.id, g.title order by 2 desc, count(*) desc, g.title limit 8"), 10));
        Chart("Самые популярные игры (в коллекциях)", Bars(Slices(@"select g.title, count(*) from user_games ug join games g on g.id=ug.game_id
            group by g.id, g.title order by 2 desc, g.title limit 8"), null, true));
        Chart("Статусы игр у пользователей", Donut(Slices("select status, count(*) from user_games group by status order by 2 desc",
            null, Ui.Statuses, StatusTint), "записей"));
        Chart("Предложения игр по статусам", Donut(Slices("select status, count(*) from game_suggestions group by status order by 2 desc",
            null, Ui.SugStatuses, SugTint), "предложений"));
        Chart("Пользователи по ролям", Donut(Slices(@"select r.name, count(u.id) from roles r left join users u on u.role_id=r.id
            group by r.name order by 2 desc", null, RoleNames), "аккаунтов"));
    }
}
