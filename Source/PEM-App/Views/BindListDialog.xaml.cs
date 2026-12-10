using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using CodKbmBridge.Models;
using CodKbmBridge.Services;
using CodKbmBridge.Themes;
using CodKbmBridge.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CodKbmBridge.Views;

// Edits the ordered key list of one controller input (or a stick's five inputs).
// Works on copies; ApplyTo() writes them back when the user saves.
public partial class BindListDialog : PemWindow
{
    private readonly Profile _profile;
    private readonly PadBrand _brand;
    private readonly List<Section> _sections = new();

    internal PadBrand Brand => _brand;

    public BindListDialog(Profile profile, PadControl[] controls, string title, PadBrand brand)
    {
        InitializeComponent();
        _profile = profile;
        _brand = brand;

        HeaderText.Text = title;
        var role = controls.Length == 1 ? ControlText.Role(controls[0]) : "";
        RoleText.Text = role.Length > 0 ? Loc.F("S.BindEdit.RoleLine", role) : Loc.T("S.BindEdit.RoleNone");

        foreach (var c in controls)
        {
            var s = new Section(this, c, ControlText.Name(c, brand), ControlText.Role(c), controls.Length > 1);
            foreach (var b in ControlText.Ordered(profile, c)) s.Rows.Add(new Row(s, b.Clone()));
            _sections.Add(s);
        }
        SectionList.ItemsSource = _sections;
        Refresh();
    }

    // Writes the edited lists into the profile (replacing these inputs' binds).
    public void ApplyTo(Profile p)
    {
        var controls = _sections.Select(s => s.Control).ToHashSet();
        p.Binds.RemoveAll(b => controls.Contains(b.Control));
        foreach (var s in _sections)
        {
            int rank = 0;
            foreach (var r in s.Rows)
            {
                r.Model.Control = s.Control;
                r.Model.Rank = rank++;
                p.Binds.Add(r.Model);
            }
        }
    }

    internal void Refresh()
    {
        // Conflicts are judged against the whole profile with this dialog's edits in place.
        var controls = _sections.Select(s => s.Control).ToHashSet();
        var all = _profile.Binds.Where(b => !controls.Contains(b.Control)).ToList();
        foreach (var s in _sections)
        {
            int rank = 0;
            foreach (var r in s.Rows) { r.Model.Control = s.Control; r.Model.Rank = rank++; all.Add(r.Model); }
        }
        var losers = BindResolver.Losers(all);
        var winners = losers.GroupBy(kv => kv.Value).ToDictionary(g => g.Key, g => g.Select(kv => kv.Key).ToList());

        foreach (var s in _sections)
        {
            for (int i = 0; i < s.Rows.Count; i++)
            {
                var r = s.Rows[i];
                r.Number = i + 1;
                r.CanMoveUp = i > 0;
                r.CanMoveDown = i < s.Rows.Count - 1;
                r.TriggerText = r.Model.Trigger.Describe();
                if (losers.TryGetValue(r.Model, out var winner))
                    r.ConflictText = winner.Control == r.Model.Control
                        ? Loc.T("S.BindEdit.Duplicate")
                        : Loc.F("S.BindEdit.LosesTo", ControlText.Name(winner.Control, _brand));
                else if (winners.TryGetValue(r.Model, out var beaten))
                    r.ConflictText = Loc.F("S.BindEdit.WinsOver",
                        string.Join(", ", beaten.Select(b => ControlText.Name(b.Control, _brand)).Distinct()));
                else
                    r.ConflictText = "";
            }
            s.NotifyEmpty();
        }
    }

    private InputTrigger? Capture()
    {
        var dlg = new CaptureDialog { Owner = this };
        return dlg.ShowDialog() == true ? dlg.Captured : null;
    }

    private static Row? RowOf(object sender) => (sender as FrameworkElement)?.DataContext as Row;
    private static Section? SectionOf(object sender) => (sender as FrameworkElement)?.DataContext as Section;

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var s = SectionOf(sender);
        if (s is null) return;
        var t = Capture();
        if (t is null) return;
        s.Rows.Add(new Row(s, new Bind { Control = s.Control, Trigger = t, Mode = BindMode.Hold }));
        Refresh();
    }

    private void ChangeKey_Click(object sender, RoutedEventArgs e)
    {
        var r = RowOf(sender);
        if (r is null) return;
        var t = Capture();
        if (t is null) return;
        r.Model.Trigger = t;
        Refresh();
    }

    private void Move(object sender, int delta)
    {
        var r = RowOf(sender);
        if (r is null) return;
        var rows = r.Section.Rows;
        int i = rows.IndexOf(r), j = i + delta;
        if (i < 0 || j < 0 || j >= rows.Count) return;
        rows.Move(i, j);
        Refresh();
    }

    private void Up_Click(object sender, RoutedEventArgs e)   => Move(sender, -1);
    private void Down_Click(object sender, RoutedEventArgs e) => Move(sender, +1);

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        var r = RowOf(sender);
        if (r is null) return;
        r.Section.Rows.Remove(r);
        Refresh();
    }

    private void Save_Click(object sender, RoutedEventArgs e)   => DialogResult = true;
    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    // ---- row / section view models ------------------------------------------------

    public sealed record ModeOption(BindMode Mode, string Name, string Tip);

    // "Also press" choices for a row of this input: nothing, or any other controller input.
    public sealed record AlsoOption(PadControl Control, string Name);

    public static IReadOnlyList<AlsoOption> AlsoOptions(PadControl own, PadBrand brand) =>
        new[] { new AlsoOption(PadControl.None, Loc.T("S.BindEdit.AlsoNone")) }
            .Concat(PadControls.All.Where(c => c != own).Select(c => new AlsoOption(c, "+ " + ControlText.Name(c, brand))))
            .ToList();

    public static IReadOnlyList<ModeOption> ModeOptions() => new[]
    {
        new ModeOption(BindMode.Hold,      Loc.T("S.Mode.Hold"),      Loc.T("S.Tip.Mode.Hold")),
        new ModeOption(BindMode.LongPress, Loc.T("S.Mode.LongPress"), Loc.T("S.Tip.Mode.LongPress")),
        new ModeOption(BindMode.Toggle,    Loc.T("S.Mode.Toggle"),    Loc.T("S.Tip.Mode.Toggle")),
        new ModeOption(BindMode.Tap,       Loc.T("S.Mode.Tap"),       Loc.T("S.Tip.Mode.Tap")),
        new ModeOption(BindMode.RapidFire, Loc.T("S.Mode.RapidFire"), Loc.T("S.Tip.Mode.RapidFire")),
    };

    public sealed class Section : ObservableObject
    {
        public BindListDialog Owner { get; }
        public PadControl Control { get; }
        public string Title { get; }
        public string Role { get; }
        public bool ShowHeader { get; }
        public ObservableCollection<Row> Rows { get; } = new();
        public bool IsEmpty => Rows.Count == 0;

        public Section(BindListDialog owner, PadControl c, string title, string role, bool showHeader)
        {
            Owner = owner; Control = c; Title = title; ShowHeader = showHeader;
            Role = role.Length > 0 ? Loc.F("S.BindEdit.RoleLine", role) : "";
        }

        public void NotifyEmpty() => OnPropertyChanged(nameof(IsEmpty));
    }

    public sealed partial class Row : ObservableObject
    {
        public Section Section { get; }
        public Bind Model { get; }
        public IReadOnlyList<ModeOption> Modes { get; } = ModeOptions();
        public IReadOnlyList<AlsoOption> Also { get; }

        [ObservableProperty] private int number;
        [ObservableProperty] private bool canMoveUp;
        [ObservableProperty] private bool canMoveDown;
        [ObservableProperty] private string triggerText = "";
        [ObservableProperty] private string conflictText = "";
        [ObservableProperty] private ModeOption? selectedMode;
        [ObservableProperty] private AlsoOption? selectedAlso;

        public Row(Section section, Bind model)
        {
            Section = section;
            Model = model;
            if (model.Mode == BindMode.Turbo) model.Mode = BindMode.RapidFire;
            selectedMode = Modes.FirstOrDefault(m => m.Mode == model.Mode) ?? Modes[0];
            Also = AlsoOptions(section.Control, section.Owner.Brand);
            selectedAlso = Also.FirstOrDefault(a => a.Control == model.AlsoPress) ?? Also[0];
        }

        partial void OnSelectedAlsoChanged(AlsoOption? value) => Model.AlsoPress = value?.Control ?? PadControl.None;

        public bool HasConflict => ConflictText.Length > 0;
        public bool ShowLongPress => Model.Mode == BindMode.LongPress;
        public bool ShowRapid => Model.Mode == BindMode.RapidFire;

        public int LongPressMs
        {
            get => Model.LongPressMs;
            set { Model.LongPressMs = Math.Clamp(value, 100, 3000); OnPropertyChanged(); }
        }

        public double RapidHz
        {
            get => Model.RapidHz;
            set { Model.RapidHz = Math.Clamp(Math.Round(value, 1), 1, 30); OnPropertyChanged(); }
        }

        partial void OnConflictTextChanged(string value) => OnPropertyChanged(nameof(HasConflict));

        partial void OnSelectedModeChanged(ModeOption? value)
        {
            if (value is null) return;
            Model.Mode = value.Mode;
            OnPropertyChanged(nameof(ShowLongPress));
            OnPropertyChanged(nameof(ShowRapid));
            Section.Owner.Refresh();    // long press vs normal changes what conflicts
        }
    }
}
