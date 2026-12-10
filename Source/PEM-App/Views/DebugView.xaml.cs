using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CodKbmBridge.Services;
using Microsoft.Win32;

namespace CodKbmBridge.Views;

// Live log of Debug mode. Lines come from DebugLog (any thread) and are shown in batches.
public partial class DebugView : UserControl
{
    private const int MaxLines = 4000;
    private readonly DispatcherTimer _timer;
    private readonly LinkedList<string> _lines = new();
    private readonly List<string> _held = new();
    private bool _paused;

    public DebugView()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _timer.Tick += (_, _) => Pump();
        // Only drain while the page is on screen; DebugLog keeps a bounded backlog meanwhile.
        IsVisibleChanged += (_, _) => { if (IsVisible) { Pump(); _timer.Start(); } else _timer.Stop(); };
    }

    private void Pump()
    {
        var fresh = DebugLog.Drain();
        if (fresh.Count == 0) return;
        if (_paused) { _held.AddRange(fresh); UpdateCount(); return; }
        Append(fresh);
    }

    private void Append(List<string> fresh)
    {
        foreach (var l in fresh) _lines.AddLast(l);
        while (_lines.Count > MaxLines) _lines.RemoveFirst();
        var sb = new StringBuilder(_lines.Count * 80);
        foreach (var l in _lines) sb.Append(l).Append('\n');
        Terminal.Text = sb.ToString();
        if (AutoScroll.IsChecked == true) Terminal.ScrollToEnd();
        UpdateCount();
    }

    private void UpdateCount() =>
        CountText.Text = Loc.F("S.Debug.Count", _lines.Count) + (_held.Count > 0 ? "  ·  " + Loc.F("S.Debug.Held", _held.Count) : "");

    private void Pause_Click(object sender, RoutedEventArgs e)
    {
        _paused = !_paused;
        PauseText.Text = Loc.T(_paused ? "S.Debug.Resume" : "S.Debug.Pause");
        if (!_paused && _held.Count > 0)
        {
            var held = new List<string>(_held);
            _held.Clear();
            Append(held);
        }
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        _lines.Clear();
        _held.Clear();
        Terminal.Clear();
        UpdateCount();
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText(Terminal.Text); } catch { }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "Log|*.log;*.txt",
            FileName = $"PEM-debug-{DateTime.Now:yyyyMMdd-HHmmss}.log",
        };
        if (dlg.ShowDialog() != true) return;
        try { File.WriteAllText(dlg.FileName, Terminal.Text); }
        catch (Exception ex) { PemMessage.Show(ex.Message, Loc.T("S.Nav.Debug"), PemMessageKind.Error); }
    }
}
