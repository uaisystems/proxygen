using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace ProxyGen;

internal sealed class MainForm : Form
{
    private readonly NumericUpDown _port = new() { Minimum = 1024, Maximum = 65535, Value = 1080 };
    private readonly TextBox _username = new();
    private readonly TextBox _password = new() { UseSystemPasswordChar = true };
    private readonly CheckBox _showPassword = new() { Text = "Mostrar senha" };
    private readonly CheckBox _useUpnp = new() { Text = "Configurar o roteador automaticamente (UPnP)" };
    private readonly CheckBox _startWithWindows = new() { Text = "Iniciar junto com o Windows" };
    private readonly FluentButton _start = new() { Text = "Iniciar proxy" };
    private readonly FluentButton _stop = new()
    {
        Text = "Parar", Enabled = false, NormalColor = Color.FromArgb(234, 238, 243),
        HoverColor = Color.FromArgb(221, 227, 234), ForeColor = AppTheme.Text
    };
    private readonly FluentButton _firewall = new()
    {
        Text = "Verificar Firewall", AutoSize = false,
        NormalColor = Color.FromArgb(233, 241, 250), HoverColor = Color.FromArgb(218, 233, 248),
        ForeColor = AppTheme.Blue
    };
    private readonly FluentButton _copy = new() { Text = "Copiar", Enabled = false, Width = 90 };
    private readonly Label _status = new() { Text = "Desligado", AutoSize = true };
    private readonly Label _statusDetail = new() { Text = "Aguardando para iniciar", AutoSize = true };
    private readonly StatusOrb _statusOrb = new();
    private readonly TextBox _address = new() { ReadOnly = true, BorderStyle = BorderStyle.None };
    private readonly TextBox _log = new()
    {
        Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None,
        BackColor = Color.White, ForeColor = AppTheme.Muted, Font = AppTheme.Body(8.8f), Dock = DockStyle.Fill
    };
    private readonly TextBox _promoKey = new() { UseSystemPasswordChar = true, PlaceholderText = "Cole a chave pgt1... do PromoGen" };
    private readonly FluentButton _tunnelButton = new() { Text = "Conectar ao PromoGen", Width = 190 };
    private readonly Label _tunnelStatus = new() { Text = "Desligado", AutoSize = true };
    private readonly TunnelClient _tunnel = new();
    private readonly Socks5Server _server = new();
    private readonly UpnpPortMapper _upnp = new();
    private ProxySettings _settings = new();
    private readonly bool _previewMode;
    private readonly bool _launchedAtLogon;
    private readonly NotifyIcon _tray = new();
    private bool _allowExit;
    private bool _proxyActive;

    public MainForm(bool previewMode = false, bool launchedAtLogon = false)
    {
        _previewMode = previewMode;
        _launchedAtLogon = launchedAtLogon;
        Text = "ProxyGen";
        MinimumSize = new Size(920, 840);
        Size = new Size(980, 880);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = AppTheme.Body(9.5f);
        BackColor = AppTheme.Canvas;
        ForeColor = AppTheme.Text;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ConfigureTray();
        BuildLayout();
        LoadSettings();
        WireEvents();
        Shown += async (_, _) =>
        {
            if (!_previewMode && !string.IsNullOrWhiteSpace(_settings.PromoGenKey))
            {
                try { _tunnel.Start(_settings.PromoGenKey); }
                catch (FormatException ex) { AppendLog("ERRO: " + ex.Message); }
            }
            if (!_previewMode && _settings.AutoStartProxy)
            {
                await StartProxyAsync();
                if (_proxyActive && _launchedAtLogon)
                {
                    Hide();
                    ShowTrayMessage("ProxyGen está ativo", "O proxy iniciou automaticamente e continuará na bandeja.");
                }
            }
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            var preference = 2; // DWMWCP_ROUND
            DwmSetWindowAttribute(Handle, 33, ref preference, sizeof(int));
        }
    }

    private void BuildLayout()
    {
        var shell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 2, RowCount = 1,
            BackColor = AppTheme.Canvas
        };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 270));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        shell.Controls.Add(BuildBrandPanel(), 0, 0);
        shell.Controls.Add(BuildContentPanel(), 1, 0);
        Controls.Add(shell);
    }

    private Control BuildBrandPanel()
    {
        var panel = new RoundedPanel
        {
            Dock = DockStyle.Fill, Radius = 24, BorderWidth = 0, ForeColor = AppTheme.Navy,
            Margin = new Padding(0, 0, 14, 0), Padding = new Padding(28)
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Color.Transparent, RowCount = 4, ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var logo = new PictureBox
        {
            Image = LoadLogo(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(76, 76),
            BackColor = Color.Transparent, Margin = new Padding(0, 2, 0, 16)
        };
        layout.Controls.Add(logo, 0, 0);

        var identity = new FlowLayoutPanel
        {
            AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            BackColor = Color.Transparent, Dock = DockStyle.Fill
        };
        identity.Controls.Add(new Label
        {
            Text = "ProxyGen", AutoSize = true, Font = AppTheme.Display(21, FontStyle.Bold),
            ForeColor = Color.White, BackColor = Color.Transparent
        });
        identity.Controls.Add(new Label
        {
            Text = "Seu IP residencial, disponível\ncom segurança quando precisar.", AutoSize = true,
            Font = AppTheme.Body(9.2f), ForeColor = Color.FromArgb(181, 203, 229),
            BackColor = Color.Transparent, Margin = new Padding(0, 6, 0, 0)
        });
        layout.Controls.Add(identity, 0, 1);

        var state = new FlowLayoutPanel
        {
            AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            BackColor = Color.Transparent, Anchor = AnchorStyles.Left | AnchorStyles.Bottom,
            Margin = new Padding(0, 0, 0, 34)
        };
        _statusOrb.Margin = new Padding(-12, 0, 0, 4);
        _status.Font = AppTheme.Display(15, FontStyle.Bold);
        _status.ForeColor = Color.White;
        _status.BackColor = Color.Transparent;
        _statusDetail.Font = AppTheme.Body(8.7f);
        _statusDetail.ForeColor = Color.FromArgb(167, 190, 218);
        _statusDetail.BackColor = Color.Transparent;
        state.Controls.Add(_statusOrb);
        state.Controls.Add(_status);
        state.Controls.Add(_statusDetail);
        layout.Controls.Add(state, 0, 2);

        var safety = new Label
        {
            Text = "●  Protegido por usuário e senha", AutoSize = true, Font = AppTheme.Body(8.4f),
            ForeColor = Color.FromArgb(136, 238, 205), BackColor = Color.Transparent
        };
        layout.Controls.Add(safety, 0, 3);
        panel.Controls.Add(layout);
        return panel;
    }

    private Control BuildContentPanel()
    {
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = AppTheme.Canvas, RowCount = 5, ColumnCount = 1,
            Padding = new Padding(8, 4, 2, 2)
        };
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var header = new FlowLayoutPanel
        {
            AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 18)
        };
        header.Controls.Add(new Label
        {
            Text = "Configurar conexão", AutoSize = true, Font = AppTheme.Display(20, FontStyle.Bold),
            ForeColor = AppTheme.Text
        });
        header.Controls.Add(new Label
        {
            Text = "Defina o acesso e deixe o ProxyGen cuidar do restante.", AutoSize = true,
            ForeColor = AppTheme.Muted, Font = AppTheme.Body(9.2f), Margin = new Padding(0, 4, 0, 0)
        });
        content.Controls.Add(header, 0, 0);
        content.Controls.Add(BuildSettingsCard(), 0, 1);
        content.Controls.Add(BuildAddressCard(), 0, 2);
        content.Controls.Add(BuildTunnelCard(), 0, 3);
        content.Controls.Add(BuildActivityCard(), 0, 4);
        return content;
    }

    private Control BuildSettingsCard()
    {
        var card = new RoundedPanel
        {
            Dock = DockStyle.Top, Height = 350, Radius = 18, ForeColor = AppTheme.Surface,
            BorderColor = AppTheme.Border, Padding = new Padding(24), Margin = new Padding(0, 0, 0, 14)
        };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Color.White, ColumnCount = 2, RowCount = 5
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        grid.Controls.Add(Field("Usuário", _username), 0, 0);
        grid.Controls.Add(Field("Porta", _port), 1, 0);
        var passwordField = Field("Senha", _password);
        grid.Controls.Add(passwordField, 0, 1);
        grid.SetColumnSpan(passwordField, 2);

        var options = new FlowLayoutPanel
        {
            AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Margin = new Padding(0, 4, 0, 4)
        };
        StyleCheck(_showPassword);
        StyleCheck(_useUpnp);
        StyleCheck(_startWithWindows);
        options.Controls.Add(_showPassword);
        options.Controls.Add(_useUpnp);
        options.Controls.Add(_startWithWindows);
        grid.Controls.Add(options, 0, 2);
        grid.SetColumnSpan(options, 2);

        var tools = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Height = 42, Margin = new Padding(0, 8, 0, 8) };
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _firewall.Dock = DockStyle.Fill;
        _firewall.Margin = new Padding(0, 0, 6, 0);
        var regenerate = new FluentButton
        {
            Text = "Gerar nova senha", Dock = DockStyle.Fill,
            NormalColor = Color.FromArgb(242, 244, 247), HoverColor = Color.FromArgb(231, 235, 240),
            ForeColor = AppTheme.Text, Margin = new Padding(6, 0, 0, 0)
        };
        regenerate.Click += (_, _) => _password.Text = GenerateSecret();
        tools.Controls.Add(_firewall, 0, 0);
        tools.Controls.Add(regenerate, 1, 0);
        grid.Controls.Add(tools, 0, 3);
        grid.SetColumnSpan(tools, 2);

        var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        _start.Dock = DockStyle.Fill;
        _start.Margin = new Padding(0, 0, 6, 0);
        _stop.Dock = DockStyle.Fill;
        _stop.Margin = new Padding(6, 0, 0, 0);
        actions.Controls.Add(_start, 0, 0);
        actions.Controls.Add(_stop, 1, 0);
        grid.Controls.Add(actions, 0, 4);
        grid.SetColumnSpan(actions, 2);
        card.Controls.Add(grid);
        return card;
    }

    private Control BuildAddressCard()
    {
        var card = new RoundedPanel
        {
            Dock = DockStyle.Top, Height = 100, Radius = 16, ForeColor = Color.FromArgb(232, 243, 253),
            BorderColor = Color.FromArgb(196, 221, 245), Padding = new Padding(20, 14, 16, 14),
            Margin = new Padding(0, 0, 0, 14)
        };
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(232, 243, 253), ColumnCount = 2, RowCount = 2 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.Controls.Add(new Label
        {
            Text = "ENDEREÇO PARA COLAR", AutoSize = true, Font = AppTheme.Body(7.8f, FontStyle.Bold),
            ForeColor = AppTheme.Blue
        }, 0, 0);
        _address.BackColor = Color.FromArgb(232, 243, 253);
        _address.ForeColor = AppTheme.Text;
        _address.Font = AppTheme.Body(9.5f, FontStyle.Bold);
        _address.Dock = DockStyle.Fill;
        _address.Margin = new Padding(0, 7, 10, 0);
        _address.Text = "O endereço aparecerá quando o proxy for iniciado";
        table.Controls.Add(_address, 0, 1);
        _copy.Dock = DockStyle.Fill;
        _copy.Margin = new Padding(8, 3, 0, 3);
        table.Controls.Add(_copy, 1, 0);
        table.SetRowSpan(_copy, 2);
        card.Controls.Add(table);
        return card;
    }

    private Control BuildTunnelCard()
    {
        var card = new RoundedPanel
        {
            Dock = DockStyle.Top, Height = 112, Radius = 16, ForeColor = AppTheme.Surface,
            BorderColor = AppTheme.Border, Padding = new Padding(20, 14, 16, 14), Margin = new Padding(0, 0, 0, 14)
        };
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, ColumnCount = 2, RowCount = 3 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.Controls.Add(new Label
        {
            Text = "PROMOGEN · SEM ABRIR PORTA (FUNCIONA COM CGNAT)", AutoSize = true,
            Font = AppTheme.Body(7.8f, FontStyle.Bold), ForeColor = AppTheme.Blue
        }, 0, 0);
        _promoKey.Dock = DockStyle.Fill;
        _promoKey.Font = AppTheme.Body(9.5f);
        _promoKey.BorderStyle = BorderStyle.FixedSingle;
        _promoKey.BackColor = Color.FromArgb(248, 250, 252);
        _promoKey.Margin = new Padding(0, 7, 10, 0);
        table.Controls.Add(_promoKey, 0, 1);
        _tunnelButton.Dock = DockStyle.Fill;
        _tunnelButton.Margin = new Padding(8, 3, 0, 3);
        table.Controls.Add(_tunnelButton, 1, 0);
        table.SetRowSpan(_tunnelButton, 2);
        _tunnelStatus.Font = AppTheme.Body(8.6f);
        _tunnelStatus.ForeColor = AppTheme.Muted;
        _tunnelStatus.Margin = new Padding(0, 6, 0, 0);
        table.Controls.Add(_tunnelStatus, 0, 2);
        table.SetColumnSpan(_tunnelStatus, 2);
        card.Controls.Add(table);
        return card;
    }

    private void ToggleTunnel()
    {
        if (_tunnel.Running)
        {
            _tunnel.Stop();
            _settings.PromoGenKey = "";
            SaveQuietly();
            AppendLog("Túnel do PromoGen desligado.");
            return;
        }
        try
        {
            TunnelKey.Parse(_promoKey.Text); // valida antes de guardar
            _settings.PromoGenKey = _promoKey.Text.Trim();
            SaveQuietly();
            _tunnel.Start(_settings.PromoGenKey);
        }
        catch (FormatException ex)
        {
            AppendLog("ERRO: " + ex.Message);
            MessageBox.Show(this, ex.Message, "ProxyGen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void SaveQuietly()
    {
        if (_previewMode) return;
        try { SettingsStore.Save(_settings); }
        catch (Exception ex) { AppendLog("Não foi possível salvar as configurações: " + ex.Message); }
    }

    private void ShowTunnelState(TunnelState state)
    {
        (_tunnelStatus.Text, _tunnelStatus.ForeColor) = state switch
        {
            TunnelState.Online => ("● Conectado: o PromoGen sai pela internet desta casa.", AppTheme.Mint),
            TunnelState.Connecting => ("● Conectando ao PromoGen…", Color.FromArgb(214, 158, 0)),
            TunnelState.InvalidKey => ("● Chave recusada. Gere outra no PromoGen e cole aqui.", AppTheme.Danger),
            _ => ("Desligado. Gere a chave em PromoGen → Configurações → WhatsApp.", AppTheme.Muted)
        };
        _tunnelButton.Text = _tunnel.Running ? "Desconectar" : "Conectar ao PromoGen";
        _promoKey.Enabled = !_tunnel.Running;
    }

    private Control BuildActivityCard()
    {
        var card = new RoundedPanel
        {
            Dock = DockStyle.Fill, Radius = 16, ForeColor = AppTheme.Surface,
            BorderColor = AppTheme.Border, Padding = new Padding(20, 14, 12, 12)
        };
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, RowCount = 2 };
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.Controls.Add(new Label
        {
            Text = "Atividade recente", AutoSize = true, Font = AppTheme.Body(9, FontStyle.Bold),
            ForeColor = AppTheme.Text, Margin = new Padding(0, 0, 0, 9)
        });
        table.Controls.Add(_log, 0, 1);
        card.Controls.Add(table);
        return card;
    }

    private static Control Field(string label, Control input)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, RowCount = 2, Margin = new Padding(0, 0, 12, 10) };
        panel.Controls.Add(new Label
        {
            Text = label, AutoSize = true, Font = AppTheme.Body(8.5f, FontStyle.Bold),
            ForeColor = AppTheme.Text, Margin = new Padding(0, 0, 0, 6)
        });
        input.Dock = DockStyle.Fill;
        input.Height = 34;
        input.Font = AppTheme.Body(10);
        input.BackColor = Color.FromArgb(248, 250, 252);
        input.ForeColor = AppTheme.Text;
        if (input is TextBox text) text.BorderStyle = BorderStyle.FixedSingle;
        panel.Controls.Add(input, 0, 1);
        return panel;
    }

    private static void StyleCheck(CheckBox check)
    {
        check.AutoSize = true;
        check.Font = AppTheme.Body(8.8f);
        check.ForeColor = AppTheme.Text;
        check.BackColor = Color.White;
        check.Cursor = Cursors.Hand;
        check.Margin = new Padding(0, 3, 0, 3);
    }

    private static Image? LoadLogo()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ProxyGen.Assets.proxygen-logo.png");
        return stream is null ? null : new Bitmap(stream);
    }

    private void WireEvents()
    {
        _start.Click += async (_, _) => await StartProxyAsync();
        _stop.Click += async (_, _) => await StopProxyAsync();
        _copy.Click += (_, _) =>
        {
            if (_address.TextLength == 0) return;
            Clipboard.SetText(_address.Text);
            _copy.Text = "Copiado ✓";
            var timer = new System.Windows.Forms.Timer { Interval = 1600 };
            timer.Tick += (_, _) => { _copy.Text = "Copiar"; timer.Stop(); timer.Dispose(); };
            timer.Start();
        };
        _showPassword.CheckedChanged += (_, _) => _password.UseSystemPasswordChar = !_showPassword.Checked;
        _firewall.Click += async (_, _) =>
        {
            var result = await FirewallManager.EnsurePortAllowedAsync((int)_port.Value, this);
            AppendLog(result.Message);
            MessageBox.Show(this, result.Message, "Firewall do Windows", MessageBoxButtons.OK,
                result.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        };
        _server.Log += message => Ui(() => AppendLog(message));
        _tunnel.Log += message => Ui(() => AppendLog(message));
        _tunnel.StateChanged += state => Ui(() => ShowTunnelState(state));
        _tunnelButton.Click += (_, _) => ToggleTunnel();
        FormClosing += OnFormClosing;
    }

    private async Task StartProxyAsync()
    {
        try
        {
            _settings = ReadSettings();
            Validate(_settings);
            SettingsStore.Save(_settings);
            ToggleInputs(false);
            SetState("Iniciando", "Preparando a conexão segura", false, Color.FromArgb(255, 198, 61));
            var firewall = await FirewallManager.EnsurePortAllowedAsync(_settings.Port, this);
            AppendLog(firewall.Message);
            if (!firewall.Success)
                throw new InvalidOperationException(firewall.Message);
            _server.Start(_settings.Port, _settings.Username, _settings.Password);
            if (_settings.UseUpnp)
            {
                var result = await _upnp.TryOpenAsync(_settings.Port);
                AppendLog(result.Message);
            }

            var publicIp = await PublicAddressService.GetPublicIpAsync();
            var host = publicIp ?? NetworkInfo.GetLanAddress();
            _address.Text = $"socks5://{Uri.EscapeDataString(_settings.Username)}:{Uri.EscapeDataString(_settings.Password)}@{host}:{_settings.Port}";
            _copy.Enabled = true;
            if (publicIp is null)
                SetState("Ligado", "IP público não identificado", true, Color.FromArgb(255, 198, 61));
            else
            {
                SetState("Conectado", "Pronto para uso", true, AppTheme.Mint);
                AppendLog($"Endereço público identificado: {publicIp}:{_settings.Port}");
            }
            _proxyActive = true;
        }
        catch (Exception ex)
        {
            _server.Stop();
            _proxyActive = false;
            ToggleInputs(true);
            SetState("Falha ao iniciar", "Revise os detalhes da conexão", false, AppTheme.Danger);
            AppendLog("ERRO: " + ex.Message);
            MessageBox.Show(this, ex.Message, "ProxyGen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task StopProxyAsync()
    {
        _server.Stop();
        _proxyActive = false;
        await _upnp.TryCloseAsync();
        ToggleInputs(true);
        _address.Text = "O endereço aparecerá quando o proxy for iniciado";
        _copy.Enabled = false;
        SetState("Desligado", "Aguardando para iniciar", false, Color.FromArgb(135, 153, 178));
        AppendLog("Proxy desligado.");
    }

    private void SetState(string title, string detail, bool active, Color color)
    {
        _status.Text = title;
        _statusDetail.Text = detail;
        _statusDetail.ForeColor = active ? Color.FromArgb(151, 236, 207) : Color.FromArgb(167, 190, 218);
        _statusOrb.Active = active;
    }

    private void ConfigureTray()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir ProxyGen", null, (_, _) => RestoreFromTray());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Encerrar", null, (_, _) =>
        {
            _allowExit = true;
            _tunnel.Dispose();
            _server.Dispose();
            _upnp.Dispose();
            _tray.Visible = false;
            Close();
        });
        _tray.Icon = Icon;
        _tray.Text = "ProxyGen";
        _tray.ContextMenuStrip = menu;
        _tray.Visible = true;
        _tray.DoubleClick += (_, _) => RestoreFromTray();
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            ShowTrayMessage("ProxyGen continua ativo", "Use o ícone ao lado do relógio para abrir ou encerrar.");
            return;
        }

        _tunnel.Dispose();
        _server.Dispose();
        _upnp.Dispose();
        _tray.Dispose();
    }

    private void ShowTrayMessage(string title, string message)
    {
        _tray.BalloonTipTitle = title;
        _tray.BalloonTipText = message;
        _tray.ShowBalloonTip(3500);
    }

    private void LoadSettings()
    {
        _settings = _previewMode
            ? new ProxySettings { Username = "proxy", Password = GenerateSecret(), Port = 1080, UseUpnp = true,
                StartWithWindows = true, AutoStartProxy = false }
            : SettingsStore.Load();
        if (string.IsNullOrWhiteSpace(_settings.Username)) _settings.Username = "proxy";
        if (string.IsNullOrWhiteSpace(_settings.Password)) _settings.Password = GenerateSecret();
        _port.Value = Math.Clamp(_settings.Port, 1024, 65535);
        _username.Text = _settings.Username;
        _password.Text = _settings.Password;
        _useUpnp.Checked = _settings.UseUpnp;
        _startWithWindows.Checked = _settings.StartWithWindows;
        _promoKey.Text = _settings.PromoGenKey;
        ShowTunnelState(TunnelState.Off);
    }

    private ProxySettings ReadSettings() => new()
    {
        Port = (int)_port.Value, Username = _username.Text.Trim(), Password = _password.Text,
        UseUpnp = _useUpnp.Checked, StartWithWindows = _startWithWindows.Checked,
        AutoStartProxy = _startWithWindows.Checked, PromoGenKey = _settings.PromoGenKey
    };

    private static void Validate(ProxySettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Username) || settings.Username.Length > 64)
            throw new ArgumentException("Informe um usuário de até 64 caracteres.");
        if (string.IsNullOrWhiteSpace(settings.Password) || settings.Password.Length > 128)
            throw new ArgumentException("Informe uma senha de até 128 caracteres.");
        if (settings.Username.Contains(':') || settings.Password.Contains(':'))
            throw new ArgumentException("Usuário e senha não podem conter dois-pontos.");
    }

    private void ToggleInputs(bool enabled)
    {
        foreach (var control in new Control[] { _port, _username, _password, _useUpnp, _startWithWindows, _firewall })
            control.Enabled = enabled;
        _start.Enabled = enabled;
        _stop.Enabled = !enabled;
    }

    private void AppendLog(string message) =>
        _log.AppendText($"{DateTime.Now:HH:mm}   {message}{Environment.NewLine}");

    private void Ui(Action action)
    {
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke(action); else action();
    }

    private static string GenerateSecret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
