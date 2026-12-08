using System.Diagnostics;
using System.Drawing.Drawing2D;
using EcoCore.Core;

namespace EcoCore.UI;

public sealed class MainForm : Form
{
    private readonly Coordinator _co;
    private readonly AppSettings _st;

    private Panel _root = null!;
    private DetailPage? _detailPage;
    private int _mainPageHeight;
    private TopologyPanel _topo = null!;
    private Panel _header = null!;
    private Label _desc = null!;
    private Label _entryHint = null!;
    private TextBox _log = null!;
    private readonly List<EcoButton> _profileBtns = new();

    // 托盘图标全部走自己 P/Invoke 的 TrayIcon（WinForms 包装会吞掉错误码）
    private System.Windows.Forms.Timer _tick = null!;
    private BatteryState _battery = new();
    private bool _lastOnAc;
    private bool _allowExit;

    /// <summary>true = 正在把会话交给「以管理员身份重启」拉起的新实例，退出时不要恢复电源设置。</summary>
    private bool _handOverToNewInstance;

    private Panel? _footer;

    /// <summary>本进程是否以管理员身份运行（只读，启动时判一次）。</summary>
    private bool _isAdmin;

    /// <summary>当前选中的方案参数（主界面唯一的数据来源，精细调节改的就是它）。</summary>
    private EcoProfile _working = EcoProfile.Balanced();

    /// <summary>调试/截图用：强制以某个方案启动（不写盘）。</summary>
    public static EcoProfile? StartupProfileOverride;

    /// <summary>调试/截图用：启动后立刻打开「精细调节」窗口。</summary>
    public static bool StartupOpenDetail;
    /// <summary>截图/调试用：即使设置里勾了"只驻留托盘"，也别藏。</summary>
    public static bool StartupForceVisible;
    /// <summary>截图/调试用：强制不隐藏到托盘。</summary>
    public static bool ForceVisibleOnStart;

    /// <summary>开机自启拉起（--tray）：历史上表示「缩到托盘」。现已改为不强制隐藏，见 OnLoad。</summary>
    public static bool StartHiddenOnStart;

    /// <summary>--silent：强制隐藏到托盘（开机自启默认显示窗口，避免用户以为没启动）。</summary>
    public static bool StartupForceSilent;

    /// <summary>开机自启拉起（--resume）：启动后重新应用上次生效的方案。</summary>
    public static bool ResumeOnStart;

    private bool _built;

    private int _cw = 840;          // 内容宽度（设备像素）
    private int Px(int v) => Theme.Px(this, v);

    public MainForm()
    {
        _co = new Coordinator();
        _st = _co.Settings;
        _co.Log += AppendLog;

        Text = "节能核心 EcoCore";
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.BodyFont;
        StartPosition = FormStartPosition.CenterScreen;

        // 布局全部按 96 DPI 逻辑像素书写，再用手工换算到当前 DPI。
        // 用 AutoScaleMode.None 是为了避免 WinForms 二次缩放导致自绘文字错位。
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        Icon = LoadIcon();

        FormClosing += OnFormClosing;
    }

    /// <summary>第二个实例"再点一次图标"时用来唤醒本进程的信号量（Program 里创建）。</summary>
    public static EventWaitHandle? ShowSignal;

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (_built) return;
        _built = true;

        Trace($"OnLoad enter  args=[{string.Join(" ", Environment.GetCommandLineArgs().Skip(1))}]  Applied={_st.Applied}  方案={_st.ActiveProfileName}");
        StartShowListener();
        ApplyWindowSize();
        Trace("窗口尺寸就绪");
        BuildUi();
        Trace("BuildUi 完成");
        BuildTray();
        Trace("BuildTray 完成（托盘图标已注册）");

        // 把图标从 Win11 的「^」折叠区里捞出来（按可执行文件路径反查系统记录的图标条目）
        // 资源管理器登记图标条目有延迟，单次尝试经常「还没登记」，所以分三次试
        var trayTimer = new System.Windows.Forms.Timer { Interval = 1500 };
        int trayTries = 0;
        trayTimer.Tick += (_, _) =>
        {
            trayTries++;
            bool ok = Core.TrayHelper.PromoteSelf();
            Trace($"TrayHelper.PromoteSelf 第 {trayTries} 次 => {ok} {Core.TrayHelper.LastError}");
            if (ok)
            {
                // 只写 IsPromoted 就够了。这里刻意不再 Delete+Add 重注册：
                // Shell_NotifyIcon 的删除是异步的，立刻重加会在托盘里留下两个图标。
                Trace("图标已标记为常显（IsPromoted=1）");
            }
            if (ok || trayTries >= 3) { trayTimer.Stop(); trayTimer.Dispose(); }
        };
        trayTimer.Start();

        _battery = BatteryState.Read();
        _lastOnAc = _battery.OnAc;

        _tick = new System.Windows.Forms.Timer { Interval = 2000 };
        _tick.Tick += OnTick;
        _tick.Start();

        LoadProfileIntoUi(StartupProfileOverride
            ?? (_st.ActiveProfileName == EcoProfile.CustomName ? _st.CustomProfile : _st.CurrentProfile));
        AppendLog($"DPI={DeviceDpi} 缩放={Theme.Scale(this):0.##}  窗口={ClientSize.Width}×{ClientSize.Height}");
        AppendLog($"CPU：{_co.Topology.CpuName}");
        AppendLog($"拓扑：{_co.Topology.Describe()}");
        if (!_co.Topology.SupportsIsolation)
            AppendLog("⚠ 本机不是大小核混合架构（或没有检测到 E 核）—— 进程绑核不可用，" +
                      "只会应用电源方案层（频率上限 / 睿频 / EPP / 电源滑块）。");
        AppendLog($"当前电源方案：{_co.CurrentSchemeInfo()}");
        _isAdmin = Coordinator.IsElevated();
        // 仅用于截图/自检预览「管理员」样式，不影响任何真实行为
        if (Environment.GetEnvironmentVariable("ECOCORE_FAKE_ADMIN") == "1") _isAdmin = true;
        AppendLog(_isAdmin
            ? "✓ 已以管理员身份运行 —— 进程层 + 电源层（频率上限 / 睿频 / EPP / 电源滑块）全部可用。"
            : "⚠ 未以管理员身份运行 —— 进程绑核 / 效率模式照常生效，但「频率上限 / 睿频 / EPP / 电源滑块」改不动。" +
              "要全部功能请右键「以管理员身份运行」。");

        // 开机自启默认把窗口显示出来：静默驻留托盘时用户看不到任何东西，
        // 只会以为"自启没生效"（实测已经发生过两次）。真要静默有两个办法：
        // 设置里勾「启动时最小化到托盘」，或命令行加 --silent。
        // --tray 仍然被接受（老任务/老快捷方式里都带着它），但不再强制隐藏。
        // 截图/调试（--shot / --detail）时不要藏到托盘，否则截出来是空的
        bool debugKeepVisible = StartupOpenDetail || StartupForceVisible;
        if (!debugKeepVisible && (_st.StartMinimized || StartupForceSilent)) BeginInvoke(HideToTray);
        if (StartupOpenDetail) BeginInvoke(OpenDetailWindow);

        // 自启相关的两件事（修计划任务 / 重放方案）放到消息循环里做：
        // 它们会跑 schtasks、扫全机进程，放在 OnLoad 里一旦卡住，窗口就一直不显示，
        // 用户看到的现象就是"好像开了但什么都没有"。先让界面/托盘出来，再干活。
        BeginInvoke(new Action(StartupWork));
    }

    /// <summary>开机自启要做的两件事，全部带 try/catch 和 trace，任何一步失败都不能让程序半死不活。</summary>
    private void StartupWork()
    {
        try
        {
            Trace("StartupWork enter（托盘/界面已就绪）");

            // 老版本建的计划任务带着「电池时不启动」——笔记本拔电开机直接不跑。
            // 管理员环境下启动时顺手按新模板重建一次，用户不用自己发现。
            try
            {
                bool changed = AutoStart.RepairIfNeeded(out string repairMsg);
                if (changed || !string.IsNullOrWhiteSpace(repairMsg)) AppendLog(repairMsg);
                Trace($"RepairIfNeeded => {changed}  {repairMsg}");
            }
            catch (Exception ex) { Trace("RepairIfNeeded 异常: " + ex.Message); }

            // 开机自启：把上次用的方案（上次选中的就是 _working，已从 settings.json 恢复）重新应用一次。
            // 进程的 E 核绑定 / EcoQoS 都不跨重启保留，不重放就等于开机自启没起作用。
            Trace($"resume: ResumeOnStart={ResumeOnStart} StartHidden={StartHiddenOnStart} Applied={_st.Applied}");
            if (!ResumeOnStart) return;

            if (_st.Applied)
            {
                AppendLog($"开机自启：按上次使用的方案「{_working.Name}」重新应用…");
                DoApply();
            }
            else
            {
                AppendLog($"开机自启：上次退出时没有处于生效状态，本次不自动应用（当前方案仍是「{_working.Name}」，" +
                          "点「应用当前方案」即可生效）。");
            }
        }
        catch (Exception ex)
        {
            Trace("StartupWork 异常: " + ex);
            AppendLog("⚠ 自启流程出错：" + ex.Message);
        }
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        LayoutChrome();
    }

    /// <summary>
    /// 监听"再启动一次本程序"的信号。托盘图标被 Windows 折叠进 ^ 里时，
    /// 用户的第一反应就是再双击一次 exe —— 那一下必须把窗口叫出来，而不是弹一个没人看的对话框。
    /// </summary>
    private void StartShowListener()
    {
        if (ShowSignal is null) return;
        var t = new Thread(() =>
        {
            while (true)
            {
                try
                {
                    if (!ShowSignal.WaitOne(TimeSpan.FromSeconds(2))) continue;
                    if (IsDisposed || Disposing) return;
                    ShowFromOtherInstance();
                }
                catch { return; }
            }
        })
        { IsBackground = true, Name = "EcoCore.ShowListener" };
        t.Start();
    }

    /// <summary>按当前 DPI 和屏幕可用区域定一个不会超出屏幕的窗口尺寸。</summary>
    private void ApplyWindowSize()
    {
        var wa = Screen.FromControl(this).WorkingArea;
        int w = Math.Min(Px(940), wa.Width - Px(24));
        int h = Math.Min(Px(1000), wa.Height - Px(24));
        ClientSize = new Size(w, h);
        MinimumSize = new Size(Px(620), Px(520));
    }

    // ───────────────────────── UI 构建 ─────────────────────────

    private void BuildUi()
    {
        int M = Px(16);                                   // 左右外边距
        int reserve = Px(24);                             // 预留滚动条宽度
        _cw = Math.Max(Px(600), ClientSize.Width - M * 2 - reserve);

        _root = new Panel
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            AutoScroll = true,
            BackColor = Theme.Bg,
            Padding = new Padding(0)
        };

        // 底部按钮条固定在窗口底部，不随内容滚动 —— 屏幕再矮也点得到「应用」
        _footer = new Panel
        {
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            Height = Px(46) + Px(16),
            BackColor = Theme.Bg
        };
        Controls.Add(_root);
        Controls.Add(_footer);

        int y = Px(10);

        // ── 头部 ──
        _header = new Panel { Location = new Point(M, y), Size = new Size(_cw, Px(74)), BackColor = Theme.Bg };
        _header.Paint += PaintHeader;
        _root.Controls.Add(_header);
        y += _header.Height + Px(10);

        // ── 拓扑 ──
        _topo = new TopologyPanel
        {
            Location = new Point(M, y),
            Size = new Size(_cw, Px(74)),
            Topology = _co.Topology
        };
        _root.Controls.Add(_topo);
        y += _topo.Height + Px(16);

        // ── 方案按钮 ──
        y = AddSectionLabel("续航方案", y);
        var presets = EcoProfile.Presets();
        int gap = Px(10);
        int bw = (_cw - gap * (presets.Length - 1)) / presets.Length;
        for (int i = 0; i < presets.Length; i++)
        {
            var pr = presets[i];
            var b = new EcoButton
            {
                Text = pr.Name,
                Location = new Point(M + i * (bw + gap), y),
                Size = new Size(bw, Px(44)),
                Font = Theme.H2Font
            };
            b.Click += (_, _) => LoadProfileIntoUi(pr);
            _root.Controls.Add(b);
            _profileBtns.Add(b);
        }
        y += Px(44) + Px(12);

        _desc = new Label
        {
            Location = new Point(M, y),
            AutoSize = true,
            MaximumSize = new Size(_cw, 0),
            ForeColor = Theme.TextDim,
            Font = Theme.SmallFont,
            Text = _st.CurrentProfile?.Description ?? ""
        };
        _root.Controls.Add(_desc);
        y += Px(56);                                   // 固定留两行，预设模式会多一句"数值已锁定"

        // ── 精细调节入口：点开是独立的第二界面 ──
        var entry = new Panel
        {
            Location = new Point(M, y),
            Size = new Size(_cw, Px(76)),
            BackColor = Theme.Panel
        };
        entry.Paint += (s, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.FillRound(e.Graphics, new Rectangle(0, 0, entry.Width - 1, entry.Height - 1), Px(10), Theme.Panel);
            Theme.StrokeRound(e.Graphics, new Rectangle(0, 0, entry.Width - 1, entry.Height - 1), Px(10), Theme.Border);
        };
        _root.Controls.Add(entry);

        var entryTitle = new Label
        {
            Text = "精细调节",
            Location = new Point(Px(20), Px(12)),
            Size = new Size(Px(300), Px(26)),
            ForeColor = Theme.Text,
            Font = Theme.H2Font,
            TextAlign = ContentAlignment.MiddleLeft
        };
        entry.Controls.Add(entryTitle);

        _entryHint = new Label
        {
            Location = new Point(Px(20), Px(40)),
            Size = new Size(_cw - Px(190), Px(24)),
            ForeColor = Theme.TextDim,
            Font = Theme.SmallFont,
            TextAlign = ContentAlignment.MiddleLeft
        };
        entry.Controls.Add(_entryHint);

        var openDetail = new EcoButton
        {
            Text = "打开…",
            Primary = true,
            Location = new Point(_cw - Px(150), Px(16)),
            Size = new Size(Px(130), Px(44)),
            Font = Theme.H2Font
        };
        openDetail.Click += (_, _) => OpenDetailWindow();
        entry.Controls.Add(openDetail);

        y += entry.Height + Px(16);

        // ── 日志 ──
        y = AddSectionLabel("执行日志", y);
        _log = new TextBox
        {
            Location = new Point(M, y),
            Size = new Size(_cw, Px(120)),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(13, 15, 20),
            ForeColor = Color.FromArgb(148, 163, 184),
            Font = Theme.MonoFont,          // 微软雅黑，中文不缺字
            BorderStyle = BorderStyle.FixedSingle
        };
        _root.Controls.Add(_log);
        y += Px(120) + Px(14);

        // ── 底部按钮 ──
        var apply = new EcoButton
        {
            Text = "应用当前方案",
            Primary = true,
            Location = new Point(M, Px(8)),
            Size = new Size(Px(190), Px(46)),
            Font = Theme.H2Font
        };
        apply.Click += (_, _) => DoApply();
        _footer.Controls.Add(apply);

        var restore = new EcoButton
        {
            Text = "全部恢复默认",
            Danger = true,
            Location = new Point(M + Px(202), Px(8)),
            Size = new Size(Px(166), Px(46))
        };
        restore.Click += (_, _) => DoRestore();
        _footer.Controls.Add(restore);

        var procs = new EcoButton
        {
            Text = "进程列表…",
            Location = new Point(M + Px(380), Px(8)),
            Size = new Size(Px(136), Px(46))
        };
        procs.Click += (_, _) => OpenProcessWindow();
        _footer.Controls.Add(procs);

        var tray = new EcoButton
        {
            Text = "最小化到托盘",
            Location = new Point(M + Px(528), Px(8)),
            Size = new Size(Px(150), Px(46))
        };
        tray.Click += (_, _) => HideToTray();
        _footer.Controls.Add(tray);

        // 内容撑多高窗口就开多高，不超过屏幕可用高度；剩余高度全给日志框
        RelayoutTail();
    }

    /// <summary>切到「精细调节」二级界面：同一窗口内换页面，不弹新窗口。</summary>
    private void OpenDetailWindow()
    {
        _detailPage ??= new DetailPage(_co) { Visible = false };
        if (_detailPage.Parent == null)
        {
            Controls.Add(_detailPage);
            _detailPage.Applied += OnDetailApplied;
            _detailPage.Back += CloseDetailPage;
        }

        // 主页面整套藏起来，视觉上就是"进了下一级"
        _mainPageHeight = Height;
        _root.Visible = false;
        if (_footer != null) _footer.Visible = false;

        // 窗口尺寸保持和主页面完全一致：二级页自己内部滚动，不再把窗口撑高
        _detailPage.Bounds = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
        _detailPage.OpenProfile(_working);

        _detailPage.Visible = true;
        _detailPage.BringToFront();
        _detailPage.Focus();
        AppendLog("进入精细调节界面");
    }

    /// <summary>从「精细调节」返回主页面。</summary>
    private void CloseDetailPage()
    {
        if (_detailPage != null) _detailPage.Visible = false;
        _root.Visible = true;
        if (_footer != null) _footer.Visible = true;
        if (_mainPageHeight > 0) Height = _mainPageHeight;
        LayoutChrome();
        _root.Focus();
    }

    /// <summary>精细调节点「应用并生效」后的回调：落到设置里，刷新主界面，立刻生效。</summary>
    private void OnDetailApplied(EcoProfile p)
    {
        _working = p.Clone();
        _st.CurrentProfile = p.Clone();
        _st.ActiveProfileName = p.Name;
        if (p.IsCustom) _st.CustomProfile = p.Clone();
        StateStore.Save(_st);

        LoadProfileIntoUi(p);
        AppendLog($"精细调节已更新：[{p.Name}] 频率上限 {p.ThrottleMax}% / EPP {p.PerfEpp} / " +
                  $"保留大核 {p.ReservedPerformanceCores} 个");
        DoApply();
        CloseDetailPage();      // 应用完自动回到主页面
    }

    /// <summary>
    /// 按"日志框底部"重算窗口高度、滚动范围和日志框高度。
    /// 折叠 / 展开、加控件之后都调它，保证一屏填满、装不下才出滚动条。
    /// </summary>
    private void RelayoutTail()
    {
        if (_log is null || _root is null || _footer is null) return;

        int contentH = _log.Bottom + Px(16);
        var wa = Screen.FromControl(this).WorkingArea;
        int chrome = Height - ClientSize.Height;              // 标题栏 + 边框
        int maxH = wa.Height - Px(8);
        int wantH = contentH + chrome + _footer.Height;
        Height = Math.Min(wantH, maxH);
        if (Height < MinimumSize.Height) Height = MinimumSize.Height;

        LayoutChrome();

        int slack = _root.ClientSize.Height - contentH;
        if (slack != 0)
        {
            int oldH = _log.Height;
            int newH = Math.Clamp(oldH + slack, Px(44), Px(420));
            if (newH != oldH)
            {
                _log.Height = newH;
                contentH += newH - oldH;
            }
        }

        _root.AutoScrollMinSize = _root.ClientSize.Height >= contentH
            ? new Size(0, 0)
            : new Size(_cw + Px(16) * 2, contentH);
    }

    /// <summary>手动摆放"滚动内容区 + 固定底部按钮条"，比 Dock 的 z 序规则更可控。</summary>
    private void LayoutChrome()
    {
        if (_root is null || _footer is null) return;
        int fh = _footer.Height > 0 ? _footer.Height : Px(46) + Px(16);
        int h = ClientSize.Height;
        _footer.Bounds = new Rectangle(0, Math.Max(0, h - fh), ClientSize.Width, fh);
        _root.Bounds = new Rectangle(0, 0, ClientSize.Width, Math.Max(0, h - fh));
    }

    private int AddSectionLabel(string text, int y) => AddSectionLabel(text, y, out _);

    private int AddSectionLabel(string text, int y, out Label label)
    {
        label = new Label
        {
            Text = text,
            Location = new Point(Px(16), y),
            Size = new Size(_cw, Px(26)),
            ForeColor = Theme.Text,
            Font = Theme.H2Font,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _root.Controls.Add(label);
        return y + Px(26) + Px(8);
    }

    private int TipWidth(int x) => Math.Max(Px(200), _cw - x - Px(16));

    private void PaintHeader(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var title = new Rectangle(0, Px(2), Px(460), Px(36));
        TextRenderer.DrawText(g, "节能核心 EcoCore", Theme.TitleFont, title, Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        var sub = new Rectangle(0, Px(38), Px(500), Px(24));
        TextRenderer.DrawText(g, "英特尔大小核 · 大核降载 · 续航优化", Theme.SmallFont, sub, Theme.TextDim,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        // 右侧电池胶囊
        string txt;
        Color col;
        if (_battery.Percent < 0) { txt = "台式机 / 无电池"; col = Theme.TextDim; }
        else
        {
            string src = _battery.OnAc ? (_battery.Charging ? "充电中" : "已接通电源") : "电池供电";
            txt = $"{src}  {_battery.Percent}%";
            col = _battery.OnAc ? Theme.Text : (_battery.Percent <= 20 ? Theme.Red : Theme.Green);
            if (!_battery.OnAc && _battery.SecondsRemaining > 0)
                txt += $"  剩余 {_battery.RemainingText}";
        }

        var size = TextRenderer.MeasureText(txt, Theme.BodyFont);
        int w = size.Width + Px(30);
        var chip = new Rectangle(_header.Width - w, Px(16), w, Px(38));
        Theme.FillRound(g, chip, chip.Height / 2, Theme.Panel2);
        Theme.StrokeRound(g, chip, chip.Height / 2, Theme.Border);
        TextRenderer.DrawText(g, txt, Theme.BodyFont, chip, col,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        // 右侧状态徽章：从电池胶囊往左依次排「已生效」「管理员/普通权限」
        int cursor = _header.Width - w - Px(10);

        if (_co.IsApplied)
        {
            var badge = new Rectangle(cursor - Px(82), Px(24), Px(82), Px(24));
            Theme.FillRound(g, badge, badge.Height / 2, Color.FromArgb(22, 55, 44));
            TextRenderer.DrawText(g, "已生效", Theme.SmallFont, badge, Theme.Green,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            cursor -= Px(82) + Px(8);
        }

        // 权限胶囊：电源层只有提权才改得动，状态必须一眼看见
        string at = _isAdmin ? "✓ 管理员" : "普通权限";
        Color ac = _isAdmin ? Theme.Green : Color.FromArgb(251, 191, 36);
        Color abg = _isAdmin ? Color.FromArgb(22, 55, 44) : Color.FromArgb(48, 40, 20);
        int aw = TextRenderer.MeasureText(at, Theme.SmallFont).Width + Px(22);
        var abadge = new Rectangle(cursor - aw, Px(26), aw, Px(22));
        Theme.FillRound(g, abadge, abadge.Height / 2, abg);
        Theme.StrokeRound(g, abadge, abadge.Height / 2, Color.FromArgb(70, ac));
        TextRenderer.DrawText(g, at, Theme.SmallFont, abadge, ac,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    // ───────────────────────── 方案 → 界面 ─────────────────────────

    private void LoadProfileIntoUi(EcoProfile p)
    {
        _working = p.Clone();

        _desc.Text = p.IsCustom
            ? p.Description
            : p.Description + Environment.NewLine + "（此方案的数值已锁定，想自己调请切到「自定义」）";
        _st.ActiveProfileName = p.Name;
        _st.CurrentProfile = p.Clone();

        _entryHint.Text = p.IsCustom
            ? "当前方案可自由调节（频率上限 / 能效偏好 / 保留大核 / 自动切换…）"
            : $"当前方案「{p.Name}」参数已锁定，点开可查看；要自己调需切到「自定义」";

        for (int i = 0; i < _profileBtns.Count; i++)
        {
            var preset = EcoProfile.Presets()[i];
            _profileBtns[i].Primary = preset.Name == p.Name;
            _profileBtns[i].Invalidate();
        }

        _topo.IsEcoActive = p.PerfBoostMode == 0 || p.ThrottleMax < 100;
        _topo.ReservedCoreCount = p.ReservedPerformanceCores;
        _topo.Invalidate();

        // 选方案即记住：下次打开界面、开机自启重放，都按这个方案来
        StateStore.Save(_st);
    }

    /// <summary>主界面不再直接编辑参数：参数由「精细调节」窗口改，这里直接取当前工作副本。</summary>
    private EcoProfile CollectProfile() => _working.Clone();

    // ───────────────────────── 动作 ─────────────────────────

    /// <summary>启动轨迹：写到程序目录 trace.log，排「开机自启没生效」这类问题用。</summary>
    internal static void Trace(string s)
    {
        try
        {
            File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "trace.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {s}{Environment.NewLine}");
        }
        catch { }
    }

    private void DoApply()
    {
        var p = CollectProfile();
        Trace($"DoApply enter  [{p.Name}]");
        AppendLog($"—— 开始应用：[{p.Name}] ——");
        Cursor = Cursors.WaitCursor;
        try
        {
            bool ok = _co.Apply(p, out string summary);
            Trace($"DoApply Apply() => {ok}  summary={summary.Replace(Environment.NewLine, " | ")}");
            if (ok) AppendLog(summary);
            else AppendLog("✗ " + summary);
        }
        finally { Cursor = Cursors.Default; }

        // 记住"这次用的是哪个方案"：开机自启的 --resume 和下次打开界面都靠它恢复原样。
        // 每次应用就落盘，而不是等退出时才写 —— 断电 / 强杀 / 关机流程没走完都不该丢。
        _st.CurrentProfile = p.Clone();
        _st.ActiveProfileName = p.Name;
        if (p.IsCustom) _st.CustomProfile = p.Clone();
        StateStore.Save(_st);

        _topo.IsEcoActive = p.ThrottleMax < 100 || p.PerfBoostMode == 0;
        _topo.Invalidate();
        _header.Invalidate();
        Trace("DoApply done");
    }

    private void DoRestore()
    {
        Cursor = Cursors.WaitCursor;
        try
        {
            _co.Restore(out string summary);
            AppendLog("—— 恢复默认 ——");
            AppendLog(summary);
        }
        finally { Cursor = Cursors.Default; }

        _topo.IsEcoActive = false;
        _topo.Invalidate();
        _header.Invalidate();
    }

    private void OpenProcessWindow()
    {
        using var f = new ProcessForm(_co);
        f.ShowDialog(this);
    }

    // ───────────────────────── 托盘 ─────────────────────────

    private ContextMenuStrip? _trayMenu;
    private static readonly int _taskbarCreated = Native.Win32.RegisterWindowMessage("TaskbarCreated");
    private bool _trayRegistered;

    private void BuildTray()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("显示主窗口", null, (_, _) => RestoreFromTray());
        menu.Items.Add("应用当前方案", null, (_, _) => DoApply());
        menu.Items.Add("恢复默认", null, (_, _) => DoRestore());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("以管理员身份重启", null, (_, _) => RestartAsAdmin());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出", null, (_, _) => { _allowExit = true; Close(); });
        _trayMenu = menu;


        // 再自己调一次 Shell_NotifyIcon 并记下真实返回值：WinForms 把它吞了，
        // 「图标没出现」到底是注册失败（有错误码）还是注册成功但系统不显示，全靠这行 trace 分辨。
        bool ok = Native.TrayIcon.Add(Handle, 1, Icon?.Handle ?? IntPtr.Zero, "节能核心 EcoCore");
        _trayRegistered = ok;
        Trace($"Shell_NotifyIcon 直调：{Native.TrayIcon.LastResult}");
        if (!ok) AppendLog("⚠ 托盘图标注册被系统拒绝：" + Native.TrayIcon.LastResult + "（此时关闭窗口会退回任务栏，不会把自己藏没）");
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // 句柄一旦重建，旧托盘图标的回调就失效了 —— 重新挂一次
        if (_trayRegistered && Handle != IntPtr.Zero)
        {
            bool again = Native.TrayIcon.Add(Handle, 1, Icon?.Handle ?? IntPtr.Zero, "节能核心 EcoCore");
            Trace($"OnHandleCreated → 重新注册托盘图标 => {again} {Native.TrayIcon.LastResult}");
        }
    }

    protected override void WndProc(ref Message m)
    {
        // 资源管理器重启后会广播 TaskbarCreated，此时必须重新注册，否则图标永久消失
        if (m.Msg == _taskbarCreated && _taskbarCreated != 0)
        {
            bool again = Native.TrayIcon.Add(Handle, 1, Icon?.Handle ?? IntPtr.Zero, "节能核心 EcoCore");
            Trace($"TaskbarCreated → 重新注册托盘图标 => {again} {Native.TrayIcon.LastResult}");
        }

        if (m.Msg == Native.TrayIcon.WM_TRAYICON) Trace($"收到 WM_TRAYICON lParam=0x{m.LParam.ToInt64():X}");

        if (_trayMenu is not null && m.Msg == Native.TrayIcon.WM_TRAYICON)
        {
            int evt = m.LParam.ToInt32() & 0xFFFF;
            switch (evt)
            {
                case 0x0202:            // WM_LBUTTONUP
                case 0x0203:            // WM_LBUTTONDBLCLK
                    RestoreFromTray();
                    break;
                case 0x0205:            // WM_RBUTTONUP
                    // 托盘菜单必须先把自己设为前台窗口，否则菜单一出现就被系统收走（隐藏窗体尤其如此）
                Native.Win32.SetForegroundWindow(Handle);
                _trayMenu.Show(Cursor.Position);
                    break;
            }
            return;
        }
        base.WndProc(ref m);
    }

    private void HideToTray()
    {
        // 用户要求：最小化/关闭就彻底离开任务栏，只留托盘。
        if (!_trayRegistered)
        {
            // 托盘图标没注册成功时绝不彻底隐藏：否则任务栏没有、托盘也没有，只剩任务管理器。
            AppendLog("⚠ 托盘图标没注册上（err=" + Native.TrayIcon.LastResult + "），本次改为最小化到任务栏。");
            WindowState = FormWindowState.Minimized;
            Trace("HideToTray 降级：托盘不可用，最小化到任务栏");
            return;
        }
        // 不要动 ShowInTaskbar：改这个属性会让 WinForms 重建窗口句柄，
        // 托盘图标还挂在旧句柄上 → 图标看得见但点了没反应（菜单永远弹不出来）。
        // 窗口 Hide() 之后本来就没有任务栏按钮，不需要它。
        Hide();
        Trace("HideToTray 完成（已隐藏，仅托盘）");
        try
        {
            Native.TrayIcon.ShowBalloon(Handle, 1, "节能核心",
                "已最小化到托盘。图标可能被折叠在任务栏右下角的 ^ 里；再双击一次 EcoCore.exe 也能把窗口叫回来。");
        }
        catch { /* 气球提示失败不影响功能 */ }
    }

    private void RestoreFromTray()
    {
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
        // 抢一次前台：Windows 只给"当前前台"的进程前台权，
        // 这里用暂时的 TopMost 抖一下，用户双击图标时才不会被压在别的窗口下面。
        TopMost = true;
        TopMost = false;
        Focus();
    }

    /// <summary>第二个实例请求"把窗口叫出来"时用：从任何线程切回 UI 线程。</summary>
    /// <summary>
    /// 少数机器上电源项确实要管理员才能写（多数机器普通权限就能写）。
    /// 这时用这个菜单以管理员身份重启一份自己，把权限补齐。
    /// </summary>
    private void RestartAsAdmin()
    {
        try
        {
            string exe = Environment.ProcessPath ?? "";
            if (string.IsNullOrEmpty(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                AppendLog("⚠ 当前是以 dotnet 宿主运行的（开发模式），无法自我提权重启。");
                return;
            }
            // --restart 让新实例先等我们把单实例互斥体交出去。
            // 否则它会把自己当成「第二个实例」→ 唤醒一个正在退出的进程 → 自己也退出，
            // 用户看到的就是「点了以管理员身份重启，什么也没起来」。
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Verb = "runas",
                Arguments = "--restart --resume",
                WorkingDirectory = AppContext.BaseDirectory,
            };
            var started = Process.Start(psi);
            if (started is null)
            {
                AppendLog("⚠ 提权重启没有拉起进程，保持当前实例。");
                return;
            }
            Trace($"RestartAsAdmin => 已启动 pid={started.Id} path={exe}");
            _handOverToNewInstance = true;
            _allowExit = true;
            Close();
        }
        catch (Exception ex) { AppendLog("提权重启失败（可能是点了「否」）：" + ex.Message); }
    }

    private void ShowFromOtherInstance()
    {
        try
        {
            if (InvokeRequired) { BeginInvoke(new Action(RestoreFromTray)); return; }
            RestoreFromTray();
        }
        catch { /* 窗口正在销毁，忽略 */ }
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_allowExit && _st.MinimizeToTrayOnClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        // 「以管理员身份重启」是交接，不是退出：别把方案拆了再让新实例重建一遍。
        if (_handOverToNewInstance)
        {
            AppendLog("以管理员身份重启：把当前状态交给新实例，不做恢复。");
            StateStore.Save(_st);
            _tick?.Stop();
            Native.TrayIcon.Delete(Handle, 1);
            return;
        }

        // 退出默认恢复系统电源设置（切回原方案 + 删副本 + 解除全部进程绑定）。
        // 这是"默认"行为，理由：留在系统里的专用电源方案副本会让下一台/下一次运行莫名其妙地省电，
        // 用户也搞不清是谁改的；退出还机器一个原样最省心。不想要可以在「精细调节」里关掉。
        if (_co.IsApplied && _st.RestoreOnExit)
        {
            _co.Restore(out string sum);
            AppendLog($"退出（{e.CloseReason}）：已恢复系统电源设置 —— " + sum.Replace("\n", "；"));
            Native.TrayIcon.ShowBalloon(Handle, 1, "节能核心", "已恢复系统电源设置。");

            // Restore 会清掉 Applied。但配了开机自启的话，"下次登录要重放方案"这个意图得留下，
            // 否则退出一次自启就永久失效了。
            if (AutoStart.Detect(out _) != AutoStartMode.None)
            {
                _st.Applied = true;
                AppendLog("退出：开机自启仍启用，下次登录会重新应用方案。");
            }
        }
        else if (_co.IsApplied)
        {
            // 用户关掉了「退出时恢复」：至少把进程层的 E 核绑定解开
            _co.ReleaseAllProcesses();
            AppendLog("退出：保留了电源方案（「退出时恢复」已关闭），已解除全部进程绑定。");
        }

        StateStore.Save(_st);
        _tick?.Stop();
        Native.TrayIcon.Delete(Handle, 1);
    }

    // ───────────────────────── 定时器 ─────────────────────────

    private void OnTick(object? sender, EventArgs e)
    {
        _battery = BatteryState.Read();
        _header.Invalidate();

        // 自动切换：只在 AC/电池状态发生变化时触发一次
        if (_battery.OnAc != _lastOnAc)
        {
            _lastOnAc = _battery.OnAc;
            if (_battery.OnAc && _st.AutoSwitchOnAc)
            {
                AppendLog("检测到接通电源 → 恢复系统原有电源方案，并解除全部进程绑定");
                try
                {
                    _co.Restore(out string sum);
                    AppendLog(sum);
                }
                catch (Exception ex) { AppendLog("✗ 恢复失败：" + ex.Message); }
                _topo.IsEcoActive = false;
                _topo.Invalidate();
                _header.Invalidate();
            }
            else if (!_battery.OnAc && _st.AutoSwitchOnBattery)
            {
                // 用"当前选中的方案"，不是写死的「均衡」—— 用户在上次使用时选了哪个就套哪个
                AppendLog($"检测到断开电源 → 自动应用当前方案「{_working.Name}」");
                DoApply();
            }
        }
    }

    private void AppendLog(string msg)
    {
        if (_log is null) return;
        if (_log.Lines.Length > 400)
        {
            var keep = _log.Lines.Skip(_log.Lines.Length - 200).ToArray();
            _log.Lines = keep;
        }
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}{Environment.NewLine}");
    }

    // ───────────────────────── 图标 ─────────────────────────

    /// <summary>优先用 exe 里嵌的真实 .ico（多尺寸、带 alpha），失败才退回 GDI+ 现画。</summary>
    /// <remarks>
    /// 为什么不用 GetHicon 那条路当主路径：Shell_NotifyIcon 对「从 HICON 克隆出来」的
    /// Icon 并不总是领情，有些系统上干脆不显示。exe 图标资源是最稳的来源。
    /// </remarks>
    public static Icon LoadIcon()
    {
        try
        {
            string exe = Environment.ProcessPath ?? "";
            if (exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                var ico = Icon.ExtractAssociatedIcon(exe);
                if (ico is not null) return ico;
            }
        }
        catch { /* 退回现画 */ }
        return BuildIcon();
    }

    public static Icon BuildIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using (var b = new SolidBrush(Color.FromArgb(16, 18, 24)))
                g.FillEllipse(b, 0, 0, 31, 31);

            // 一片叶子
            using var path = new GraphicsPath();
            path.AddBezier(9, 24, 9, 12, 20, 8, 24, 8);
            path.AddBezier(24, 8, 24, 20, 16, 24, 9, 24);
            using var leafBrush = new LinearGradientBrush(
                new Point(8, 8), new Point(24, 24),
                Color.FromArgb(74, 222, 128), Color.FromArgb(16, 185, 129));
            g.FillPath(leafBrush, path);

            using var stem = new Pen(Color.FromArgb(180, 255, 255, 255), 1.4f);
            g.DrawLine(stem, 10, 24, 22, 11);
        }

        IntPtr h = bmp.GetHicon();
        try { return (Icon)Icon.FromHandle(h).Clone(); }
        finally { DestroyIcon(h); }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}

