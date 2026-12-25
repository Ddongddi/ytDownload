using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class MainWindow : Form
{
    private readonly Settings settings = Settings.Load();
    private readonly Tools tools;
    private readonly RoundedInputBox linksBox;
    private readonly TextBox links;
    private readonly RoundedInputBox folderBox;
    private readonly TextBox folder;
    private readonly RoundedComboBox format = new RoundedComboBox();
    private readonly DoubleBufferedGrid queue = new DoubleBufferedGrid();
    private readonly StatusPill toolBadge = new StatusPill();
    private readonly RoundedButton updateButton;
    private Version availableUpdate;
    private readonly Label queueCount = new Label();
    private readonly Label status = new Label();
    private readonly CardPanel statusCard = new CardPanel();
    private readonly TextBox detail = new TextBox();
    private readonly RoundedButton start, stop, cancel, retry, remove, openFile, openFolder, configure, telemetryBtn, browse, addBtn, pasteBtn;
    private readonly Font titleFont = new Font("Segoe UI", 15F, FontStyle.Bold);
    private readonly Font sectionFont = new Font("Malgun Gothic", 9.5F, FontStyle.Bold);
    private readonly Font bodyFont = new Font("Malgun Gothic", 9F, FontStyle.Regular);
    private readonly Font bodyBoldFont = new Font("Malgun Gothic", 9F, FontStyle.Bold);
    private readonly Font smallFont = new Font("Malgun Gothic", 8.25F, FontStyle.Regular);
    private readonly Font badgeFont = new Font("Malgun Gothic", 8.25F, FontStyle.Bold);
    private Color statusDotColor = Theme.Accent;
    private int hoverRow = -1;
    private bool busy, stopping, closing, installing;
    private Download active;
    private const int UrlColumn = 0, PlaylistColumn = 1, StateColumn = 2, CountColumn = 3;

    public MainWindow(bool setup)
    {
        tools = new Tools(settings);
        Text = "ytDownload";
        Font = bodyFont;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(880, 680);
        MinimumSize = new Size(760, 600);
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;
        DoubleBuffered = true;
        Icon = Theme.CreateAppIcon();
        HandleCreated += delegate { Theme.ApplyWindowChrome(this); };

        var horizontal = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        var right = AnchorStyles.Top | AnchorStyles.Right;
        var bottomLeft = AnchorStyles.Bottom | AnchorStyles.Left;
        var bottomRight = AnchorStyles.Bottom | AnchorStyles.Right;
        var bottomStretch = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        // Header
        var brandBadge = new Panel { BackColor = Theme.Canvas };
        brandBadge.SetBounds(24, 19, 36, 36);
        brandBadge.Paint += delegate(object s, PaintEventArgs e)
        {
            Theme.DrawBrandBadge(e.Graphics, new Rectangle(0, 0, brandBadge.Width - 1, brandBadge.Height - 1));
        };
        Controls.Add(brandBadge);

        var heading = new Label
        {
            Text = "ytDownload",
            Font = titleFont,
            ForeColor = Theme.Ink,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(70, 12)
        };
        Controls.Add(heading);

        var subtitle = new Label
        {
            Text = "YouTube 영상 · 음원 다운로더   v" + Updater.Current,
            Font = smallFont,
            ForeColor = Theme.InkSecondary,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(71, 41)
        };
        Controls.Add(subtitle);
        subtitle.BringToFront();

        updateButton = MakeButton("업데이트", 388, 20, 134, 34, right, ButtonTone.Tinted, ButtonGlyph.Download,
            async delegate { await InstallUpdate(); });
        updateButton.Visible = false;
        Controls.Add(updateButton);

        toolBadge.Font = badgeFont;
        toolBadge.SetBounds(530, 23, 110, 28);
        toolBadge.Anchor = right;
        toolBadge.SetState("도구 확인 중…", Theme.NeutralBg, Theme.NeutralFg);
        Controls.Add(toolBadge);

        telemetryBtn = MakeButton("오류 보고", 648, 20, 96, 34, right, ButtonTone.Secondary, ButtonGlyph.None,
            delegate { PromptTelemetryConsent(); });
        Controls.Add(telemetryBtn);

        configure = MakeButton("도구 설정", 752, 20, 104, 34, right, ButtonTone.Secondary, ButtonGlyph.Settings,
            async delegate { await Configure(); });
        Controls.Add(configure);

        // Card 1: Links & Options
        var inputCard = new CardPanel { Anchor = horizontal };
        inputCard.SetBounds(24, 68, 832, 178);
        Controls.Add(inputCard);

        inputCard.Controls.Add(new Label
        {
            Text = "링크 입력",
            Font = sectionFont,
            ForeColor = Theme.Ink,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(18, 14)
        });
        inputCard.Controls.Add(new Label
        {
            Text = "한 줄에 하나씩 입력  ·  Ctrl+Enter로 바로 추가",
            Font = smallFont,
            ForeColor = Theme.InkMuted,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(88, 16)
        });

        pasteBtn = MakeButton("붙여넣기", 726, 10, 88, 26, right, ButtonTone.Subtle, ButtonGlyph.Paste, delegate { PasteLinks(); });
        pasteBtn.Font = smallFont;
        pasteBtn.Radius = 6;
        inputCard.Controls.Add(pasteBtn);

        linksBox = new RoundedInputBox(true, "https://www.youtube.com/watch?v=... 또는 재생목록 링크를 붙여넣으세요");
        linksBox.SetBounds(18, 42, 686, 68);
        linksBox.Anchor = horizontal;
        links = linksBox.Inner;
        links.Font = bodyFont;
        links.KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                AddLinks();
            }
        };
        inputCard.Controls.Add(linksBox);

        addBtn = MakeButton("목록 추가", 714, 42, 100, 68, right, ButtonTone.Tinted, ButtonGlyph.Plus, delegate { AddLinks(); });
        addBtn.Font = bodyBoldFont;
        inputCard.Controls.Add(addBtn);

        var inputDivider = new Panel { BackColor = Theme.Divider, Anchor = horizontal };
        inputDivider.SetBounds(18, 121, 796, 1);
        inputCard.Controls.Add(inputDivider);

        inputCard.Controls.Add(new Label
        {
            Text = "형식",
            Font = smallFont,
            ForeColor = Theme.InkSecondary,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(18, 140)
        });
        format.Font = bodyFont;
        format.Items.AddRange(Download.Formats);
        format.SelectedIndex = settings.Format >= 0 && settings.Format < format.Items.Count ? settings.Format : 0;
        format.SetBounds(52, 131, 186, 34);
        inputCard.Controls.Add(format);

        inputCard.Controls.Add(new Label
        {
            Text = "저장 위치",
            Font = smallFont,
            ForeColor = Theme.InkSecondary,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(254, 140)
        });
        folderBox = new RoundedInputBox(false, "다운로드 저장 폴더 경로");
        folderBox.SetBounds(316, 131, 388, 34);
        folderBox.Anchor = horizontal;
        folder = folderBox.Inner;
        folder.Font = bodyFont;
        folder.Text = settings.Folder;
        inputCard.Controls.Add(folderBox);

        browse = MakeButton("폴더 선택", 714, 131, 100, 34, right, ButtonTone.Secondary, ButtonGlyph.Folder, delegate
        {
            using (var dialog = new FolderBrowserDialog { SelectedPath = folder.Text, Description = "다운로드 저장 폴더" })
                if (dialog.ShowDialog(this) == DialogResult.OK) folder.Text = dialog.SelectedPath;
        });
        inputCard.Controls.Add(browse);

        // Card 2: Download Queue
        var queueCard = new CardPanel { Anchor = horizontal | AnchorStyles.Bottom };
        queueCard.SetBounds(24, 258, 832, 260);
        Controls.Add(queueCard);

        queueCard.Controls.Add(new Label
        {
            Text = "다운로드 대기열",
            Font = sectionFont,
            ForeColor = Theme.Ink,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(18, 14)
        });
        queueCount.Text = "0개 항목";
        queueCount.Font = smallFont;
        queueCount.ForeColor = Theme.InkMuted;
        queueCount.BackColor = Theme.Surface;
        queueCount.AutoSize = true;
        queueCount.Location = new Point(126, 16);
        queueCard.Controls.Add(queueCount);

        retry = MakeButton("재시도", 646, 9, 82, 28, right, ButtonTone.Secondary, ButtonGlyph.Retry, delegate { Retry(); });
        retry.Font = smallFont;
        retry.Radius = 6;
        queueCard.Controls.Add(retry);

        remove = MakeButton("삭제", 736, 9, 78, 28, right, ButtonTone.Danger, ButtonGlyph.Trash, delegate { RemoveSelected(); });
        remove.Font = smallFont;
        remove.Radius = 6;
        queueCard.Controls.Add(remove);

        var queueDivider = new Panel { BackColor = Theme.Divider, Anchor = horizontal };
        queueDivider.SetBounds(1, 45, 830, 1);
        queueCard.Controls.Add(queueDivider);

        ConfigureQueueGrid();
        queue.SetBounds(2, 46, 828, 206);
        queue.Anchor = horizontal | AnchorStyles.Bottom;
        queueCard.Controls.Add(queue);

        // Card 3: Status & Details
        statusCard.Anchor = bottomStretch;
        statusCard.SetBounds(24, 530, 832, 76);
        statusCard.Paint += delegate(object s, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(statusDotColor))
                e.Graphics.FillEllipse(b, 18, 16, 8, 8);
        };
        Controls.Add(statusCard);

        status.SetBounds(32, 10, 782, 20);
        status.Anchor = horizontal;
        status.Font = bodyBoldFont;
        status.ForeColor = Theme.Ink;
        status.BackColor = Theme.Surface;
        statusCard.Controls.Add(status);

        detail.Multiline = true;
        detail.ReadOnly = true;
        detail.ScrollBars = ScrollBars.None;
        detail.SetBounds(18, 34, 796, 34);
        detail.Anchor = horizontal;
        detail.BorderStyle = BorderStyle.None;
        detail.BackColor = Theme.Surface;
        detail.ForeColor = Theme.InkSecondary;
        detail.Font = smallFont;
        detail.TextChanged += delegate { UpdateDetailScrollBar(); };
        detail.Resize += delegate { UpdateDetailScrollBar(); };
        statusCard.Controls.Add(detail);

        // Bottom Action Bar
        start = MakeButton("다운로드 시작", 24, 620, 148, 40, bottomLeft, ButtonTone.Primary, ButtonGlyph.Download,
            async delegate { await StartQueue(); });
        start.Font = sectionFont;
        Controls.Add(start);

        cancel = MakeButton("현재 취소", 182, 620, 104, 40, bottomLeft, ButtonTone.Danger, ButtonGlyph.Cancel, delegate { CancelCurrent(); });
        Controls.Add(cancel);

        stop = MakeButton("전체 중지", 294, 620, 104, 40, bottomLeft, ButtonTone.Danger, ButtonGlyph.Stop, delegate { StopQueue(); });
        Controls.Add(stop);

        openFile = MakeButton("파일 열기", 636, 620, 106, 40, bottomRight, ButtonTone.Secondary, ButtonGlyph.File,
            delegate { if (Selected != null) Open(Selected.LastFile); });
        Controls.Add(openFile);

        openFolder = MakeButton("폴더 열기", 750, 620, 106, 40, bottomRight, ButtonTone.Secondary, ButtonGlyph.Folder,
            delegate { Open(Selected != null && Selected.Folder != null ? Selected.Folder : folder.Text); });
        Controls.Add(openFolder);

        SetControls();
        UpdateQueueSummary();
        UpdateTelemetryButton();

        Shown += async delegate
        {
            try
            {
                tools.Refresh();
                UpdateToolBadge();
                if (tools.Missing().Length == 0)
                    SetStatus("준비됨 · 링크를 입력하고 다운로드를 시작하세요.", Theme.Accent);
                else
                    SetStatus("도구 설정에서 필요한 프로그램을 설치하세요.", Theme.WarningFg);
                if (settings.TelemetryConsent == null) PromptTelemetryConsent();
                if (setup && tools.Missing().Length > 0) await Configure();
                links.Focus();
                await CheckUpdates();
            }
            catch (Exception ex)
            {
                Telemetry.ReportError(settings, tools, "startup", ex.GetType().Name, ex.Message, settings.Format, false);
                ShowError(ex.Message);
            }
        };
        FormClosing += OnClosing;
    }

    private async Task CheckUpdates()
    {
        try
        {
            if (!Updater.Installed()) return;
            await Updater.CleanUp();
            var version = await Updater.Check();
            if (IsDisposed || version == null) return;
            availableUpdate = version;
            updateButton.Text = "업데이트 v" + version;
            updateButton.Enabled = !busy && !installing;
            updateButton.Visible = true;
        }
        catch (Exception)
        {
            // A network failure must not prevent offline use of the downloader.
        }
    }

    private async Task InstallUpdate()
    {
        if (busy || installing || availableUpdate == null) return;
        if (!string.IsNullOrWhiteSpace(links.Text) ||
            queue.Rows.Cast<DataGridViewRow>().Any(row => (string)row.Cells[StateColumn].Value == "대기"))
        {
            SetStatus("대기 중인 링크를 처리한 후 업데이트하세요.", Theme.WarningFg);
            return;
        }
        installing = true;
        SetControls();
        SetStatus("업데이트를 내려받고 서명을 확인하는 중…", Theme.Accent);
        try
        {
            string file = await Updater.Download(availableUpdate);
            Updater.Install(file);
        }
        catch (Exception ex)
        {
            SetStatus("업데이트 실패 · 다시 시도하세요.", Theme.DangerFg);
            ShowError(ex.Message);
            return;
        }
        finally
        {
            installing = false;
            SetControls();
        }
        Close();
    }

    private void ConfigureQueueGrid()
    {
        queue.BackgroundColor = Theme.Surface;
        queue.BorderStyle = BorderStyle.None;
        queue.CellBorderStyle = DataGridViewCellBorderStyle.None;
        queue.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
        queue.GridColor = Theme.Divider;
        queue.RowHeadersVisible = false;
        queue.AllowUserToAddRows = queue.AllowUserToDeleteRows = queue.AllowUserToResizeRows = false;
        queue.AllowUserToResizeColumns = false;
        queue.MultiSelect = false;
        queue.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        queue.ColumnHeadersVisible = true;
        queue.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        queue.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        queue.ColumnHeadersHeight = 36;
        queue.RowTemplate.Height = 42;
        queue.EnableHeadersVisualStyles = false;

        queue.ColumnHeadersDefaultCellStyle.BackColor = Theme.SurfaceMuted;
        queue.ColumnHeadersDefaultCellStyle.ForeColor = Theme.InkSecondary;
        queue.ColumnHeadersDefaultCellStyle.Font = badgeFont;
        queue.ColumnHeadersDefaultCellStyle.Padding = new Padding(12, 0, 8, 0);
        queue.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.SurfaceMuted;
        queue.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.InkSecondary;

        queue.DefaultCellStyle.BackColor = Theme.Surface;
        queue.DefaultCellStyle.ForeColor = Theme.Ink;
        queue.DefaultCellStyle.Font = bodyFont;
        queue.DefaultCellStyle.SelectionBackColor = Theme.AccentSoft;
        queue.DefaultCellStyle.SelectionForeColor = Theme.Ink;
        queue.DefaultCellStyle.Padding = new Padding(12, 0, 8, 0);

        var urlCol = new DataGridViewTextBoxColumn
        {
            HeaderText = "링크 / 제목",
            ReadOnly = true,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        };
        var playlistCol = new DataGridViewCheckBoxColumn
        {
            HeaderText = "목록 전체",
            Width = 88
        };
        playlistCol.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        playlistCol.HeaderCell.Style.Padding = new Padding(0);

        var stateCol = new DataGridViewTextBoxColumn
        {
            HeaderText = "상태",
            Width = 172,
            ReadOnly = true
        };
        stateCol.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        stateCol.HeaderCell.Style.Padding = new Padding(0);

        var countCol = new DataGridViewTextBoxColumn
        {
            HeaderText = "완료 / 실패",
            Width = 96,
            ReadOnly = true
        };
        countCol.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        countCol.HeaderCell.Style.Padding = new Padding(0);
        countCol.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        countCol.DefaultCellStyle.ForeColor = Theme.InkSecondary;
        countCol.DefaultCellStyle.Padding = new Padding(0);

        queue.Columns.Add(urlCol);
        queue.Columns.Add(playlistCol);
        queue.Columns.Add(stateCol);
        queue.Columns.Add(countCol);
        foreach (DataGridViewColumn col in queue.Columns) col.SortMode = DataGridViewColumnSortMode.NotSortable;

        queue.CurrentCellDirtyStateChanged += delegate
        {
            if (queue.IsCurrentCellDirty) queue.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        queue.SelectionChanged += delegate { RefreshSelection(); };
        queue.RowsAdded += delegate { UpdateQueueSummary(); queue.Invalidate(); };
        queue.RowsRemoved += delegate { UpdateQueueSummary(); RefreshSelection(); queue.Invalidate(); };
        queue.CellMouseEnter += delegate(object s, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex != hoverRow)
            {
                int prev = hoverRow;
                hoverRow = e.RowIndex;
                if (prev >= 0 && prev < queue.Rows.Count) queue.InvalidateRow(prev);
                if (hoverRow >= 0 && hoverRow < queue.Rows.Count) queue.InvalidateRow(hoverRow);
            }
        };
        queue.MouseLeave += delegate
        {
            if (hoverRow >= 0 && hoverRow < queue.Rows.Count)
            {
                int prev = hoverRow;
                hoverRow = -1;
                queue.InvalidateRow(prev);
            }
            else hoverRow = -1;
        };
        queue.KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete && remove.Enabled)
            {
                e.Handled = true;
                RemoveSelected();
            }
        };
        queue.CellPainting += OnQueueCellPainting;
        queue.Paint += OnQueuePaintEmptyState;
    }

    private void OnQueueCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex == -1 && e.ColumnIndex >= 0)
        {
            e.PaintBackground(e.CellBounds, false);
            e.PaintContent(e.CellBounds);
            using (var pen = new Pen(Theme.Border, 1f))
                e.Graphics.DrawLine(pen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);
            e.Handled = true;
            return;
        }
        if (e.RowIndex < 0) return;

        bool selected = (e.State & DataGridViewElementStates.Selected) == DataGridViewElementStates.Selected;
        bool hovered = e.RowIndex == hoverRow && !selected;
        Color rowBg = selected ? Theme.AccentSoft : hovered ? Theme.SurfaceMuted : Theme.Surface;

        using (var bg = new SolidBrush(rowBg))
            e.Graphics.FillRectangle(bg, e.CellBounds);
        using (var line = new Pen(Theme.Divider, 1f))
            e.Graphics.DrawLine(line, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);

        if (e.ColumnIndex == StateColumn)
        {
            string text = Convert.ToString(e.FormattedValue) ?? "";
            Color pillBg, pillFg;
            ResolveStateColors(text, out pillBg, out pillFg);

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            double percent;
            bool hasPercent = TryExtractPercent(text, out percent);

            var pillRect = new Rectangle(e.CellBounds.X + 12, e.CellBounds.Y + 8, e.CellBounds.Width - 24, e.CellBounds.Height - 16);
            using (var path = Theme.RoundedRect(pillRect, pillRect.Height / 2))
            using (var fill = new SolidBrush(pillBg))
                e.Graphics.FillPath(fill, path);

            if (hasPercent && percent > 0)
            {
                int fillW = (int)Math.Round(pillRect.Width * Math.Min(100.0, percent) / 100.0);
                var progRect = new Rectangle(pillRect.X, pillRect.Y, fillW, pillRect.Height);
                using (var clipPath = Theme.RoundedRect(pillRect, pillRect.Height / 2))
                {
                    var state = e.Graphics.Save();
                    e.Graphics.SetClip(clipPath);
                    using (var progBrush = new SolidBrush(Color.FromArgb(42, Theme.Accent)))
                        e.Graphics.FillRectangle(progBrush, progRect);
                    e.Graphics.Restore(state);
                }
            }

            TextRenderer.DrawText(e.Graphics, text, badgeFont, pillRect, pillFg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            e.Handled = true;
            return;
        }

        if (e.ColumnIndex == UrlColumn)
        {
            var textRect = new Rectangle(e.CellBounds.X + 12, e.CellBounds.Y, e.CellBounds.Width - 20, e.CellBounds.Height);
            TextRenderer.DrawText(e.Graphics, Convert.ToString(e.FormattedValue) ?? "", bodyFont, textRect, Theme.Ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            e.Handled = true;
            return;
        }
        if (e.ColumnIndex == CountColumn)
        {
            TextRenderer.DrawText(e.Graphics, Convert.ToString(e.FormattedValue) ?? "", bodyFont, e.CellBounds, Theme.InkSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            e.Handled = true;
            return;
        }

        e.Paint(e.CellBounds, DataGridViewPaintParts.ContentForeground);
        e.Handled = true;
    }

    private void OnQueuePaintEmptyState(object sender, PaintEventArgs e)
    {
        if (queue.Rows.Count > 0) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        int top = queue.ColumnHeadersHeight;
        int areaHeight = Math.Max(0, queue.ClientSize.Height - top);
        if (areaHeight < 70) return;

        int cx = queue.ClientSize.Width / 2;
        int cy = top + areaHeight / 2 - 4;

        var badgeRect = new Rectangle(cx - 20, cy - 42, 40, 40);
        using (var path = Theme.RoundedRect(badgeRect, 12))
        using (var bg = new SolidBrush(Theme.AccentSoft))
            g.FillPath(bg, path);

        using (var pen = new Pen(Theme.Accent, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            g.DrawLine(pen, cx, cy - 30, cx, cy - 16);
            g.DrawLines(pen, new[] { new PointF(cx - 5f, cy - 21f), new PointF(cx, cy - 16f), new PointF(cx + 5f, cy - 21f) });
            g.DrawLine(pen, cx - 7f, cy - 11f, cx + 7f, cy - 11f);
        }

        var titleRect = new Rectangle(24, cy + 6, queue.ClientSize.Width - 48, 22);
        TextRenderer.DrawText(g, "아직 추가된 링크가 없습니다", sectionFont, titleRect, Theme.Ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        var hintRect = new Rectangle(24, cy + 28, queue.ClientSize.Width - 48, 20);
        TextRenderer.DrawText(g, "위 입력창에 YouTube 링크를 붙여넣고 목록 추가를 누르세요", smallFont, hintRect, Theme.InkMuted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private static void ResolveStateColors(string text, out Color bg, out Color fg)
    {
        if (text == "완료" || text == "저장됨") { bg = Theme.SuccessBg; fg = Theme.SuccessFg; return; }
        if (text == "실패" || text == "취소됨") { bg = Theme.DangerBg; fg = Theme.DangerFg; return; }
        if (text == "부분 완료" || text == "요청 제한") { bg = Theme.WarningBg; fg = Theme.WarningFg; return; }
        if (text == "대기") { bg = Theme.NeutralBg; fg = Theme.NeutralFg; return; }
        bg = Theme.AccentSoft;
        fg = Theme.Accent;
    }

    private static bool TryExtractPercent(string text, out double percent)
    {
        percent = 0;
        var m = Regex.Match(text, @"(\d+(?:\.\d+)?)%");
        return m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out percent);
    }

    private RoundedButton MakeButton(string text, int x, int y, int width, int height, AnchorStyles anchor,
        ButtonTone tone, ButtonGlyph glyph, EventHandler click)
    {
        var button = new RoundedButton
        {
            Text = text,
            Anchor = anchor,
            Tone = tone,
            Glyph = glyph,
            Font = bodyFont
        };
        button.SetBounds(x, y, width, height);
        button.Click += click;
        return button;
    }

    private void SetStatus(string message, Color dotColor)
    {
        status.Text = message;
        statusDotColor = dotColor;
        statusCard.Invalidate();
    }

    private void UpdateToolBadge()
    {
        int missing = tools.Missing().Length;
        if (missing == 0)
            toolBadge.SetState("도구 준비됨", Theme.SuccessBg, Theme.SuccessFg);
        else
            toolBadge.SetState("도구 " + missing + "개 필요", Theme.WarningBg, Theme.WarningFg);
    }

    private void UpdateTelemetryButton()
    {
        if (telemetryBtn == null) return;
        telemetryBtn.Text = settings.TelemetryConsent == true ? "오류 보고 켬" : "오류 보고 끔";
        telemetryBtn.Tone = settings.TelemetryConsent == true ? ButtonTone.Subtle : ButtonTone.Secondary;
    }

    private void PromptTelemetryConsent()
    {
        using (var dialog = new ConsentDialog(settings.TelemetryConsent))
        {
            dialog.ShowDialog(this);
            settings.TelemetryConsent = dialog.ConsentGranted;
            try { settings.Save(); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            UpdateTelemetryButton();
        }
    }

    private void UpdateQueueSummary()
    {
        int total = queue.Rows.Count;
        int done = queue.Rows.Cast<DataGridViewRow>().Count(r => Convert.ToString(r.Cells[StateColumn].Value) == "완료");
        int failed = queue.Rows.Cast<DataGridViewRow>().Count(r =>
        {
            string s = Convert.ToString(r.Cells[StateColumn].Value);
            return s == "실패" || s == "부분 완료" || s == "요청 제한";
        });
        var parts = new List<string> { total + "개 항목" };
        if (done > 0) parts.Add("완료 " + done);
        if (failed > 0) parts.Add("실패 " + failed);
        queueCount.Text = string.Join("  ·  ", parts);
    }

    private void UpdateDetailScrollBar()
    {
        if (!detail.IsHandleCreated) return;
        int lineCount = detail.GetLineFromCharIndex(detail.TextLength) + 1;
        int visibleLines = Math.Max(1, detail.ClientSize.Height / Math.Max(1, detail.Font.Height));
        ScrollBars desired = lineCount > visibleLines ? ScrollBars.Vertical : ScrollBars.None;
        if (detail.ScrollBars != desired) detail.ScrollBars = desired;
    }

    private void PasteLinks()
    {
        try
        {
            if (!Clipboard.ContainsText()) return;
            string clip = Clipboard.GetText().Trim();
            if (clip.Length == 0) return;
            links.Text = string.IsNullOrWhiteSpace(links.Text)
                ? clip
                : links.Text.TrimEnd() + Environment.NewLine + clip;
            links.SelectionStart = links.TextLength;
            links.Focus();
        }
        catch (Exception) { }
    }

    private void RemoveSelected()
    {
        if (queue.CurrentRow != null) queue.Rows.Remove(queue.CurrentRow);
    }

    public void ShowExisting()
    {
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Program.ShowWindow(Handle, 5);
        Activate();
        Program.SetForegroundWindow(Handle);
    }

    private void ShowError(string text)
    {
        MessageBox.Show(this, text, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void Open(string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            if (!File.Exists(path) && !Directory.Exists(path)) throw new IOException("경로를 찾을 수 없습니다.");
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private Download Selected { get { return queue.CurrentRow == null ? null : queue.CurrentRow.Tag as Download; } }

    private void RefreshSelection()
    {
        if (retry == null) return;
        var item = Selected;
        retry.Enabled = !busy && !installing && item != null && (item.Failed > 0 || item.Cancelled || item.Limited);
        remove.Enabled = !busy && !installing && item != null;
        openFile.Enabled = item != null && item.LastFile != null;
        detail.Text = item == null ? "" : string.Join("\r\n",
            new[] { item.Title, item.Error, item.LastFile ?? item.Url }.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    private void SetControls()
    {
        start.Enabled = !busy && !installing;
        start.Text = busy ? "다운로드 중…" : "다운로드 시작";
        browse.Enabled = configure.Enabled = folder.Enabled = format.Enabled = !busy && !installing;
        addBtn.Enabled = pasteBtn.Enabled = !installing;
        links.Enabled = !installing;
        updateButton.Enabled = !busy && !installing;
        queue.Columns[PlaylistColumn].ReadOnly = busy;
        cancel.Enabled = busy && !stopping && active != null;
        stop.Enabled = busy && !stopping;
        RefreshSelection();
    }

    private void AddLinks()
    {
        var invalid = new List<string>();
        var existing = new HashSet<string>(queue.Rows.Cast<DataGridViewRow>().Select(row => ((Download)row.Tag).Url));
        int added = 0;
        foreach (string line in links.Lines)
        {
            string url = line.Trim();
            if (url.Length == 0) continue;
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                url.Any(char.IsWhiteSpace) || url.Any(char.IsControl))
            {
                invalid.Add(line);
                continue;
            }
            if (!existing.Add(url)) continue;
            var item = new Download(url);
            int index = queue.Rows.Add(url, item.Playlist, "대기", "0 / 0");
            queue.Rows[index].Tag = item;
            added++;
        }
        links.Text = string.Join(Environment.NewLine, invalid);
        if (!busy && (added > 0 || invalid.Count > 0))
            SetStatus(added + "개 추가" + (invalid.Count > 0 ? " · 올바른 주소를 확인하세요." : ""),
                invalid.Count > 0 ? Theme.WarningFg : Theme.Accent);
        UpdateQueueSummary();
        RefreshSelection();
    }

    private async Task Configure()
    {
        if (installing || busy) return;
        installing = true;
        SetControls();
        try
        {
            tools.Refresh();
            var missing = tools.Missing();
            if (missing.Length > 0 && tools.HasWinGet)
            {
                string prompt = "필요한 도구를 WinGet으로 설치할까요?\r\n\r\n" + string.Join(", ", missing)
                    + "\r\n\r\n설치 시 패키지 및 원본 사용 약관에 동의합니다. 아니요를 선택하면 직접 지정할 수 있습니다.";
                if (MessageBox.Show(this, prompt, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    foreach (string key in missing)
                    {
                        if (tools.Paths.ContainsKey(key)) continue;
                        SetStatus(key + " 설치 중…", Theme.Accent);
                        await tools.Install(key);
                    }
                    UpdateToolBadge();
                    SetStatus("도구 설치 완료", Theme.SuccessFg);
                    return;
                }
            }
            foreach (string key in Tools.Required)
            {
                string path;
                bool found = tools.Paths.TryGetValue(key, out path);
                if (missing.Length > 0 && found) continue;
                string question = key + "\r\n" + (found ? path : "실행 파일을 찾을 수 없습니다.") +
                    "\r\n\r\n실행 파일을 직접 선택할까요?";
                if (MessageBox.Show(this, question, Text, MessageBoxButtons.YesNo) != DialogResult.Yes) continue;
                using (var picker = new OpenFileDialog { FileName = key, Filter = key + "|" + key })
                {
                    if (picker.ShowDialog(this) != DialogResult.OK) continue;
                    if (!tools.Select(key, picker.FileName))
                        ShowError("실행 파일을 확인하세요. FFmpeg 폴더에는 ffprobe.exe도 필요합니다.");
                }
            }
            settings.Save();
            UpdateToolBadge();
            if (tools.Missing().Length == 0)
                SetStatus("준비됨", Theme.SuccessFg);
            else
                SetStatus("도구 설정에서 필요한 프로그램을 지정하세요.", Theme.WarningFg);
        }
        catch (Exception ex)
        {
            SetStatus("도구 설정 실패", Theme.DangerFg);
            Telemetry.ReportError(settings, tools, "configure", ex.GetType().Name, ex.Message, settings.Format, false);
            ShowError(ex.Message);
        }
        finally { installing = false; SetControls(); }
    }

    private void Retry()
    {
        var old = Selected;
        if (old == null || busy) return;
        var item = new Download(old.Url) { Playlist = old.Playlist, RetryItems = old.RetryItems };
        queue.CurrentRow.Tag = item;
        queue.CurrentRow.Cells[UrlColumn].Value = item.Url;
        queue.CurrentRow.Cells[StateColumn].Value = "대기";
        queue.CurrentRow.Cells[CountColumn].Value = "0 / 0";
        UpdateQueueSummary();
        RefreshSelection();
        SetStatus("다운로드 시작을 누르면 다시 시도합니다.", Theme.Accent);
    }

    private void CancelCurrent()
    {
        if (active != null)
        {
            SetStatus("다운로드를 중지하고 임시 파일을 정리하는 중…", Theme.WarningFg);
            active.Cancel();
        }
        cancel.Enabled = false;
    }

    private void StopQueue()
    {
        stopping = true;
        CancelCurrent();
        SetControls();
    }

    private async Task StartQueue()
    {
        if (busy || installing) return;
        AddLinks();
        queue.EndEdit();
        try
        {
            tools.Refresh();
            UpdateToolBadge();
            if (tools.Missing().Length != 0)
            {
                await Configure();
                if (tools.Missing().Length != 0) return;
            }
            if (queue.Rows.Count == 0) { SetStatus("다운로드할 링크를 추가하세요.", Theme.WarningFg); return; }
            if (!queue.Rows.Cast<DataGridViewRow>().Any(r => (string)r.Cells[StateColumn].Value == "대기"))
            {
                SetStatus("대기 중인 링크가 없습니다. 실패한 항목을 선택하고 재시도를 누르세요.", Theme.WarningFg);
                return;
            }
            string path = folder.Text.Trim();
            if (!Path.IsPathRooted(path) || path.Length < 3 || (path[1] != ':' && !path.StartsWith(@"\\")))
                throw new IOException("저장 폴더의 전체 경로를 입력하세요.");
            settings.Folder = Path.GetFullPath(path);
            Directory.CreateDirectory(settings.Folder);
            settings.Format = format.SelectedIndex;
            settings.Save();
            busy = true;
            stopping = false;
            SetControls();
            bool first = true;
            while (!stopping)
            {
                var row = queue.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => (string)r.Cells[StateColumn].Value == "대기");
                if (row == null) break;
                if (Download.OtherDownloaderRunning())
                {
                    SetStatus("다른 yt-dlp가 실행 중입니다. 종료 후 다운로드를 눌러 계속하세요.", Theme.WarningFg);
                    return;
                }
                active = (Download)row.Tag;
                active.Format = settings.Format;
                active.Folder = settings.Folder;
                active.Playlist = (bool)row.Cells[PlaylistColumn].Value;
                active.WaitBeforeDownload = !first;
                first = false;
                if (!active.Playlist) active.RetryItems = null;
                row.Cells[PlaylistColumn].ReadOnly = true;
                queue.CurrentCell = row.Cells[UrlColumn];
                await RunRow(row, active);
                if (active.Limited)
                {
                    SetStatus("요청 제한으로 중지했습니다. 잠시 후 재시도하세요.", Theme.WarningFg);
                    return;
                }
                active = null;
            }
            SetStatus(stopping ? "중지됨" : "모든 작업이 완료되었습니다.", stopping ? Theme.WarningFg : Theme.SuccessFg);
        }
        catch (Exception ex)
        {
            SetStatus("작업 중지", Theme.DangerFg);
            Telemetry.ReportError(settings, tools, "queue", ex.GetType().Name, ex.Message, settings.Format, false);
            ShowError(ex.Message);
        }
        finally
        {
            active = null;
            busy = false;
            SetControls();
            UpdateQueueSummary();
            if (closing) Close();
        }
    }

    private async Task RunRow(DataGridViewRow row, Download item)
    {
        SetStatus("다운로드 진행 중…", Theme.Accent);
        row.Cells[StateColumn].Value = "준비 중";
        SetControls();
        try
        {
            await Task.Run(() => item.Run(tools, (progress, transfer) =>
            {
                BeginInvoke(new Action(delegate
                {
                    if (active != item || item.Cancelled || item.Limited) return;
                    SetStatus(transfer == null ? progress : progress + " · " + transfer, Theme.Accent);
                    row.Cells[StateColumn].Value = progress;
                    if (item.Title != null) row.Cells[UrlColumn].Value = item.Title;
                    row.Cells[CountColumn].Value = item.Completed + " / " + item.Failed;
                    if (Selected == item) RefreshSelection();
                }));
            }));
        }
        catch (Exception ex)
        {
            item.Failed++;
            item.Error = ex.Message;
            if (item.Cancelled) ShowError(item.Error);
        }
        row.Cells[CountColumn].Value = item.Completed + " / " + item.Failed;
        row.Cells[StateColumn].Value = item.Limited ? "요청 제한" : item.Cancelled ? "취소됨" :
            item.Failed == 0 ? "완료" : item.Completed > 0 ? "부분 완료" : "실패";
        if (!item.Cancelled && (item.Failed > 0 || item.Limited))
        {
            Telemetry.ReportError(settings, tools, "download",
                item.Limited ? "rate_limit" : "download_failed",
                item.Error ?? "download failed", item.Format, item.Playlist);
        }
        UpdateQueueSummary();
        RefreshSelection();
    }

    private void OnClosing(object sender, FormClosingEventArgs e)
    {
        if (installing) { e.Cancel = true; return; }
        if (busy)
        {
            e.Cancel = true;
            closing = true;
            StopQueue();
            return;
        }
        settings.Folder = folder.Text;
        settings.Format = format.SelectedIndex;
        try { settings.Save(); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            titleFont.Dispose();
            sectionFont.Dispose();
            bodyFont.Dispose();
            bodyBoldFont.Dispose();
            smallFont.Dispose();
            badgeFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
