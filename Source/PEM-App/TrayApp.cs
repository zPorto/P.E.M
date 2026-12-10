using System;
using System.Drawing;
using System.Windows.Forms;
using CodKbmBridge.Services;

namespace CodKbmBridge;

public sealed class TrayApp : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly BridgeService _bridge;
    private readonly Icon? _appIcon;
    private readonly ToolStripMenuItem _open, _power, _arm, _optimal, _exit;

    public TrayApp(BridgeService bridge)
    {
        _bridge = bridge;

        var menu = new ContextMenuStrip
        {
            Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors()) { RoundedEdges = false },
            BackColor = DarkMenuColors.Bg,
            ForeColor = DarkMenuColors.Fg,
            ShowImageMargin = false,
            Padding = new Padding(4),
            Font = new Font("Segoe UI", 9.5f),
        };
        _open    = new ToolStripMenuItem("", null, (_, _) => App.ShowMain()) { Font = new Font("Segoe UI", 9.5f, System.Drawing.FontStyle.Bold) };
        _power   = new ToolStripMenuItem("", null, (_, _) => { if (_bridge.Active) _bridge.Deactivate(); else App.TryActivate(); });
        _arm     = new ToolStripMenuItem("", null, (_, _) => _bridge.SetArmed(!_bridge.Armed));
        _optimal = new ToolStripMenuItem("", null, (_, _) => { App.ShowMain(); App.MainVm?.ShowOptimalSettingsCommand.Execute(null); });
        _exit    = new ToolStripMenuItem("", null, (_, _) => System.Windows.Application.Current.Shutdown());
        menu.Items.Add(_open);
        menu.Items.Add(_power);
        menu.Items.Add(_arm);
        menu.Items.Add(_optimal);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_exit);
        foreach (ToolStripItem item in menu.Items)
        {
            item.ForeColor = DarkMenuColors.Fg;
            item.Padding = new Padding(6, 4, 6, 4);
        }

        _appIcon = LoadAppIcon();
        _icon = new NotifyIcon
        {
            Icon = _appIcon ?? SystemIcons.Application,
            Visible = true,
            ContextMenuStrip = menu,
        };
        _icon.DoubleClick += (_, _) => App.ShowMain();
        _icon.BalloonTipClicked += (_, _) => App.ShowMain();
        _bridge.ArmedChanged += OnArmedChanged;
        _bridge.ActiveChanged += OnArmedChanged;
        LocalizationService.LanguageChanged += Relabel;
        Relabel();
    }

    private static Icon? LoadAppIcon()
    {
        try
        {
            var res = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/pem.ico"));
            if (res is null) return null;
            using var s = res.Stream;
            return new Icon(s, SystemInformation.SmallIconSize);
        }
        catch
        {
            return null;
        }
    }

    private void OnArmedChanged(bool _) => App.UiInvoke(Relabel);

    // Menu and tooltip text in the current language; called on language and armed changes.
    public void Relabel()
    {
        bool armed = _bridge.Armed, active = _bridge.Active;
        var key = ViewModels.MainViewModel.DescribeToggleKey(_bridge.Config.ToggleScanCode, _bridge.Config.ToggleIsExtended);
        _open.Text    = Loc.T("S.Tray.Open");
        _power.Text   = Loc.T(active ? "S.Power.TurnOff" : "S.Power.TurnOn");
        _arm.Text     = Loc.T(armed ? "S.Tray.Disarm" : "S.Tray.Arm");
        _arm.Enabled  = active;
        _optimal.Text = Loc.T("S.Optimal.WindowTitle");
        _exit.Text    = Loc.T("S.Tray.Exit");
        var text = active ? Loc.F(armed ? "S.Tray.TipArmed" : "S.Tray.TipDisarmed", key) : Loc.T("S.Tray.TipOff");
        _icon.Text = text.Length > 127 ? text[..127] : text;
    }

    // Balloon reminding that closing the window keeps P.E.M running in the tray.
    public void ShowHiddenHint(bool firstTimeOnly)
    {
        var cfg = _bridge.Config;
        if (firstTimeOnly && cfg.TrayHintShown) return;
        cfg.TrayHintShown = true;
        cfg.Save();
        _icon.ShowBalloonTip(5000, Loc.T("S.Tray.HiddenTitle"), Loc.T("S.Tray.HiddenBody"), ToolTipIcon.Info);
    }

    public void Dispose()
    {
        LocalizationService.LanguageChanged -= Relabel;
        _bridge.ArmedChanged -= OnArmedChanged;
        _bridge.ActiveChanged -= OnArmedChanged;
        _icon.Visible = false;
        _icon.Dispose();
        _appIcon?.Dispose();
    }

    // Dark palette for the WinForms tray menu, matching Themes/Dark.xaml.
    private sealed class DarkMenuColors : ProfessionalColorTable
    {
        public static readonly Color Bg      = Color.FromArgb(0x14, 0x19, 0x25);
        public static readonly Color Fg      = Color.FromArgb(0xF2, 0xF5, 0xFA);
        private static readonly Color Hover  = Color.FromArgb(0x1C, 0x22, 0x32);
        private static readonly Color Border = Color.FromArgb(0x2E, 0x39, 0x50);
        private static readonly Color Line   = Color.FromArgb(0x22, 0x2A, 0x3A);

        public override Color ToolStripDropDownBackground     => Bg;
        public override Color MenuBorder                      => Border;
        public override Color MenuItemBorder                  => Hover;
        public override Color MenuItemSelected                => Hover;
        public override Color MenuItemSelectedGradientBegin   => Hover;
        public override Color MenuItemSelectedGradientEnd     => Hover;
        public override Color MenuItemPressedGradientBegin    => Hover;
        public override Color MenuItemPressedGradientEnd      => Hover;
        public override Color ImageMarginGradientBegin        => Bg;
        public override Color ImageMarginGradientMiddle       => Bg;
        public override Color ImageMarginGradientEnd          => Bg;
        public override Color SeparatorDark                   => Line;
        public override Color SeparatorLight                  => Line;
    }
}
