using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using QuanLyGym.DAL.Entities;
using QuanLyGym.UI.Services;
using QuanLyGym.UI.Utils;

namespace QuanLyGym.UI.Forms.Member.Views
{
    public class ucMemberProgress : UserControl
    {
        private enum ChartMode
        {
            Overview,     // Cân nặng + Cơ + Mỡ
            Weight,       // Cân nặng (kg)
            BodyFat,      // Tỷ lệ mỡ (%)
            Muscle,       // Khối lượng cơ (kg)
            BMI,          // Chỉ số BMI (kèm vùng chuẩn 18.5 - 24.9)
            Measurements  // Vòng Ngực / Eo / Mông (cm)
        }

        private class ChartSeries
        {
            public string Name { get; set; } = "";
            public string Unit { get; set; } = "";
            public Color Color { get; set; }
            public double[] Values { get; set; } = Array.Empty<double>();
            public bool FillArea { get; set; }
        }

        // Data
        private List<Progress> _historyDesc = new List<Progress>(); // Mới nhất -> Cũ nhất (cho bảng)
        private List<Progress> _historyAsc = new List<Progress>();  // Cũ nhất -> Mới nhất (cho biểu đồ)
        private ChartMode _chartMode = ChartMode.Overview;
        private int _hoveredIndex = -1;
        private int _selectedAscIndex = -1;
        private Rectangle _plotRect = Rectangle.Empty;

        // Top Metric Labels (5 thẻ trên cùng)
        private Label lblWeightVal = null!;
        private Label lblWeightSub = null!;
        private Label lblHeightVal = null!;
        private Label lblBMIVal = null!;
        private Label lblBMISub = null!;
        private Label lblFatVal = null!;
        private Label lblFatSub = null!;
        private Label lblMuscleVal = null!;
        private Label lblMuscleSub = null!;

        // Chart Controls
        private Panel pnlChartCanvas = null!;
        private FlowLayoutPanel pnlChartModeTabs = null!;
        private FlowLayoutPanel pnlChartLegend = null!;
        private readonly Dictionary<ChartMode, Button> _modeButtons = new Dictionary<ChartMode, Button>();

        // History Controls
        private Label lblComp = null!;
        private DataGridView dgvProgress = null!;

        public ucMemberProgress()
        {
            EnableDoubleBuffer(this);
            InitializeComponent();
            LoadProgressData();
        }

        private static void EnableDoubleBuffer(Control c)
        {
            try
            {
                typeof(Control).GetProperty("DoubleBuffered", BindingFlags.NonPublic | BindingFlags.Instance)
                    ?.SetValue(c, true, null);
            }
            catch { }
        }

        private void InitializeComponent()
        {
            this.SuspendLayout();
            this.AutoScaleMode = AutoScaleMode.None;
            this.BackColor = UITheme.Background;
            this.Dock = DockStyle.Fill;
            this.AutoScroll = true;
            this.AutoScrollMinSize = new Size(960, 680);

            float scale = Math.Max(1.0f, (float)this.DeviceDpi / 96f);

            // Root TableLayoutPanel: 3 rows
            // Row 0: 5 thẻ chỉ số InBody (cố định)
            // Row 1: Biểu đồ biến đổi qua từng giai đoạn (55% phần còn lại)
            // Row 2: Lịch sử các lần đo chỉ số InBody (45% phần còn lại)
            TableLayoutPanel pnlRoot = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding((int)(16 * scale), (int)(10 * scale), (int)(16 * scale), (int)(12 * scale)),
                BackColor = UITheme.Background
            };
            pnlRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            int statHeight = (int)Math.Round(110f * scale);
            pnlRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, statHeight));
            pnlRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 55f));
            pnlRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 45f));

            // Row 0: 5 Top Metric Cards
            TableLayoutPanel pnlStats = CreateTopMetrics(scale);
            pnlStats.Dock = DockStyle.Fill;
            pnlStats.Margin = new Padding(0, 0, 0, (int)(8 * scale));
            pnlRoot.Controls.Add(pnlStats, 0, 0);

            // Row 1: Interactive Trend Chart Card
            RoundedPanel cardChart = CreateChartCard(scale);
            cardChart.Dock = DockStyle.Fill;
            cardChart.Margin = new Padding(0, 0, 0, (int)(8 * scale));
            pnlRoot.Controls.Add(cardChart, 0, 1);

            // Row 2: Full-width History Card
            RoundedPanel cardHistory = CreateHistoryCard(scale);
            cardHistory.Dock = DockStyle.Fill;
            cardHistory.Margin = new Padding(0);
            pnlRoot.Controls.Add(cardHistory, 0, 2);

            this.Controls.Add(pnlRoot);
            this.ResumeLayout(true);
        }

        private TableLayoutPanel CreateTopMetrics(float scale)
        {
            TableLayoutPanel table = new TableLayoutPanel
            {
                ColumnCount = 5,
                RowCount = 1,
                Dock = DockStyle.Fill
            };
            for (int i = 0; i < 5; i++)
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            table.Controls.Add(CreateStatPill("CÂN NẶNG HIỆN TẠI", "-- kg", "Chỉ số gần nhất", UITheme.Primary, scale, out lblWeightVal, out lblWeightSub), 0, 0);
            table.Controls.Add(CreateStatPill("CHIỀU CAO", "-- cm", "Đo InBody", UITheme.TextDark, scale, out lblHeightVal, out _), 1, 0);
            table.Controls.Add(CreateStatPill("CHỈ SỐ BMI", "--", "Thể trạng", UITheme.Success, scale, out lblBMIVal, out lblBMISub), 2, 0);
            table.Controls.Add(CreateStatPill("TỶ LỆ MỠ", "-- %", "Body Fat", UITheme.Warning, scale, out lblFatVal, out lblFatSub), 3, 0);
            table.Controls.Add(CreateStatPill("KHỐI LƯỢNG CƠ", "-- kg", "Muscle Mass", UITheme.Secondary, scale, out lblMuscleVal, out lblMuscleSub), 4, 0);

            return table;
        }

        private RoundedPanel CreateStatPill(string label, string val, string sub, Color color, float scale, out Label outVal, out Label outSub)
        {
            RoundedPanel card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                CornerRadius = 10,
                BackColor = UITheme.CardBg,
                BorderColor = UITheme.Border,
                Margin = new Padding((int)(4 * scale)),
                Padding = new Padding((int)(12 * scale), (int)(10 * scale), (int)(12 * scale), (int)(8 * scale))
            };

            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            Label lbl = new Label
            {
                Text = label,
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextMuted,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, (int)(2 * scale)),
                UseMnemonic = false
            };
            outVal = new Label
            {
                Text = val,
                Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
                ForeColor = color,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, (int)(2 * scale)),
                UseMnemonic = false
            };
            outSub = new Label
            {
                Text = sub,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                AutoSize = true,
                Margin = new Padding(0),
                UseMnemonic = false
            };

            flow.Controls.Add(lbl);
            flow.Controls.Add(outVal);
            flow.Controls.Add(outSub);
            card.Controls.Add(flow);
            return card;
        }

        private RoundedPanel CreateChartCard(float scale)
        {
            RoundedPanel card = new RoundedPanel
            {
                CornerRadius = 12,
                BackColor = UITheme.CardBg,
                BorderColor = UITheme.Border,
                Padding = new Padding((int)(16 * scale), (int)(12 * scale), (int)(16 * scale), (int)(10 * scale))
            };

            // Header bar: Title left + Chart Mode Buttons right
            Panel pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(36f * scale)
            };

            Label lblTitle = new Label
            {
                Text = "BIỂU ĐỒ CHỈ SỐ INBODY QUA TỪNG GIAI ĐOẠN",
                Font = UITheme.FontSection,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Left,
                AutoSize = true,
                Padding = new Padding(0, (int)(5 * scale), 0, 0),
                UseMnemonic = false
            };

            pnlChartModeTabs = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent,
                Padding = new Padding(0)
            };

            var modes = new (ChartMode Mode, string Label)[]
            {
                (ChartMode.Overview, "Tổng quan"),
                (ChartMode.Weight, "Cân nặng"),
                (ChartMode.BodyFat, "Tỷ lệ mỡ"),
                (ChartMode.Muscle, "Khối lượng cơ"),
                (ChartMode.BMI, "BMI"),
                (ChartMode.Measurements, "Số đo vòng")
            };

            int tabH = (int)Math.Round(28f * scale);
            foreach (var m in modes)
            {
                Button btn = new Button
                {
                    Text = m.Label,
                    Font = UITheme.FontSmallBold,
                    AutoSize = true,
                    Height = tabH,
                    Padding = new Padding((int)(8 * scale), 0, (int)(8 * scale), 0),
                    Margin = new Padding((int)(4 * scale), (int)(2 * scale), 0, 0),
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    UseMnemonic = false
                };
                btn.FlatAppearance.BorderSize = 0;
                ChartMode captured = m.Mode;
                btn.Click += (s, e) => SetChartMode(captured);
                _modeButtons[m.Mode] = btn;
                pnlChartModeTabs.Controls.Add(btn);
            }

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(pnlChartModeTabs);

            // Legend row (GDI+ dots, transparent background)
            pnlChartLegend = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(24f * scale),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, (int)(2 * scale), 0, 0)
            };

            // Chart Canvas
            pnlChartCanvas = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Cursor = Cursors.Cross
            };
            EnableDoubleBuffer(pnlChartCanvas);
            pnlChartCanvas.Paint += PnlChartCanvas_Paint;
            pnlChartCanvas.Resize += (s, e) => pnlChartCanvas.Invalidate();
            pnlChartCanvas.MouseMove += PnlChartCanvas_MouseMove;
            pnlChartCanvas.MouseLeave += (s, e) =>
            {
                if (_hoveredIndex != -1)
                {
                    _hoveredIndex = -1;
                    pnlChartCanvas.Invalidate();
                }
            };
            pnlChartCanvas.MouseClick += PnlChartCanvas_MouseClick;

            card.Controls.Add(pnlChartCanvas);
            card.Controls.Add(pnlChartLegend);
            card.Controls.Add(pnlHeader);

            UpdateModeTabStyles();
            RebuildChartLegend(scale);

            return card;
        }

        private void SetChartMode(ChartMode mode)
        {
            if (_chartMode == mode) return;
            _chartMode = mode;
            UpdateModeTabStyles();
            RebuildChartLegend(Math.Max(1.0f, (float)this.DeviceDpi / 96f));
            pnlChartCanvas?.Invalidate();
        }

        private void UpdateModeTabStyles()
        {
            foreach (var kv in _modeButtons)
            {
                bool active = kv.Key == _chartMode;
                kv.Value.BackColor = active ? UITheme.Primary : Color.FromArgb(241, 245, 249);
                kv.Value.ForeColor = active ? Color.White : UITheme.TextRegular;
            }
        }

        private void RebuildChartLegend(float scale)
        {
            if (pnlChartLegend == null) return;
            pnlChartLegend.SuspendLayout();
            pnlChartLegend.Controls.Clear();

            var seriesList = BuildActiveSeries();
            foreach (var s in seriesList)
            {
                pnlChartLegend.Controls.Add(CreateLegendDotItem($"{s.Name} ({s.Unit})", s.Color, scale));
            }

            if (_chartMode == ChartMode.BMI)
            {
                pnlChartLegend.Controls.Add(CreateLegendDotItem("Vùng cân đối (18.5 – 24.9)", UITheme.Success, scale));
            }

            Label lblHint = new Label
            {
                Text = "  •  Di chuột lên biểu đồ để xem chi tiết từng lần đo",
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                AutoSize = true,
                Margin = new Padding((int)(8 * scale), (int)(2 * scale), 0, 0),
                UseMnemonic = false
            };
            pnlChartLegend.Controls.Add(lblHint);

            pnlChartLegend.ResumeLayout(true);
        }

        private Panel CreateLegendDotItem(string text, Color dotColor, float scale)
        {
            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, (int)(14 * scale), 0),
                Padding = new Padding(0)
            };

            int dotSize = (int)Math.Round(9f * scale);
            Panel dot = new Panel
            {
                Size = new Size(dotSize, dotSize),
                BackColor = Color.Transparent,
                Margin = new Padding(0, (int)(5 * scale), (int)(5 * scale), 0)
            };
            dot.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var brush = new SolidBrush(dotColor);
                e.Graphics.FillEllipse(brush, 0, 0, dot.Width - 1, dot.Height - 1);
            };

            Label lbl = new Label
            {
                Text = text,
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextRegular,
                AutoSize = true,
                Margin = new Padding(0, (int)(2 * scale), 0, 0),
                UseMnemonic = false
            };

            flow.Controls.Add(dot);
            flow.Controls.Add(lbl);
            return flow;
        }

        private List<ChartSeries> BuildActiveSeries()
        {
            var list = new List<ChartSeries>();
            int n = _historyAsc.Count;

            switch (_chartMode)
            {
                case ChartMode.Overview:
                    list.Add(new ChartSeries
                    {
                        Name = "Cân nặng",
                        Unit = "kg",
                        Color = UITheme.Primary,
                        Values = _historyAsc.Select(p => (double)p.Weight).ToArray()
                    });
                    list.Add(new ChartSeries
                    {
                        Name = "Khối lượng cơ",
                        Unit = "kg",
                        Color = UITheme.Secondary,
                        Values = _historyAsc.Select(p => (double)p.MuscleMass).ToArray()
                    });
                    list.Add(new ChartSeries
                    {
                        Name = "Tỷ lệ mỡ",
                        Unit = "%",
                        Color = UITheme.Warning,
                        Values = _historyAsc.Select(p => (double)p.BodyFat).ToArray()
                    });
                    break;

                case ChartMode.Weight:
                    list.Add(new ChartSeries
                    {
                        Name = "Cân nặng",
                        Unit = "kg",
                        Color = UITheme.Primary,
                        Values = _historyAsc.Select(p => (double)p.Weight).ToArray(),
                        FillArea = true
                    });
                    break;

                case ChartMode.BodyFat:
                    list.Add(new ChartSeries
                    {
                        Name = "Tỷ lệ mỡ",
                        Unit = "%",
                        Color = UITheme.Warning,
                        Values = _historyAsc.Select(p => (double)p.BodyFat).ToArray(),
                        FillArea = true
                    });
                    break;

                case ChartMode.Muscle:
                    list.Add(new ChartSeries
                    {
                        Name = "Khối lượng cơ",
                        Unit = "kg",
                        Color = UITheme.Secondary,
                        Values = _historyAsc.Select(p => (double)p.MuscleMass).ToArray(),
                        FillArea = true
                    });
                    break;

                case ChartMode.BMI:
                    list.Add(new ChartSeries
                    {
                        Name = "Chỉ số BMI",
                        Unit = "kg/m²",
                        Color = UITheme.Success,
                        Values = _historyAsc.Select(p => (double)p.BMI).ToArray(),
                        FillArea = true
                    });
                    break;

                case ChartMode.Measurements:
                    list.Add(new ChartSeries
                    {
                        Name = "Vòng ngực",
                        Unit = "cm",
                        Color = UITheme.Primary,
                        Values = _historyAsc.Select(p => (double)p.Chest).ToArray()
                    });
                    list.Add(new ChartSeries
                    {
                        Name = "Vòng eo",
                        Unit = "cm",
                        Color = UITheme.Danger,
                        Values = _historyAsc.Select(p => (double)p.Waist).ToArray()
                    });
                    list.Add(new ChartSeries
                    {
                        Name = "Vòng mông",
                        Unit = "cm",
                        Color = UITheme.Success,
                        Values = _historyAsc.Select(p => (double)p.Hip).ToArray()
                    });
                    break;
            }

            if (n == 0)
            {
                foreach (var s in list) s.Values = Array.Empty<double>();
            }

            return list;
        }

        private void PnlChartCanvas_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float scale = Math.Max(1.0f, (float)this.DeviceDpi / 96f);
            Rectangle bounds = pnlChartCanvas.ClientRectangle;
            g.Clear(Color.White);

            if (_historyAsc.Count == 0)
            {
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                using var br = new SolidBrush(UITheme.TextMuted);
                g.DrawString("Chưa có dữ liệu đo InBody để hiển thị biểu đồ.", UITheme.FontRegular, br, bounds, sf);
                _plotRect = Rectangle.Empty;
                return;
            }

            int padLeft = (int)Math.Round(54f * scale);
            int padRight = (int)Math.Round(30f * scale);
            int padTop = (int)Math.Round(26f * scale);
            int padBottom = (int)Math.Round(36f * scale);

            int plotW = Math.Max(80, bounds.Width - padLeft - padRight);
            int plotH = Math.Max(50, bounds.Height - padTop - padBottom);
            _plotRect = new Rectangle(padLeft, padTop, plotW, plotH);

            var seriesList = BuildActiveSeries();
            var allVals = seriesList.SelectMany(s => s.Values).ToList();
            if (allVals.Count == 0) return;

            double rawMin = allVals.Min();
            double rawMax = allVals.Max();

            // Đảm bảo vùng BMI chuẩn 18.5 - 24.9 luôn hiển thị đẹp khi ở chế độ BMI
            if (_chartMode == ChartMode.BMI)
            {
                rawMin = Math.Min(rawMin, 17.5);
                rawMax = Math.Max(rawMax, 26.0);
            }

            double range = rawMax - rawMin;
            if (range < 1.0)
            {
                rawMin -= 2.0;
                rawMax += 2.0;
                range = rawMax - rawMin;
            }

            // Tính bước chia trục Y chẵn đẹp (nice step) và số đường lưới
            double niceStep = CalculateNiceStep(range / 4.0);
            double yMin = Math.Floor((rawMin - range * 0.12) / niceStep) * niceStep;
            if (yMin < 0 && rawMin >= 0) yMin = 0;
            double yMax = Math.Ceiling((rawMax + range * 0.14) / niceStep) * niceStep;
            if (yMax <= yMin) yMax = yMin + niceStep * 4;
            int gridLines = Math.Max(2, (int)Math.Round((yMax - yMin) / niceStep));

            float MapY(double v) => _plotRect.Bottom - (float)((v - yMin) / (yMax - yMin) * _plotRect.Height);

            int count = _historyAsc.Count;
            float[] xCoords = new float[count];
            float xInset = Math.Min(42f * scale, _plotRect.Width * 0.08f);
            float usableW = Math.Max(10f, _plotRect.Width - xInset * 2f);
            if (count == 1)
            {
                xCoords[0] = _plotRect.Left + _plotRect.Width / 2f;
            }
            else
            {
                float stepX = usableW / (count - 1);
                for (int i = 0; i < count; i++)
                    xCoords[i] = _plotRect.Left + xInset + i * stepX;
            }

            // 1. BMI Healthy Zone Highlight (18.5 - 24.9)
            if (_chartMode == ChartMode.BMI)
            {
                float yTopHealthy = Math.Max(_plotRect.Top, MapY(24.9));
                float yBotHealthy = Math.Min(_plotRect.Bottom, MapY(18.5));
                if (yBotHealthy > yTopHealthy)
                {
                    using var zoneBrush = new SolidBrush(Color.FromArgb(30, 16, 185, 129));
                    g.FillRectangle(zoneBrush, _plotRect.Left, yTopHealthy, _plotRect.Width, yBotHealthy - yTopHealthy);

                    using var zonePen = new Pen(Color.FromArgb(110, 16, 185, 129), 1f) { DashStyle = DashStyle.Dash };
                    g.DrawLine(zonePen, _plotRect.Left, yTopHealthy, _plotRect.Right, yTopHealthy);
                    g.DrawLine(zonePen, _plotRect.Left, yBotHealthy, _plotRect.Right, yBotHealthy);
                }
            }

            // 2. Horizontal Gridlines & Y-Axis Labels
            using var gridPen = new Pen(Color.FromArgb(241, 245, 249), 1f);
            using var axisPen = new Pen(Color.FromArgb(203, 213, 225), 1f);
            using var axisFont = new Font("Segoe UI", 8f, FontStyle.Regular);
            using var axisBrush = new SolidBrush(UITheme.TextMuted);
            using var sfRight = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };

            for (int i = 0; i <= gridLines; i++)
            {
                double val = yMin + niceStep * i;
                float y = MapY(val);
                g.DrawLine(i == 0 ? axisPen : gridPen, _plotRect.Left, y, _plotRect.Right, y);
                g.DrawString(val.ToString("0.#"), axisFont, axisBrush, new RectangleF(0, y - 10, _plotRect.Left - 10, 20), sfRight);
            }

            // 3. X-Axis Labels (RecordDate)
            using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };
            using var xBoldFont = new Font("Segoe UI", 8f, FontStyle.Bold);
            int maxLabels = Math.Max(2, (int)(usableW / (88 * scale)));
            int labelStep = count > maxLabels ? (int)Math.Ceiling((double)count / maxLabels) : 1;

            for (int i = 0; i < count; i++)
            {
                if (i % labelStep != 0 && i != count - 1) continue;
                string dateLabel = _historyAsc[i].RecordDate.ToString("dd/MM/yyyy");
                bool isHighlighted = (i == _hoveredIndex || i == _selectedAscIndex);
                using var br = new SolidBrush(isHighlighted ? UITheme.Primary : UITheme.TextMuted);
                float labelW = 86f * scale;
                float lx = Math.Clamp(xCoords[i] - labelW / 2f, 2f, bounds.Width - labelW - 2f);
                g.DrawString(dateLabel, isHighlighted ? xBoldFont : axisFont, br,
                    new RectangleF(lx, _plotRect.Bottom + 7, labelW, 22), sfCenter);
            }

            // 4. Vertical Guide Line for Selected / Hovered Point
            int activeIdx = _hoveredIndex >= 0 ? _hoveredIndex : _selectedAscIndex;
            if (activeIdx >= 0 && activeIdx < count)
            {
                using var guidePen = new Pen(Color.FromArgb(148, 163, 184), 1.2f) { DashStyle = DashStyle.Dash };
                g.DrawLine(guidePen, xCoords[activeIdx], _plotRect.Top, xCoords[activeIdx], _plotRect.Bottom);
            }

            // 5. Draw Series Lines & Points first
            var allSeriesPts = new List<PointF[]>(seriesList.Count);
            foreach (var series in seriesList)
            {
                PointF[] pts = new PointF[count];
                for (int i = 0; i < count; i++)
                {
                    pts[i] = new PointF(xCoords[i], MapY(series.Values[i]));
                }
                allSeriesPts.Add(pts);

                // Gradient area fill for single-metric modes
                if (series.FillArea && count >= 2)
                {
                    using GraphicsPath areaPath = new GraphicsPath();
                    areaPath.AddLine(pts[0].X, _plotRect.Bottom, pts[0].X, pts[0].Y);
                    areaPath.AddLines(pts);
                    areaPath.AddLine(pts[count - 1].X, pts[count - 1].Y, pts[count - 1].X, _plotRect.Bottom);
                    areaPath.CloseFigure();

                    using var gradBrush = new LinearGradientBrush(
                        new RectangleF(_plotRect.Left, _plotRect.Top, _plotRect.Width, _plotRect.Height),
                        Color.FromArgb(62, series.Color),
                        Color.FromArgb(4, series.Color),
                        LinearGradientMode.Vertical);
                    g.FillPath(gradBrush, areaPath);
                }

                // Line stroke
                if (count >= 2)
                {
                    using var linePen = new Pen(series.Color, 2.4f * scale)
                    {
                        LineJoin = LineJoin.Round,
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round
                    };
                    g.DrawLines(linePen, pts);
                }

                // Points
                for (int i = 0; i < count; i++)
                {
                    bool isFocus = (i == activeIdx);
                    float radius = (isFocus ? 5.5f : 4f) * scale;

                    if (isFocus)
                    {
                        using var haloBrush = new SolidBrush(Color.FromArgb(50, series.Color));
                        g.FillEllipse(haloBrush, pts[i].X - radius * 1.9f, pts[i].Y - radius * 1.9f, radius * 3.8f, radius * 3.8f);
                    }

                    using var fillBrush = new SolidBrush(Color.White);
                    using var borderPen = new Pen(series.Color, 2.2f * scale);
                    g.FillEllipse(fillBrush, pts[i].X - radius, pts[i].Y - radius, radius * 2, radius * 2);
                    g.DrawEllipse(borderPen, pts[i].X - radius, pts[i].Y - radius, radius * 2, radius * 2);
                }
            }

            // 6. Draw Value Labels with per-column collision avoidance
            using var valFont = new Font("Segoe UI", 7.8f, FontStyle.Bold);
            using var pillBgBrush = new SolidBrush(Color.FromArgb(228, 255, 255, 255));
            for (int i = 0; i < count; i++)
            {
                bool isFocus = (i == activeIdx);
                if (count > 10 && !isFocus) continue;

                float radius = (isFocus ? 5.5f : 4f) * scale;

                // Thu thập tất cả nhãn tại cột i, sắp xếp từ điểm cao nhất (Y nhỏ) -> thấp nhất (Y lớn)
                var colLabels = new List<(float PointY, float LabelY, float Width, float Height, string Text, Color Color)>();
                for (int sIdx = 0; sIdx < seriesList.Count; sIdx++)
                {
                    var series = seriesList[sIdx];
                    float py = allSeriesPts[sIdx][i].Y;
                    string txt = series.Values[i].ToString("0.0");
                    SizeF sz = g.MeasureString(txt, valFont);
                    float defaultY = py - radius - sz.Height - 2f;
                    colLabels.Add((py, defaultY, sz.Width, sz.Height, txt, series.Color));
                }

                colLabels.Sort((a, b) => a.PointY.CompareTo(b.PointY));

                // Nếu nhãn mặc định (phía trên chấm tròn) bị gần với chấm tròn/đường của series ngay phía trên,
                // hoặc đè lên nhãn của series phía trên -> tự động chuyển xuống phía dưới chấm tròn của chính nó
                for (int k = 1; k < colLabels.Count; k++)
                {
                    var prev = colLabels[k - 1];
                    var curr = colLabels[k];
                    float minGap = prev.Height + 2f;
                    bool overlapsPrevLabel = curr.LabelY < prev.LabelY + minGap;
                    bool overlapsPrevPoint = curr.LabelY < prev.PointY + radius + 3f;
                    if (overlapsPrevLabel || overlapsPrevPoint)
                    {
                        float belowY = curr.PointY + radius + 3f;
                        float pushedY = Math.Max(belowY, prev.LabelY + minGap);
                        colLabels[k] = (curr.PointY, pushedY, curr.Width, curr.Height, curr.Text, curr.Color);
                    }
                }

                // Giữ nhãn không tràn ra khỏi mép trên/dưới vùng vẽ
                for (int k = colLabels.Count - 1; k >= 0; k--)
                {
                    var item = colLabels[k];
                    float clampedY = Math.Min(item.LabelY, _plotRect.Bottom - item.Height - 2f);
                    if (k < colLabels.Count - 1)
                    {
                        float maxAllowed = colLabels[k + 1].LabelY - item.Height - 2f;
                        clampedY = Math.Min(clampedY, maxAllowed);
                    }
                    clampedY = Math.Max(2f, clampedY);
                    colLabels[k] = (item.PointY, clampedY, item.Width, item.Height, item.Text, item.Color);
                }

                foreach (var item in colLabels)
                {
                    float tx = Math.Clamp(xCoords[i] - item.Width / 2f, _plotRect.Left + 2f, bounds.Width - item.Width - 4f);
                    g.FillRectangle(pillBgBrush, tx - 2f, item.LabelY, item.Width + 4f, item.Height);
                    using var txtBrush = new SolidBrush(item.Color);
                    g.DrawString(item.Text, valFont, txtBrush, tx, item.LabelY);
                }
            }

            // 7. Floating Tooltip when hovering
            if (_hoveredIndex >= 0 && _hoveredIndex < count)
            {
                DrawTooltip(g, _hoveredIndex, xCoords[_hoveredIndex], scale);
            }
        }

        private static double CalculateNiceStep(double roughStep)
        {
            if (roughStep <= 0) return 1;
            double magnitude = Math.Pow(10, Math.Floor(Math.Log10(roughStep)));
            double fraction = roughStep / magnitude;
            double niceFraction = fraction <= 1.2 ? 1 : (fraction <= 2.5 ? 2 : (fraction <= 6.0 ? 5 : 10));
            return niceFraction * magnitude;
        }

        private void DrawTooltip(Graphics g, int index, float anchorX, float scale)
        {
            var p = _historyAsc[index];
            Progress? prev = index > 0 ? _historyAsc[index - 1] : null;

            string DeltaStr(decimal cur, decimal old, string unit)
            {
                decimal d = cur - old;
                if (d == 0) return "";
                string sign = d > 0 ? "+" : "";
                return $" ({sign}{d:0.0}{unit})";
            }

            var lines = new List<string>
            {
                $"Ngày đo: {p.RecordDate:dd/MM/yyyy}" + (p.PT != null ? $"  •  HLV {p.PT.FullName}" : ""),
                $"Cân nặng: {p.Weight:0.0} kg" + (prev != null ? DeltaStr(p.Weight, prev.Weight, " kg") : ""),
                $"Tỷ lệ mỡ: {p.BodyFat:0.0}%" + (prev != null ? DeltaStr(p.BodyFat, prev.BodyFat, "%") : ""),
                $"Khối lượng cơ: {p.MuscleMass:0.0} kg" + (prev != null ? DeltaStr(p.MuscleMass, prev.MuscleMass, " kg") : ""),
                $"BMI: {p.BMI:0.0}  |  Ngực/Eo/Mông: {p.Chest:0}/{p.Waist:0}/{p.Hip:0} cm"
            };

            using var titleFont = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            using var bodyFont = new Font("Segoe UI", 8f, FontStyle.Regular);

            float maxW = 0;
            float lineH = 16.5f * scale;
            for (int i = 0; i < lines.Count; i++)
            {
                var sz = g.MeasureString(lines[i], i == 0 ? titleFont : bodyFont);
                if (sz.Width > maxW) maxW = sz.Width;
            }

            float padX = 10f * scale;
            float padY = 8f * scale;
            float boxW = maxW + padX * 2;
            float boxH = lines.Count * lineH + padY * 2;

            float boxX = anchorX + 14f * scale;
            if (boxX + boxW > pnlChartCanvas.Width - 8)
                boxX = anchorX - boxW - 14f * scale;
            if (boxX < 8) boxX = 8;

            float boxY = _plotRect.Top + 4;

            Rectangle rect = new Rectangle((int)boxX, (int)boxY, (int)boxW, (int)boxH);
            using GraphicsPath path = UITheme.GetRoundedPath(rect, 8);
            using var bgBrush = new SolidBrush(Color.FromArgb(242, 15, 23, 42));
            using var borderPen = new Pen(Color.FromArgb(71, 85, 105), 1f);
            g.FillPath(bgBrush, path);
            g.DrawPath(borderPen, path);

            for (int i = 0; i < lines.Count; i++)
            {
                using var br = new SolidBrush(i == 0 ? Color.FromArgb(165, 180, 252) : Color.White);
                g.DrawString(lines[i], i == 0 ? titleFont : bodyFont, br, boxX + padX, boxY + padY + i * lineH);
            }
        }

        private void PnlChartCanvas_MouseMove(object? sender, MouseEventArgs e)
        {
            int idx = FindNearestPointIndex(e.X, e.Y);
            if (idx != _hoveredIndex)
            {
                _hoveredIndex = idx;
                pnlChartCanvas.Invalidate();
            }
        }

        private void PnlChartCanvas_MouseClick(object? sender, MouseEventArgs e)
        {
            int idx = FindNearestPointIndex(e.X, e.Y);
            if (idx >= 0 && idx < _historyAsc.Count)
            {
                _selectedAscIndex = idx;
                pnlChartCanvas.Invalidate();

                // Đồng bộ chọn dòng tương ứng trên bảng lịch sử
                int descIdx = _historyDesc.FindIndex(p => p.ProgressID == _historyAsc[idx].ProgressID);
                if (descIdx >= 0 && descIdx < dgvProgress.Rows.Count)
                {
                    dgvProgress.ClearSelection();
                    dgvProgress.Rows[descIdx].Selected = true;
                    dgvProgress.FirstDisplayedScrollingRowIndex = descIdx;
                }
            }
        }

        private int FindNearestPointIndex(int mouseX, int mouseY)
        {
            int count = _historyAsc.Count;
            if (count == 0 || _plotRect.IsEmpty) return -1;
            if (mouseY < _plotRect.Top - 16 || mouseY > _plotRect.Bottom + 24) return -1;
            if (mouseX < _plotRect.Left - 24 || mouseX > _plotRect.Right + 24) return -1;

            if (count == 1)
            {
                float cx = _plotRect.Left + _plotRect.Width / 2f;
                return Math.Abs(mouseX - cx) <= 45 ? 0 : -1;
            }

            float scale = Math.Max(1.0f, (float)this.DeviceDpi / 96f);
            float xInset = Math.Min(42f * scale, _plotRect.Width * 0.08f);
            float usableW = Math.Max(10f, _plotRect.Width - xInset * 2f);
            float stepX = usableW / (count - 1);

            int nearest = (int)Math.Round((mouseX - (_plotRect.Left + xInset)) / stepX);
            nearest = Math.Clamp(nearest, 0, count - 1);
            float pointX = _plotRect.Left + xInset + nearest * stepX;
            return Math.Abs(mouseX - pointX) <= Math.Max(28f, stepX / 2f) ? nearest : -1;
        }

        private async void AnalyzeProgress_Click(object? sender, EventArgs e)
        {
            if (sender is not Button button) return;
            var records = _historyDesc.Take(5).Reverse().ToArray();
            const string title = "Phân tích tiến độ";
            if (records.Length == 0)
            {
                MessageBox.Show(this, "Chưa có lần đo nào để phân tích.", title);
                return;
            }
            var last = records[^1];
            if (records.Length == 1)
            {
                MessageBox.Show(this, $"Mốc ban đầu ngày {last.RecordDate:dd/MM/yyyy}\nCân nặng {last.Weight:0.##} kg, khối lượng cơ {last.MuscleMass:0.##} kg, tỷ lệ mỡ {last.BodyFat:0.##}%.", title);
                return;
            }
            var first = records[0];
            string summary = $"{records.Length} lần đo từ {first.RecordDate:dd/MM/yyyy} đến {last.RecordDate:dd/MM/yyyy}\n" +
                $"Cân nặng: {first.Weight:0.##} → {last.Weight:0.##} kg\n" +
                $"Khối lượng cơ: {first.MuscleMass:0.##} → {last.MuscleMass:0.##} kg\n" +
                $"Tỷ lệ mỡ: {first.BodyFat:0.##} → {last.BodyFat:0.##}%";
            if (MessageBox.Show(this, summary + "\n\nGửi mức thay đổi của ba chỉ số giữa từng lần đo đến dịch vụ Trợ lý AI trực tuyến để phân tích?",
                title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            var changes = records.Zip(records.Skip(1), (a, b) => new[] {
                b.Weight - a.Weight, b.MuscleMass - a.MuscleMass, b.BodyFat - a.BodyFat }).ToArray();
            using var cancellation = new CancellationTokenSource();
            void Cancel(object? _, EventArgs __) => cancellation.Cancel();
            Disposed += Cancel;
            button.Enabled = false;
            button.Text = "Đang phân tích…";
            try
            {
                var explanation = await QuanLyGym.BLL.Services.GeminiChatSession.ExplainProgressAsync(changes, cancellation.Token);
                if (!IsDisposed) MessageBox.Show(this, summary + "\n\n" + explanation, title);
            }
            catch (Exception ex) when (!IsDisposed)
            {
                MessageBox.Show(this, $"Chưa nhận được phân tích. {ex.Message}", title);
            }
            catch (OperationCanceledException) when (IsDisposed) { }
            finally
            {
                Disposed -= Cancel;
                if (!IsDisposed)
                {
                    button.Text = "✨ AI Phân tích tiến độ";
                    button.Enabled = true;
                }
            }
        }

        private RoundedPanel CreateHistoryCard(float scale)
        {
            RoundedPanel card = new RoundedPanel
            {
                CornerRadius = 12,
                BackColor = UITheme.CardBg,
                BorderColor = UITheme.Border,
                Padding = new Padding((int)(16 * scale), (int)(12 * scale), (int)(16 * scale), (int)(12 * scale))
            };

            // Top Bar: Title Left + Summary Pill Right
            Panel pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(34f * scale)
            };

            Label lblTitle = new Label
            {
                Text = "LỊCH SỬ CÁC LẦN ĐO CHỈ SỐ INBODY",
                Font = UITheme.FontSection,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Left,
                AutoSize = true,
                Padding = new Padding(0, (int)(4 * scale), 0, 0),
                UseMnemonic = false
            };

            pnlHeader.Controls.Add(lblTitle);

            var analyze = new Button { Text = "✨ AI Phân tích tiến độ", AutoSize = true, Dock = DockStyle.Right };
            analyze.Click += AnalyzeProgress_Click;
            pnlHeader.Controls.Add(analyze);

            // Compact Summary Comparison Banner
            Panel pnlSummary = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(34f * scale),
                BackColor = Color.FromArgb(236, 253, 245),
                Padding = new Padding((int)(10 * scale), (int)(5 * scale), (int)(10 * scale), (int)(5 * scale)),
                Margin = new Padding(0, 0, 0, (int)(6 * scale))
            };
            lblComp = new Label
            {
                Text = "Đang tải dữ liệu tiến trình...",
                Font = UITheme.FontSmallBold,
                ForeColor = Color.FromArgb(6, 95, 70),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            pnlSummary.Controls.Add(lblComp);

            dgvProgress = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true };
            UITheme.StyleDataGridView(dgvProgress);
            dgvProgress.RowTemplate.Height = (int)Math.Round(34f * scale);
            dgvProgress.ColumnHeadersHeight = (int)Math.Round(34f * scale);

            dgvProgress.Columns.Add(UITheme.CreateFillColumn("Date", "Ngày đo", 11f, 88));
            dgvProgress.Columns.Add(UITheme.CreateFillColumn("Weight", "Cân nặng", 10f, 82));
            dgvProgress.Columns.Add(UITheme.CreateFillColumn("Height", "Chiều cao", 11f, 88));
            dgvProgress.Columns.Add(UITheme.CreateFillColumn("BMI", "BMI", 7f, 58));
            dgvProgress.Columns.Add(UITheme.CreateFillColumn("Fat", "Tỷ lệ mỡ", 10f, 80));
            dgvProgress.Columns.Add(UITheme.CreateFillColumn("Muscle", "Cơ bắp (kg)", 12f, 96));
            dgvProgress.Columns.Add(UITheme.CreateFillColumn("Measure", "Ngực / Eo / Mông", 16f, 128));
            dgvProgress.Columns.Add(UITheme.CreateFillColumn("Arm", "Bắp tay", 9f, 74));
            dgvProgress.Columns.Add(UITheme.CreateFillColumn("PT", "Người đo", 14f, 110));

            dgvProgress.SelectionChanged += (s, e) =>
            {
                if (dgvProgress.SelectedRows.Count > 0)
                {
                    int rowIdx = dgvProgress.SelectedRows[0].Index;
                    if (rowIdx >= 0 && rowIdx < _historyDesc.Count)
                    {
                        int id = _historyDesc[rowIdx].ProgressID;
                        int ascIdx = _historyAsc.FindIndex(p => p.ProgressID == id);
                        if (ascIdx != _selectedAscIndex)
                        {
                            _selectedAscIndex = ascIdx;
                            pnlChartCanvas?.Invalidate();
                        }
                    }
                }
            };

            card.Controls.Add(dgvProgress);
            card.Controls.Add(pnlSummary);
            card.Controls.Add(pnlHeader);

            return card;
        }

        private void LoadProgressData()
        {
            if (dgvProgress == null) return;
            dgvProgress.Rows.Clear();

            try
            {
                _historyDesc = MemberService.Instance.GetProgressHistory()
                    .OrderByDescending(p => p.RecordDate)
                    .ThenByDescending(p => p.ProgressID)
                    .ToList();

                _historyAsc = _historyDesc
                    .OrderBy(p => p.RecordDate)
                    .ThenBy(p => p.ProgressID)
                    .ToList();

                if (_historyDesc.Count > 0)
                {
                    foreach (var p in _historyDesc)
                    {
                        dgvProgress.Rows.Add(
                            p.RecordDate.ToString("dd/MM/yyyy"),
                            $"{p.Weight:0.0} kg",
                            $"{p.Height:0.#} cm",
                            $"{p.BMI:0.0}",
                            $"{p.BodyFat:0.0}%",
                            $"{p.MuscleMass:0.0} kg",
                            $"{p.Chest:0} / {p.Waist:0} / {p.Hip:0} cm",
                            $"{p.Arm:0.0} cm",
                            p.PT?.FullName ?? "Tự đo"
                        );
                    }

                    // 5 thẻ chỉ số trên cùng
                    var latest = _historyDesc.First();
                    var first = _historyDesc.Last();

                    lblWeightVal.Text = $"{latest.Weight:0.0} kg";
                    lblHeightVal.Text = $"{latest.Height:0.#} cm";
                    lblBMIVal.Text = $"{latest.BMI:0.0}";
                    lblBMISub.Text = latest.BMI < 18.5m ? "Gầy" : (latest.BMI <= 24.9m ? "Cân đối" : "Thừa cân");
                    lblFatVal.Text = $"{latest.BodyFat:0.0} %";
                    lblMuscleVal.Text = $"{latest.MuscleMass:0.0} kg";

                    if (_historyDesc.Count >= 2)
                    {
                        decimal wDiff = latest.Weight - first.Weight;
                        decimal fDiff = latest.BodyFat - first.BodyFat;
                        decimal mDiff = latest.MuscleMass - first.MuscleMass;

                        lblWeightSub.Text = wDiff == 0
                            ? "Không đổi so với ban đầu"
                            : (wDiff < 0 ? $"▼ Giảm {Math.Abs(wDiff):0.0} kg" : $"▲ Tăng +{wDiff:0.0} kg");
                        lblFatSub.Text = fDiff == 0
                            ? "Body Fat ổn định"
                            : (fDiff < 0 ? $"▼ Giảm {Math.Abs(fDiff):0.0}%" : $"▲ Tăng +{fDiff:0.0}%");
                        lblMuscleSub.Text = mDiff == 0
                            ? "Muscle Mass ổn định"
                            : (mDiff > 0 ? $"▲ Tăng +{mDiff:0.0} kg" : $"▼ Giảm {Math.Abs(mDiff):0.0} kg");

                        string wText = wDiff <= 0 ? $"Giảm {Math.Abs(wDiff):0.0} kg" : $"Tăng +{wDiff:0.0} kg";
                        string fText = fDiff <= 0 ? $"Giảm {Math.Abs(fDiff):0.0}%" : $"Tăng +{fDiff:0.0}%";
                        string mText = mDiff >= 0 ? $"Tăng +{mDiff:0.0} kg" : $"Giảm {Math.Abs(mDiff):0.0} kg";

                        lblComp.Text = $"Tiến trình ({first.RecordDate:dd/MM/yyyy} → {latest.RecordDate:dd/MM/yyyy}):   Cân nặng: {wText}   |   Mỡ: {fText}   |   Cơ: {mText}";
                    }
                    else
                    {
                        lblWeightSub.Text = "Chỉ số gần nhất";
                        lblFatSub.Text = "Body Fat";
                        lblMuscleSub.Text = "Muscle Mass";
                        lblComp.Text = $"Lần đo gần nhất ngày {latest.RecordDate:dd/MM/yyyy}. Hãy duy trì luyện tập và đo lại định kỳ để theo dõi xu hướng trên biểu đồ!";
                    }

                    _selectedAscIndex = _historyAsc.Count - 1;
                }
                else
                {
                    dgvProgress.Rows.Add("--", "-- kg", "-- cm", "--", "--%", "-- kg", "--", "--", "Chưa có dữ liệu");
                    lblComp.Text = "💡 Chưa có dữ liệu đo chỉ số InBody.";
                    _selectedAscIndex = -1;
                }
            }
            catch
            {
                dgvProgress.Rows.Add("--", "Lỗi CSDL", "--", "--", "--", "--", "--", "--", "--");
            }

            pnlChartCanvas?.Invalidate();
        }
    }
}
