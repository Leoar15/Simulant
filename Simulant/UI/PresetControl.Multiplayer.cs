using Simulant.Core;
using Simulant.Content.U6a.Presets;
using Simulant.Game;
using Simulant.Game.FFCS.Client.Game;
using Simulant.Multiplayer;
using Simulant.Simulation;
using Simulant.Simulation.Runtime;
using System;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Simulant.UI
{
    public partial class PresetControl
    {
        private readonly ButtonEx _roomButton = new ButtonEx();
        private DsrWindow _roomWindow;
        private bool RoomActive => _roomWindow?.ActiveRoom == true;

        private void ConfigureRoomButton()
        {
            var cell = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            overviewHeader.Controls.Remove(lblCurrentPreset);
            overviewHeader.Controls.Add(cell, 0, 0);
            _roomButton.Name = "btnDsrRoom";
            _roomButton.Dock = DockStyle.Fill;
            _roomButton.Font = WorkbenchTheme.SmallFont;
            _roomButton.Tone = ButtonTone.Primary;
            _roomButton.Click += (sender, args) =>
            {
                if (!DsrSettings.Supports(_preset)) return;
                if (_roomWindow == null || _roomWindow.IsDisposed)
                {
                    _roomWindow = new DsrWindow(this);
                    _roomWindow.FormClosed += (s, e) => _roomWindow = null;
                }
                _roomWindow.ShowInForeground();
            };
            cell.Controls.Add(lblCurrentPreset);
            cell.Controls.Add(_roomButton);
        }

        private sealed class DsrWindow : FormEx
        {
            private const int Port = 48627;
            private readonly PresetControl _ui;
            private readonly Timer _poll = new Timer { Interval = 80 };
            private readonly Label _summary = Line(WorkbenchTheme.Text);
            private readonly Label _address = Line(WorkbenchTheme.Muted);
            private readonly Label _status = Line(WorkbenchTheme.Mint);
            private readonly Label _note = Line(WorkbenchTheme.Muted);
            private readonly Label[] _roles = new Label[8];
            private readonly TextBox _invitation = new TextBox {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, MaxLength = 60,
                BackColor = WorkbenchTheme.Field, ForeColor = WorkbenchTheme.Text, Margin = new Padding(0, 5, 8, 0)
            };
            private readonly ButtonEx _host = Button("创建房间", ButtonTone.Primary);
            private readonly ButtonEx _join = Button("加入房间");
            private readonly ButtonEx _copy = Button("复制邀请");
            private readonly ButtonEx _start = Button("开始练习", ButtonTone.Start);
            private readonly ButtonEx _retry;
            private readonly ButtonEx _test = Button("测试走位");
            private readonly ButtonEx _stop = Button("停止本轮");
            private readonly ButtonEx _leave = Button("离开房间", ButtonTone.Danger);
            private readonly ButtonEx _refresh = Button("刷新地址");
            private readonly CheckBox _tail = new CheckBox { Text = "使用 Tailscale", Dock = DockStyle.Fill,
                ForeColor = WorkbenchTheme.Text, AutoSize = false };
            private readonly Label _inviteLabel = Line(WorkbenchTheme.Muted, "房间码");
            private DsrTransport _wire;
            private DsrSettings _settings;
            private DsrRound _round;
            private SimSession _attempt;
            private IPAddress _local;
            private bool _owner, _connecting, _closed, _ending, _probe;
            private int _checkpoint;
            private int? _pendingStart;
            private bool CanBegin => _wire != null && _owner && _round == null && !_pendingStart.HasValue &&
                !_ui._preparingStart && _ui._session?.HasPendingCleanup != true && _wire.Mask != (1 << _settings.Slot);
            private int _world;
            private GameConnection _connection;
            private string _failure;
            private DateTime _waitUntil;
            internal bool ActiveRoom => _connecting || _wire != null;

            internal DsrWindow(PresetControl ui)
            {
                _ui = ui;
                Text = "绝龙诗联机   ·   公网中转 / Tailscale";
                StartPosition = FormStartPosition.CenterScreen;
                AutoScaleMode = AutoScaleMode.Dpi;
                AutoScaleDimensions = new SizeF(96, 96);
                ClientSize = new Size(570, 470);
                FormBorderStyle = FormBorderStyle.FixedSingle;
                MaximizeBox = false;
                Padding = new Padding(20, 14, 20, 14);
                var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 11 };
                body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                var rows = new[] { 35, 38, 32, 40, 40, 32, 48, 46, 40, 68, 23 };
                for (int i = 0; i < rows.Length; ++i)
                    body.RowStyles.Add(new RowStyle(SizeType.Percent, rows[i]));
                var title = Line(WorkbenchTheme.Text, "绝龙诗  /  联机练习");
                title.Font = WorkbenchTheme.PresetTitleFont;
                body.Controls.Add(Row(32, title, _tail), 0, 0);
                body.Controls.Add(_summary, 0, 1);
                body.Controls.Add(Row(25, _address, _refresh), 0, 2);
                _invitation.AccessibleName = "房间邀请";
                var invite = Row(80, _inviteLabel, _invitation);
                body.Controls.Add(Row(25, invite, _copy), 0, 3);
                body.Controls.Add(Row(50, _host, _join), 0, 4);
                body.Controls.Add(Line(WorkbenchTheme.Muted, "小队成员    ·    空位由模拟队友补齐"), 0, 5);
                for (int i = 0; i < 8; ++i)
                {
                    _roles[i] = Line(WorkbenchTheme.Muted);
                    _roles[i].TextAlign = ContentAlignment.MiddleCenter;
                    _roles[i].Margin = new Padding(2);
                    _roles[i].Font = WorkbenchTheme.SmallFont;
                }
                body.Controls.Add(Row(0, _roles), 0, 6);
                body.Controls.Add(_status, 0, 7);
                if (_ui._preset is 骑神至龙威连练)
                {
                    _retry = Button("重试当前段", ButtonTone.Repeat);
                    _retry.Click += (s, e) => BeginRound(retry: true);
                    body.Controls.Add(Row(0, _test, _retry, _start, _stop, _leave), 0, 8);
                }
                else body.Controls.Add(Row(0, _test, _start, _stop, _leave), 0, 8);
                _note.Font = WorkbenchTheme.SmallFont;
                body.Controls.Add(_note, 0, 9);
                var foot = Line(WorkbenchTheme.Yellow, _ui._preset is DsrSupportPreset ? "减奶由房主判定，真人自行释放，空位由 AI 补齐。" : "仅同步走位和朝向。P7 以正北为基准。关闭窗口会离房。");
                foot.Font = WorkbenchTheme.SmallFont;
                body.Controls.Add(foot, 0, 10);
                Controls.Add(body);

                _refresh.Click += (s, e) => RefreshAddress();
                _tail.CheckedChanged += (s, e) => { _invitation.Clear(); RefreshAddress(); };
                _host.Click += async (s, e) => await Connect(true);
                _join.Click += async (s, e) => await Connect(false);
                _copy.Click += (s, e) =>
                {
                    try { Clipboard.SetText(_invitation.Text); Status("邀请已复制，请仅私发给队友。"); }
                    catch (Exception) { _invitation.SelectAll(); _invitation.Focus(); Status("请手动复制邀请。"); }
                };
                _start.Click += (s, e) => BeginRound();
                _test.Click += (s, e) => BeginRound(probe: true);
                _stop.Click += (s, e) => CancelRound("已停止本轮。");
                _leave.Click += (s, e) => DisconnectRoom("已离开房间。");
                _poll.Tick += (s, e) => Pump();
                RefreshAddress();
                Draw();
            }

            private static Label Line(Color color, string text = "") => new Label {
                Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true,
                Margin = Padding.Empty, ForeColor = color, UseMnemonic = false
            };
            private static ButtonEx Button(string text, ButtonTone tone = ButtonTone.Default) =>
                new ButtonEx { Text = text, Tone = tone, Dock = DockStyle.Fill, Margin = new Padding(2, 2, 2, 2) };

            private static TableLayoutPanel Row(float right, params Control[] controls)
            {
                var row = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty,
                    RowCount = 1, ColumnCount = controls.Length };
                row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                for (int i = 0; i < controls.Length; ++i)
                {
                    row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, right == 0 ? 1 : i == 0 ? 100 - right : right));
                    row.Controls.Add(controls[i], i, 0);
                }
                return row;
            }

            private void Status(string message, bool warning = false)
            {
                _status.Text = message;
                _status.ForeColor = warning ? WorkbenchTheme.Yellow : WorkbenchTheme.Mint;
            }

            internal static IPAddress FindAddress()
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up ||
                        (nic.Name + " " + nic.Description).IndexOf("tailscale", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
                    {
                        var ip = unicast.Address;
                        if (ip.AddressFamily != AddressFamily.InterNetwork) continue;
                        var bytes = ip.GetAddressBytes();
                        if (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127) return ip;
                    }
                }
                return null;
            }

            private void RefreshAddress()
            {
                _refresh.Visible = _tail.Checked;
                _copy.Text = _tail.Checked ? "复制邀请" : "复制房间码";
                _inviteLabel.Text = _tail.Checked ? "房间邀请" : "房间码";
                _invitation.MaxLength = _tail.Checked ? 60 : 6;
                if (!_tail.Checked)
                {
                    bool configured = DsrTransport.LoadRelay(_ui._host?.PluginFilePath);
                    _address.Text = configured ? "公网中转   ·   加密连接   /   2 至 8 人" : "缺少或无法读取中转配置";
                    Status(configured ? "房主创建房间后，队友输入六位数字加入。" : "将私发的 Simulant.Relay.txt 放到 DLL 旁，重启 ACT。");
                    Draw();
                    return;
                }
                try { _local = FindAddress(); }
                catch (NetworkInformationException) { _local = null; }
                _address.Text = _local == null ? "未检测到已连接的 Tailscale" : "本机 Tailscale    " + _local;
                Status(_local == null ? "请连接同一个 Tailscale 网络，然后刷新地址。" : "房主创建房间，队友将完整邀请粘贴到上方。", _local == null);
                Draw();
            }

            private void Draw()
            {
                bool online = _wire != null;
                bool idle = _round == null;
                _tail.Enabled = !ActiveRoom;
                _host.Enabled = _join.Enabled = !ActiveRoom && (!_tail.Checked || _local != null);
                _refresh.Enabled = !ActiveRoom;
                _copy.Enabled = online && _owner;
                _invitation.ReadOnly = ActiveRoom;
                _start.Enabled = CanBegin;
                _test.Enabled = _start.Enabled;
                _stop.Enabled = online && !idle && !_ending;
                _leave.Enabled = online;
                if (_retry != null)
                {
                    _retry.Enabled = CanBegin && _checkpoint != 0;
                    _start.Text = _checkpoint == 0 ? "从 P2 开始" : "从 P2 重开";
                }
                _note.Text = _retry != null && online ? ChallengeNote() : _ui._preset is 全程减伤奶轴 ?
                    "房主选择全阶段表、起始阶段和冷却模式，队员只需选对位置及职业。\r\n转场时请保持连接，全员就绪后自动继续到 P7。关闭窗口会离房。" :
                    _ui._preset is DsrSupportPreset ? "房主选择 Excel、阵容和最低覆盖人数。队员无需导表，职业须与位置匹配。\r\n全员使用相同版本、阶段和场景选项，由房主开始练习。" : online
                    ? "入房后由房主开始。随时可以停止本轮。更换职能、预设或攻略前请先离房。\r\n本机红叉按本机判定，房间显示房主统计。"
                    : "所有人使用同一版 DLL、相同预设和选项，职能各不相同。个人分工选随机。\r\n加入即同意由房主启动本预设。只与信任的朋友分享邀请。";
                RefreshSummary();
                for (int i = 1; i <= 8; i++)
                {
                    var label = _roles[i - 1];
                    bool self = online && i == _settings.Slot;
                    bool human = online && (_wire.Mask & (1 << i)) != 0;
                    label.BackColor = self ? WorkbenchTheme.Mint : human ? WorkbenchTheme.Selection : WorkbenchTheme.Surface;
                    label.ForeColor = self ? WorkbenchTheme.Canvas : human ? WorkbenchTheme.Text : WorkbenchTheme.Muted;
                    label.Text = DsrSettings.Role(i) + "\r\n" + (self ? "本人" : human ? "真人" : "AI");
                }
            }

            private string ChallengeNote()
            {
                if (_round == null && _ui._session?.HasPendingCleanup == true)
                    return "上一轮尚未清理完毕。请在模拟主窗口点击「停止」重试清理，房间断点会保留。";
                if (!_owner) return "起点由房主选择，全员自动同步。停止本轮后留在房间等待房主重开。\r\n每轮重新抽取机制分工，失误次数重新统计。";
                if (_round == null && _checkpoint != 0)
                    return $"房间断点   ·   {DsrRoutePlan.ChallengeName(_checkpoint)}　　可重试当前段或从 P2 重开。\r\n重开后重新抽取机制分工，失误次数重新统计。通关或离房清除断点。";
                return "首次从 P2 开始。点「停止本轮」后，可重试当前段或从 P2 重开。\r\n断点按全员同步进度保存，通关或离房后清除。";
            }

            private void BeginRound(bool probe = false, bool retry = false)
            {
                if (!CanBegin || (retry && (_retry == null || _checkpoint == 0))) return;
                // 公网请求到 PREPARE 之间锁定起点，防止连点发起两轮或改写本轮选择。
                _pendingStart = retry ? _checkpoint : DsrRoutePlan.Opening;
                if (probe) _wire.BeginProbe();
                else _wire.Begin();
                Draw();
            }

            internal void RefreshSummary()
            {
                if (_closed) return;
                if (_wire != null) _summary.Text = _settings.Summary + (_owner ? "   ·   房主" : "   ·   队员");
                else
                {
                    try { _summary.Text = new DsrSettings(_ui._preset).Summary; }
                    catch (Exception ex) { _summary.Text = ex.Message; }
                }
            }

            private void CheckEnvironment()
            {
                string reason = _ui.GetStartBlockReason();
                if (reason != null) throw new InvalidOperationException(reason);
                if (!DsrRound.InWorld(_ui._host) || GameInterop.Connection == null)
                    throw new InvalidOperationException("请先加载绝龙诗模拟区域 968 并开启仿生石防火墙。");
                if (_ui._session?.IsRunning == true || _ui._session?.HasPendingCleanup == true)
                    throw new InvalidOperationException("请先停止当前模拟，等待清理结束。");
            }

            private async Task<DsrTransport> ConnectCloud(bool host, string code)
            {
                string activation = null;
                while (!_closed)
                {
                    try
                    {
                        return await Task.Run(() => DsrTransport.CloudWithGrant(host, code,
                            _settings.Slot, _settings.Config, activation));
                    }
                    catch (DsrTransport.ActivationRequired) when (host && !_closed)
                    {
                        using (var dialog = new Form { Text = "首次建房 · 房主授权", ClientSize = new Size(440, 152),
                            FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false })
                        {
                            var prompt = new Label { Left=14, Top=12, Width=412, Height=44,
                                Text = (activation == null ? "此设备未授权或授权已失效。" : "激活码无效、已使用或已过期。") +
                                    "\r\n请粘贴管理员提供的 32 位激活码。队员无需激活。" };
                            var input = new TextBox { Left=14, Top=61, Width=412, UseSystemPasswordChar=true };
                            var ok = new Button { Text="激活并建房", Left=202, Top=103, Width=124, Height=33,
                                DialogResult=DialogResult.OK, Enabled=false };
                            var cancel = new Button { Text="取消", Left=334, Top=103, Width=92, Height=33,
                                DialogResult=DialogResult.Cancel };
                            input.TextChanged += (s,e) => ok.Enabled = System.Text.RegularExpressions.Regex.IsMatch(
                                input.Text.Trim(), "^[0-9a-fA-F]{32}$");
                            dialog.Controls.AddRange(new Control[]{prompt,input,ok,cancel});
                            dialog.AcceptButton=ok;
                            dialog.CancelButton=cancel;
                            if (dialog.ShowDialog(this)!=DialogResult.OK) throw new OperationCanceledException("已取消建房。");
                            activation=input.Text.Trim();
                        }
                    }
                }
                throw new OperationCanceledException("窗口已关闭。");
            }

            private async Task Connect(bool host)
            {
                if (ActiveRoom || _closed) return;
                try
                {
                    CheckEnvironment();
                    _settings = new DsrSettings(_ui._preset);
                    bool cloud = !_tail.Checked;
                    if (!cloud) _local = FindAddress() ?? throw new InvalidOperationException("请先连接 Tailscale。");
                    _world = _ui._host.WorldGeneration;
                    _connection = GameInterop.Connection;
                    IPAddress address = _local;
                    string code;
                    if (cloud)
                        code = _invitation.Text.Trim();
                    else if (host)
                        code = DsrTransport.NewCode();
                    else
                    {
                        var pieces = _invitation.Text.Trim().Split('#');
                        if (pieces.Length != 2 || !IPAddress.TryParse(pieces[0], out address) ||
                            address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address) ||
                            address.ToString() != pieces[0])
                            throw new InvalidOperationException("请粘贴完整邀请，格式为房主 Tailscale IPv4#房间码。");
                        code = pieces[1];
                    }
                    _connecting = true;
                    _owner = host;
                    _ui.UpdateButtons();
                    Draw();
                    Status("正在连接房间…");
                    var result = cloud ? await ConnectCloud(host, code) : await Task.Run(() => host
                        ? DsrTransport.Host(address, Port, code, _settings.Slot, _settings.Config)
                        : DsrTransport.JoinFrom(_local, address, Port, code, _settings.Slot, _settings.Config));
                    if (_closed) { result.Dispose(); return; }
                    _wire = result;
                    CheckEnvironment();
                    CheckSettings();
                    _invitation.Text = cloud ? result.RoomCode : address + "#" + code;
                    Status(host ? "房间已创建，复制邀请并私发给队友。" : "已加入房间，等待房主开始练习。");
                    _poll.Start();
                }
                catch (Exception ex)
                {
                    if (!_closed) DisconnectRoom(ex.GetBaseException().Message, true);
                }
                finally
                {
                    _connecting = false;
                    if (!_closed) { Draw(); _ui.UpdateButtons(); }
                }
            }

            private void CheckSettings()
            {
                if (!DsrRound.InWorld(_ui._host) || _world != _ui._host.WorldGeneration ||
                    _connection != GameInterop.Connection)
                    throw new InvalidOperationException("模拟区、连接或防火墙状态已变更，房间已退出。");
                var settings = new DsrSettings(_ui._preset);
                if (_settings.Slot != settings.Slot || settings.Config != _settings.Config)
                    throw new InvalidOperationException("预设已变更，请重新入房。");
            }

            private void Pump()
            {
                if (_closed || _wire == null) return;
                try
                {
                    if (_wire.Error != null) throw new InvalidOperationException(_wire.Error);
                    if (!DsrRound.InWorld(_ui._host) || _world != _ui._host.WorldGeneration ||
                        _connection != GameInterop.Connection)
                        throw new InvalidOperationException("模拟区或连接已关闭。");
                    while (_wire.TryRead(out string message))
                    {
                        var part = message.Split(new[] { ' ' }, 3);
                        if (part[0] == "INFO") { _pendingStart = null; Status(message.Substring(5), true); continue; }
                        int number = int.Parse(part[1]);
                        if (part[0] == "PREPARE")
                        {
                            var fields = part[2].Split(' ');
                            if (_round != null) throw new InvalidOperationException("上一轮尚未结束。");
                            _round = new DsrRound(_wire, number, _settings.Slot, int.Parse(fields[1]));
                            int seed = int.Parse(fields[0]);
                            int? start = _retry != null ? _pendingStart ?? DsrRoutePlan.Opening : (int?)null;
                            _pendingStart = null;
                            _probe = seed == 0;
                            if (_probe)
                            {
                                Status("测试走位中，正在互发模拟坐标…");
                                _wire.Ready(number);
                            }
                            else _ = Prepare(_round, seed, start);
                        }
                        else if (_round?.Number == number)
                        {
                            if (part[0] == "GO" && !_ending)
                                _round.Go = true;
                            if (part[0] == "END")
                            {
                                string reason = _failure ?? part[2];
                                bool failed = _failure != null;
                                if (_retry != null && _owner)
                                    _checkpoint = _round.ChallengeCheckpoint(_checkpoint);
                                ReleaseAttempt();
                                Status(reason, failed);
                            }
                        }
                    }
                    WatchRound();
                    Draw();
                }
                catch (Exception ex) { DisconnectRoom(ex.GetBaseException().Message, true); }
            }

            private async Task Prepare(DsrRound round, int seed, int? start)
            {
                try
                {
                    CheckEnvironment();
                    CheckSettings();
                    if (GameMain.Instance.ThrowIfNull().CurrentTerritoryTypeId.Get() != 968)
                        throw new InvalidOperationException("请加载区域 968。");
                    await round.SyncMovementMode(_ui._host.Configuration.SimulatedParty.MovementMode,
                        () => !_closed && round == _round && !_ending, start);
                    if (_closed || round != _round || _ending) return;
                    CheckEnvironment();
                    CheckSettings();
                    var preset = _ui._preset;
                    object snapshot;
                    var support = preset as DsrSupportPreset;
                    var full = preset as 全程减伤奶轴;
                    DsrSupportCourse course = null;
                    P2Sheet received = null;
                    if (support != null && !_owner)
                    {
                        bool Active() => !_closed && round == _round && !_ending;
                        if (full != null)
                        {
                            Status("等待房主发送全程减奶安排…");
                            course = await SupportPlan.ReceiveCourse(round, Active);
                            received = course.Initial;
                        }
                        else
                        {
                            Status($"等待房主发送 P{support.PhaseNumber} 减奶安排…");
                            received = await SupportPlan.Receive(round, support.PhaseNumber, Active);
                        }
                        if(_closed||round!=_round||_ending)return;
                        CheckEnvironment();
                        CheckSettings();
                    }
                    int version;
                    Task<bool> prepared;
                    string opening = round.ChallengeStart.HasValue ? DsrRoutePlan.ChallengeName(round.ChallengeStart.Value) + "   ·   " : "";
                    Status("第 " + round.Number + " 轮   ·   " + opening + MovementLabel(round) + "   ·   等待全员就绪…");
                    lock (_ui._sessionGate)
                    {
                        _ui.StopCurrentSession();
                        if (_ui._session != null) throw new InvalidOperationException("上轮尚未清理。");
                        version = _ui._stopVersion;
                        if(received!=null){
                            var job=received.Jobs[round.Slot-1];
                            if(_ui._host.EntityProvider.GetMyself()?.Job!=job)
                                throw new InvalidOperationException("房主将 "+DsrSettings.Role(round.Slot)+" 安排为 "+job+"，请调整职业或位置。");
                            snapshot = course == null ? support.CreateSnapshot(received) : new DsrRouteProgress(course);
                        }
                        else if (full != null)
                        {
                            course = full.ReadCourse(_ui._host);
                            snapshot = new DsrRouteProgress(course);
                            SupportPlan.PublishCourse(round, course);
                        }
                        else if (support != null)
                        {
                            var sheet = support.ReadSheet(_ui._host);
                            if (sheet.Sample) throw new InvalidOperationException($"P{support.PhaseNumber} 联机请先在预设中选择减伤 Excel。");
                            snapshot = support.CreateSnapshot(sheet);
                            SupportPlan.Publish(round, sheet);
                        }
                        else if (preset is 骑神至龙威连练 challenge)
                            snapshot = challenge.CaptureLinked(round.ChallengeStart.Value);
                        else snapshot = preset.CaptureOptions(_ui._host);
                        prepared = _ui.PrepareNextStart(preset.GetInitialPhase(snapshot), round.ChallengeStart.HasValue, version);
                    }
                    bool ready = await prepared;
                    if (round != _round || _closed || _ending) return;
                    lock (_ui._sessionGate)
                    {
                        CheckEnvironment();
                        CheckSettings();
                        if (!ready || !_ui.IsCurrentStart(preset, _world, _connection, version) || _ui._session != null)
                            throw new InvalidOperationException("联机准备已取消。");
                        // Only the room starts attempts. Never install the solo wipe/reseed handler.
                        _attempt = preset.CreateSimSession(_ui._host, seed, snapshot, 1);
                        _attempt.LinkedRound = round;
                        _ui._session = _attempt;
                        _attempt.Start();
                        _ui._host.LogSim("绝龙诗联机第 " + round.Number + " 轮，种子 " + seed);
                    }
                    _ui.UpdateButtons();
                }
                catch (Exception ex)
                {
                    if (round == _round && !_closed) CancelRound(ex.GetBaseException().Message);
                }
            }

            private static string MovementLabel(DsrRound round)
                => round.MovementMode == AiMovementMode.Blind ? "盲练模式" :
                    round.MovementMode == AiMovementMode.Independent ? "自主判断（等房主先动）" :
                    round.MovementMode == AiMovementMode.Realistic ? "实战模式" : "教学模式";

            private void WatchRound()
            {
                if (_round == null) return;
                if (_ending)
                {
                    if (DateTime.UtcNow > _waitUntil) throw new InvalidOperationException("等待房主结束本轮超时。");
                    if (!_owner && _failure == null) _round.HoldFinalPose();
                    return;
                }
                if (_probe) { _round.Probe(); return; }
                if (_attempt == null) return;
                if (_ui._session != _attempt || _attempt.HasTechnicalError || _round.Failure != null)
                {
                    CancelRound(_round.Failure ?? "本机模拟已停止，取消本轮。");
                    return;
                }
                var result = _attempt.Result;
                if (result.HasValue)
                {
                    if ((result != SimSessionResult.Cleared && result != SimSessionResult.Wipe) || _round.Seen != _round.Mask)
                    {
                        CancelRound("本轮未完成同步。");
                        return;
                    }
                    _ending = true;
                    _waitUntil = DateTime.UtcNow.AddSeconds(10);
                    if (_owner)
                        _wire.Finish(_round.Number, "房主判定   ·   " + (result == SimSessionResult.Cleared ? "练习完成" : "团灭") +
                            (_ui._preset is 骑神至龙威连练 ? "   ·   房主记录失误 " : "   ·   全队失误 ") + _round.Mistakes + " 次");
                    else Status("本机练习结束，等待房主判定…");
                }
                else if (_round.WaitingForChapter)
                    Status(_round.CourseStatus == null ? "本段完成，等待全员转场…" : "本段完成，等待全员同步进度…");
                else if (_round.Go)
                    Status("第 " + _round.Number + " 轮   ·   " + MovementLabel(_round) + "   ·   " + (_round.Seen == _round.Mask ?
                        (_round.CourseStatus ?? (_ui._preset is DsrSupportPreset?"正在同步走位和减奶技能":"正在同步走位和朝向")) : "等待队友坐标…"));
            }

            private void CancelRound(string reason)
            {
                if (_round == null || _ending) return;
                _failure = reason;
                _ending = true;
                _waitUntil = DateTime.UtcNow.AddSeconds(8);
                _wire.Abort(_round.Number);
                Status(reason, true);
                if (!_probe && _ui._session == _attempt) _ui.StopCurrentSession();
            }

            private void ReleaseAttempt()
            {
                bool stop = _round != null && !_probe && _ui._session == _attempt;
                _round = null;
                _probe = false;
                _ending = false;
                _failure = null;
                _attempt = null;
                if (stop) _ui.StopCurrentSession();
            }

            private void DisconnectRoom(string reason, bool warning = false)
            {
                _poll.Stop();
                var wire = _wire;
                _wire = null;
                _pendingStart = null;
                _checkpoint = 0;
                wire?.Dispose();
                ReleaseAttempt();
                if (!_closed)
                {
                    if (wire != null) _invitation.Clear();
                    Status(reason, warning);
                    Draw();
                }
                if (!_ui.IsDisposed && !_ui.Disposing) _ui.UpdateButtons();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && !_closed)
                {
                    _closed = true;
                    DisconnectRoom("");
                    _poll.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }
}
