using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using CodKbmBridge.Services;
using CodKbmBridge.Themes;
using CodKbmBridge.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CodKbmBridge.Views;

// "Move the mouse you play with": while open, every mouse is read (and still moves the
// Windows cursor) so the one the player moves can be told apart from receivers that
// share a name or a headset that also reports as a mouse.
public partial class FindMouseDialog : PemWindow
{
    private readonly BridgeService _bridge;
    private readonly DispatcherTimer _timer;
    private readonly ObservableCollection<Row> _rows = new();

    public MouseItem? Chosen { get; private set; }

    public FindMouseDialog(BridgeService bridge)
    {
        InitializeComponent();
        _bridge = bridge;
        _bridge.SetArmed(false);
        _bridge.Detecting = true;

        foreach (var m in MainViewModel.DescribeMice(_bridge.ListMice()))
        {
            var (total, _) = _bridge.MouseActivity(m.Device);
            _rows.Add(new Row(m, total));
        }
        List.ItemsSource = _rows;
        if (_rows.Count == 0) Verdict.Text = Loc.T("S.FindMouse.NoneFound");

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += (_, _) => Poll();
        _timer.Start();
    }

    private void Poll()
    {
        foreach (var r in _rows)
        {
            var (total, ago) = _bridge.MouseActivity(r.Item.Device);
            r.Count = total - r.Start;
            r.Moving = ago < 0.25 && r.Count > 0;
            r.Status = r.Count == 0 ? Loc.T("S.FindMouse.Still") : Loc.F("S.FindMouse.Moved", r.Count);
        }
        var best = _rows.Where(r => r.Count >= 300).OrderByDescending(r => r.Count).FirstOrDefault();
        foreach (var r in _rows) r.Best = r == best;
        UseButton.IsEnabled = best is not null;
        if (best is not null) Verdict.Text = Loc.F("S.FindMouse.Found", best.Name);
        else if (_rows.Count > 0) Verdict.Text = Loc.T("S.FindMouse.KeepMoving");
    }

    private void Use_Click(object sender, RoutedEventArgs e)
    {
        Chosen = _rows.FirstOrDefault(r => r.Best)?.Item;
        DialogResult = Chosen is not null;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    protected override void OnClosing(CancelEventArgs e)
    {
        _timer.Stop();
        _bridge.Detecting = false;
        base.OnClosing(e);
    }

    public sealed partial class Row : ObservableObject
    {
        public MouseItem Item { get; }
        public long Start { get; }
        public string Name => Item.Display;
        public string Detail => $"#{Item.Device}  ·  {Item.Instance ?? Item.Hwid}";

        [ObservableProperty] private long count;
        [ObservableProperty] private bool moving;
        [ObservableProperty] private bool best;
        [ObservableProperty] private string status = "";

        public Row(MouseItem item, long start)
        {
            Item = item;
            Start = start;
            status = Loc.T("S.FindMouse.Still");
        }
    }
}
