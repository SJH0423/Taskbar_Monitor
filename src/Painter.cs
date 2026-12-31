// 두 줄 그리기 — CPU 줄 · GPU 줄, 항목은 온도 · 사용률 · 클럭 · 전력 · 팬 · 메모리
// 치수는 화면 배율 100% 기준 픽셀이고 배율을 곱해 쓴다
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;

sealed class Painter : IDisposable
{
    const float NumberPx = 14f, UnitPx = 9.5f, IconPx = 16f;
    const float Pad = 4f, IconGap = 6f, ColumnGap = 9f, UnitGap = 1.5f, RowPx = 21f;
    const string Missing = "–";

    // 색이 바뀌는 기준
    const double Warm = 0.75, Hot = 0.85, Critical = 0.92;  // 온도 · 전력: 한계 대비
    const double BusyLoad = 70, FullLoad = 90;              // 사용률 %

    // 칸 폭은 가장 넓은 경우로 고정한다 — 숫자가 바뀔 때 흔들리지 않게
    static readonly string[][] Widest =
    {
        new[] { "100", "°C" }, new[] { "100", "%" }, new[] { "5.55", "GHz" },
        new[] { "555", "W" }, new[] { "5555", "RPM" }, new[] { "55.5", "GB" }
    };

    enum Level { Plain, Good, Warm, Hot, Critical }

    static readonly Color[] Dark = { Color.White, Color.FromArgb(61, 220, 151), Color.FromArgb(255, 200, 87), Color.FromArgb(255, 150, 66), Color.FromArgb(255, 92, 92) };
    static readonly Color[] Light = { Color.FromArgb(26, 26, 26), Color.FromArgb(10, 125, 80), Color.FromArgb(150, 95, 0), Color.FromArgb(180, 75, 0), Color.FromArgb(190, 30, 30) };

    struct Cell
    {
        public string Number, Unit;
        public Level Level;
    }

    static readonly StringFormat Tight = StringFormat.GenericTypographic;

    float scale;
    Font numberFont, unitFont;
    readonly float[] right = new float[Widest.Length];      // 칸마다 오른쪽 끝

    public int Width { get; private set; }

    public void SetScale(float newScale)
    {
        if (newScale == scale) return;
        DisposeFonts();
        scale = newScale;
        numberFont = new Font("Segoe UI Semibold", NumberPx * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        unitFont = new Font("Segoe UI Semibold", UnitPx * scale, FontStyle.Regular, GraphicsUnit.Pixel);

        using (var bitmap = new Bitmap(1, 1))
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            float x = (Pad + IconPx + IconGap) * scale;
            for (int i = 0; i < Widest.Length; i++)
            {
                if (i > 0) x += ColumnGap * scale;
                x += Measure(g, Widest[i][0], numberFont) + UnitGap * scale + Measure(g, Widest[i][1], unitFont);
                right[i] = (float)Math.Round(x);
            }
            Width = (int)Math.Ceiling(x + Pad * scale);
        }
    }

    public void Paint(Graphics g, Size size, Reading r, bool lightTheme)
    {
        Color[] colors = lightTheme ? Light : Dark;
        g.Clear(Color.FromArgb(1, 0, 0, 0));        // 눈에는 투명하지만 오른쪽 클릭은 받는 바탕
        g.TextRenderingHint = TextRenderingHint.AntiAlias;

        DrawRow(g, size, 0, colors, new[]
        {
            Make(r.CpuTemp, "0", "°C", AgainstLimit(r.CpuTemp, r.CpuTempLimit)),
            Make(r.CpuLoad, "0", "%", ByLoad(r.CpuLoad)),
            Make(r.CpuClock, "0.00", "GHz", Level.Plain),
            Make(r.CpuPower, "0", "W", Level.Plain),
            Make(null, "0", "RPM", Level.Plain),       // CPU 팬은 받을 곳이 없다
            Make(r.RamUsed, "0.0", "GB", Level.Plain)
        });
        DrawRow(g, size, 1, colors, new[]
        {
            Make(r.GpuTemp, "0", "°C", AgainstLimit(r.GpuTemp, r.GpuTempLimit)),
            Make(r.GpuLoad, "0", "%", ByLoad(r.GpuLoad)),
            Make(r.GpuClock, "0.00", "GHz", Level.Plain),
            Make(r.GpuPower, "0", "W", AgainstLimit(r.GpuPower, r.GpuPowerLimit)),
            Make(r.GpuFan, "0", "%", Level.Plain),
            Make(r.VramUsed, "0.0", "GB", Level.Plain)
        });
    }

    void DrawRow(Graphics g, Size size, int row, Color[] colors, Cell[] cells)
    {
        // 숫자 높이의 가운데가 줄 가운데에 오도록 글자 밑선을 잡는다
        float middle = size.Height / 2f + (row == 0 ? -0.5f : 0.5f) * RowPx * scale;
        float baseline = (float)Math.Round(middle + 0.35f * NumberPx * scale);

        DrawIcon(g, row, colors[0], (float)Math.Round(Pad * scale), (float)Math.Round(middle - IconPx * scale / 2), IconPx * scale);
        for (int i = 0; i < cells.Length; i++)
        {
            Color color = colors[(int)cells[i].Level];
            float unitLeft = right[i] - Measure(g, cells[i].Unit, unitFont);
            Text(g, cells[i].Unit, unitFont, color, 190, unitLeft, baseline);
            Text(g, cells[i].Number, numberFont, color, 255, unitLeft - UnitGap * scale - Measure(g, cells[i].Number, numberFont), baseline);
        }
    }

    // 줄 이름 그림 — 칩(CPU) · 팬 둘 달린 그래픽카드(GPU). 20 × 20 눈금에 그려 크기에 맞춘다
    static void DrawIcon(Graphics g, int row, Color color, float x, float y, float size)
    {
        GraphicsState before = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.TranslateTransform(x, y);
        g.ScaleTransform(size / 20, size / 20);
        using (var brush = new SolidBrush(color))
        using (GraphicsPath body = row == 0 ? Rounded(4, 4, 12, 12, 1.5f) : Rounded(3, 4, 17, 10, 1.5f))
        {
            if (row == 0)
            {
                for (int pin = 5; pin <= 13; pin += 4)
                {
                    g.FillRectangle(brush, pin, 1, 2, 3);
                    g.FillRectangle(brush, pin, 16, 2, 3);
                    g.FillRectangle(brush, 1, pin, 3, 2);
                    g.FillRectangle(brush, 16, pin, 3, 2);
                }
                body.AddRectangle(new RectangleF(7, 7, 6, 6));      // 겹친 자리는 뚫린다
                g.FillRectangle(brush, 9, 9, 2, 2);
            }
            else
            {
                g.FillRectangle(brush, 0, 3, 2, 15);                // 브래킷
                g.FillRectangle(brush, 5, 15, 8, 2);                // 꽂는 단자
                for (float fan = 4.5f; fan <= 12.5f; fan += 8)
                {
                    body.AddEllipse(fan, 6, 6, 6);
                    g.FillEllipse(brush, fan + 2, 8, 2, 2);
                }
            }
            g.FillPath(brush, body);
        }
        g.Restore(before);
    }

    static GraphicsPath Rounded(float x, float y, float width, float height, float radius)
    {
        var path = new GraphicsPath(FillMode.Alternate);
        float d = radius * 2;
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + width - d, y, d, d, 270, 90);
        path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
        path.AddArc(x, y + height - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    static void Text(Graphics g, string text, Font font, Color color, int alpha, float x, float baseline)
    {
        FontFamily family = font.FontFamily;
        float ascent = font.Size * family.GetCellAscent(font.Style) / family.GetEmHeight(font.Style);
        using (var brush = new SolidBrush(Color.FromArgb(alpha, color))) g.DrawString(text, font, brush, x, baseline - ascent, Tight);
    }

    static float Measure(Graphics g, string text, Font font)
    {
        return g.MeasureString(text, font, PointF.Empty, Tight).Width;
    }

    static Cell Make(double? value, string format, string unit, Level level)
    {
        var cell = new Cell();
        cell.Number = value.HasValue ? value.Value.ToString(format, CultureInfo.InvariantCulture) : Missing;
        cell.Unit = unit;
        cell.Level = value.HasValue ? level : Level.Plain;
        return cell;
    }

    static Level AgainstLimit(double? value, double? limit)
    {
        if (!value.HasValue || !limit.HasValue) return Level.Plain;
        double ratio = value.Value / limit.Value;
        return ratio < Warm ? Level.Good : ratio < Hot ? Level.Warm : ratio < Critical ? Level.Hot : Level.Critical;
    }

    static Level ByLoad(double? percent)
    {
        if (!percent.HasValue) return Level.Plain;
        return percent.Value < BusyLoad ? Level.Good : percent.Value < FullLoad ? Level.Warm : Level.Critical;
    }

    void DisposeFonts()
    {
        if (numberFont == null) return;
        numberFont.Dispose();
        unitFont.Dispose();
        numberFont = null;
    }

    public void Dispose() { DisposeFonts(); }
}
