using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using CodKbmBridge.Models;
using CodKbmBridge.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CodKbmBridge.ViewModels;

// Items of the macro editor's drop-down lists. A new language or controller brand only
// renames them (Name raises PropertyChanged): if the list were replaced by new objects, every
// open drop-down would lose its selection and show an empty step or trigger.
public sealed class ControlOption : ObservableObject
{
    private string _name;
    public ControlOption(PadControl control, string name) { Control = control; _name = name; }
    public PadControl Control { get; }
    public string Name { get => _name; set => SetProperty(ref _name, value); }
    public override string ToString() => Name;
}

public sealed class ChoiceOption<T> : ObservableObject
{
    private string _name;
    public ChoiceOption(T value, string name) { Value = value; _name = name; }
    public T Value { get; }
    public string Name { get => _name; set => SetProperty(ref _name, value); }
    public override string ToString() => Name;
}

public partial class MacroStepViewModel : ObservableObject
{
    public MacroStep Model { get; }
    public event Action? Changed;

    [ObservableProperty] private PadControl control;
    [ObservableProperty] private int percent;
    [ObservableProperty] private int delayMs;
    [ObservableProperty] private int holdMs;
    [ObservableProperty] private bool untilReleased;
    [ObservableProperty] private bool withPrevious;
    [ObservableProperty] private int number;

    public MacroStepViewModel(MacroStep m)
    {
        Model = m;
        control = m.Control;
        percent = m.Percent;
        delayMs = m.DelayMs;
        holdMs = m.HoldMs;
        untilReleased = m.UntilReleased;
        withPrevious = m.WithPrevious;
    }

    public bool UsesPercent => MacroRules.UsesPercent(Control);
    public bool IsFirst => Number == 1;
    public bool ShowWithPrevious => Number > 1;
    public bool CanHaveWait => !WithPrevious;
    public bool CanHaveHold => !UntilReleased;

    partial void OnNumberChanged(int value)
    {
        OnPropertyChanged(nameof(IsFirst));
        OnPropertyChanged(nameof(ShowWithPrevious));
    }

    partial void OnControlChanged(PadControl value)
    {
        Model.Control = MacroRules.IsStepControl(value) ? value : PadControl.None;
        OnPropertyChanged(nameof(UsesPercent));
        Changed?.Invoke();
    }
    partial void OnPercentChanged(int value)     { Model.Percent = Math.Clamp(value, 1, 100); Changed?.Invoke(); }
    partial void OnDelayMsChanged(int value)     { Model.DelayMs = Math.Clamp(value, 0, MacroRules.MaxDelayMs); Changed?.Invoke(); }
    partial void OnHoldMsChanged(int value)      { Model.HoldMs = Math.Clamp(value, 1, MacroRules.MaxHoldMs); Changed?.Invoke(); }
    partial void OnUntilReleasedChanged(bool value) { Model.UntilReleased = value; OnPropertyChanged(nameof(CanHaveHold)); Changed?.Invoke(); }
    partial void OnWithPreviousChanged(bool value)  { Model.WithPrevious = value; OnPropertyChanged(nameof(CanHaveWait)); Changed?.Invoke(); }
}

public partial class MacroViewModel : ObservableObject
{
    private readonly Func<PadBrand> _brand;
    private bool _loading;

    public Macro Model { get; private set; }
    public event Action? Changed;

    [ObservableProperty] private string name = "";
    [ObservableProperty] private bool enabled;
    [ObservableProperty] private string description = "";
    [ObservableProperty] private MacroSource source;
    [ObservableProperty] private PadControl triggerControl;
    [ObservableProperty] private MacroActivation activation;
    [ObservableProperty] private int loopCount;
    [ObservableProperty] private MacroCondition condition;

    public ObservableCollection<MacroStepViewModel> Steps { get; } = new();

    public MacroViewModel(Macro m, Func<PadBrand> brand)
    {
        _brand = brand;
        Model = m;
        LoadFromModel();
    }

    // Re-reads everything from Model (after a JSON edit replaced it).
    public void Replace(Macro m)
    {
        m.FileName = Model.FileName;
        Model = m;
        LoadFromModel();
        Changed?.Invoke();
    }

    private void LoadFromModel()
    {
        _loading = true;
        Name = Model.Name;
        Enabled = Model.Enabled;
        Description = Model.Description ?? "";
        Source = Model.Source;
        TriggerControl = Model.Control;
        Activation = Model.Activation;
        LoopCount = Model.LoopCount;
        Condition = Model.Condition == MacroCondition.ArmedOnly ? MacroCondition.Always : Model.Condition;
        foreach (var s in Steps) s.Changed -= StepChanged;
        Steps.Clear();
        foreach (var s in Model.Steps) Steps.Add(Track(new MacroStepViewModel(s)));
        Renumber();
        _loading = false;
        RefreshTexts();
    }

    private MacroStepViewModel Track(MacroStepViewModel s)
    {
        s.Changed += StepChanged;
        return s;
    }

    private void StepChanged()
    {
        RefreshTexts();
        Raise();
    }

    private void Raise()
    {
        if (_loading) return;
        Changed?.Invoke();
    }

    private void Renumber()
    {
        for (int i = 0; i < Steps.Count; i++) Steps[i].Number = i + 1;
        if (Steps.Count > 0 && Steps[0].WithPrevious) Steps[0].WithPrevious = false;
    }

    // ---- trigger --------------------------------------------------------------------

    public bool IsKeySource
    {
        get => Source == MacroSource.Key;
        set { if (value) Source = MacroSource.Key; }
    }
    public bool IsControllerSource
    {
        get => Source == MacroSource.Controller;
        set { if (value) Source = MacroSource.Controller; }
    }
    public bool IsWhileHeld
    {
        get => Activation == MacroActivation.WhileHeld;
        set { if (value) Activation = MacroActivation.WhileHeld; }
    }
    public bool IsToggle
    {
        get => Activation == MacroActivation.Toggle;
        set { if (value) Activation = MacroActivation.Toggle; }
    }
    public bool IsOncePerPress
    {
        get => Activation == MacroActivation.OncePerPress;
        set { if (value) Activation = MacroActivation.OncePerPress; }
    }

    public string KeyText => Model.Key.IsEmpty ? Loc.T("S.MacroEd.NoKey") : Model.Key.Describe();

    public void SetKey(InputTrigger t)
    {
        Model.Key = t.Clone();
        Source = MacroSource.Key;
        OnPropertyChanged(nameof(KeyText));
        RefreshTexts();
        Raise();
    }

    public string TriggerText => Source == MacroSource.Key
        ? KeyText
        : TriggerControl == PadControl.None ? Loc.T("S.MacroEd.NoControl") : ControlText.Name(TriggerControl, _brand());

    public string ListSubtitle => $"{TriggerText}  ·  {Loc.T(Activation switch
    {
        MacroActivation.Toggle => "S.MacroEd.Act.ToggleShort",
        MacroActivation.OncePerPress => "S.MacroEd.Act.OnceShort",
        _ => "S.MacroEd.Act.HeldShort",
    })}";

    partial void OnNameChanged(string value)        { Model.Name = value; Raise(); }
    partial void OnEnabledChanged(bool value)       { Model.Enabled = value; Raise(); }
    partial void OnDescriptionChanged(string value) { Model.Description = string.IsNullOrWhiteSpace(value) ? null : value; Raise(); }

    partial void OnSourceChanged(MacroSource value)
    {
        Model.Source = value;
        OnPropertyChanged(nameof(IsKeySource));
        OnPropertyChanged(nameof(IsControllerSource));
        RefreshTexts();
        Raise();
    }
    partial void OnTriggerControlChanged(PadControl value)
    {
        Model.Control = MacroRules.IsStepControl(value) ? value : PadControl.None;
        RefreshTexts();
        Raise();
    }
    partial void OnActivationChanged(MacroActivation value)
    {
        Model.Activation = value;
        OnPropertyChanged(nameof(IsWhileHeld));
        OnPropertyChanged(nameof(IsToggle));
        OnPropertyChanged(nameof(IsOncePerPress));
        RefreshTexts();
        Raise();
    }
    partial void OnLoopCountChanged(int value)
    {
        Model.LoopCount = Math.Clamp(value, 0, MacroRules.MaxLoops);
        RefreshTexts();
        Raise();
    }
    partial void OnConditionChanged(MacroCondition value)
    {
        Model.Condition = value;
        RefreshTexts();
        Raise();
    }

    // ---- steps --------------------------------------------------------------------

    public void AddStep()
    {
        var s = new MacroStep { Control = PadControl.A, Percent = 100, HoldMs = 50, DelayMs = Steps.Count == 0 ? 0 : 50 };
        Model.Steps.Add(s);
        Steps.Add(Track(new MacroStepViewModel(s)));
        Renumber();
        StepChanged();
    }

    public void RemoveStep(MacroStepViewModel s)
    {
        int i = Steps.IndexOf(s);
        if (i < 0) return;
        s.Changed -= StepChanged;
        Steps.RemoveAt(i);
        Model.Steps.Remove(s.Model);
        Renumber();
        StepChanged();
    }

    public void MoveStep(MacroStepViewModel s, int delta)
    {
        int from = Steps.IndexOf(s), to = from + delta;
        if (from < 0 || to < 0 || to >= Steps.Count) return;
        Steps.Move(from, to);
        Model.Steps.RemoveAt(from);
        Model.Steps.Insert(to, s.Model);
        Renumber();
        StepChanged();
    }

    // ---- plain-language description ---------------------------------------------------

    [ObservableProperty] private string summary = "";

    public void RefreshTexts()
    {
        OnPropertyChanged(nameof(TriggerText));
        OnPropertyChanged(nameof(ListSubtitle));
        OnPropertyChanged(nameof(KeyText));
        Summary = Describe(Model, _brand());
    }

    public static string Describe(Macro m, PadBrand brand)
    {
        var sb = new StringBuilder();
        string trigger = m.Source == MacroSource.Key
            ? (m.Key.IsEmpty ? Loc.T("S.MacroEd.NoKey") : m.Key.Describe())
            : (m.Control == PadControl.None ? Loc.T("S.MacroEd.NoControl") : ControlText.Name(m.Control, brand));

        if (!m.Enabled) sb.AppendLine(Loc.T("S.MacroSum.Disabled"));
        sb.AppendLine(Loc.F(m.Source == MacroSource.Key
            ? m.Activation switch
            {
                MacroActivation.Toggle => "S.MacroSum.StartToggleKey",
                MacroActivation.OncePerPress => "S.MacroSum.StartOnceKey",
                _ => "S.MacroSum.StartHeldKey",
            }
            : m.Activation switch
            {
                MacroActivation.Toggle => "S.MacroSum.StartToggleCtl",
                MacroActivation.OncePerPress => "S.MacroSum.StartOnceCtl",
                _ => "S.MacroSum.StartHeldCtl",
            }, trigger));

        if (m.Steps.Count == 0)
        {
            sb.AppendLine(Loc.T("S.MacroSum.NoSteps"));
            return sb.ToString().TrimEnd();
        }

        int n = 1;
        foreach (var s in m.Steps)
        {
            string what = StepAction(s, brand);
            string line;
            if (s.WithPrevious) line = Loc.F("S.MacroSum.WithPrev", what);
            else if (s.DelayMs > 0) line = Loc.F("S.MacroSum.AfterWait", s.DelayMs, what);
            else line = Loc.F("S.MacroSum.Now", what);
            line += " " + (s.UntilReleased ? Loc.T("S.MacroSum.UntilStop") : Loc.F("S.MacroSum.ForMs", s.HoldMs));
            sb.AppendLine($"{n++}. {line}");
        }

        bool holds = MacroRules.HoldsUntilStopped(m.Steps);
        if (m.LoopCount == 0) sb.AppendLine(Loc.T("S.MacroSum.RepeatForever"));
        else if (m.LoopCount > 1) sb.AppendLine(Loc.F("S.MacroSum.RepeatN", m.LoopCount));

        sb.AppendLine(Loc.F(m.Activation switch
        {
            MacroActivation.Toggle => "S.MacroSum.StopToggle",
            MacroActivation.OncePerPress => holds ? "S.MacroSum.StopOnceHolds" : "S.MacroSum.StopOnce",
            _ => "S.MacroSum.StopHeld",
        }, trigger));

        if (m.Condition is MacroCondition.AdsOnly or MacroCondition.WhileFiring or MacroCondition.NotFiring)
            sb.AppendLine(Loc.T("S.MacroSum.Cond." + m.Condition));
        if (m.Activation == MacroActivation.OncePerPress && m.LoopCount == 0)
            sb.AppendLine(Loc.T("S.MacroSum.OnceForeverWarn"));
        if (m.Source == MacroSource.Key && m.Key.IsEmpty)
            sb.AppendLine(Loc.T("S.MacroSum.NeedKey"));
        return sb.ToString().TrimEnd();
    }

    public static string StepAction(MacroStep s, PadBrand brand)
    {
        if (s.Control == PadControl.None) return Loc.T("S.MacroSum.Nothing");
        if (PadControls.IsLeftStickDirection(s.Control) || PadControls.IsRightStickDirection(s.Control))
            return Loc.F("S.MacroSum.Stick", ControlText.Name(s.Control, brand), s.Percent);
        if (s.Control is PadControl.LT or PadControl.RT && s.Percent < 100)
            return Loc.F("S.MacroSum.TriggerPct", ControlText.Name(s.Control, brand), s.Percent);
        return Loc.F("S.MacroSum.Press", ControlText.Name(s.Control, brand));
    }

    // Short label for a timeline lane.
    public static string LaneLabel(MacroStep s, PadBrand brand) =>
        s.Control == PadControl.None ? "—"
        : MacroRules.UsesPercent(s.Control) && s.Percent < 100 ? $"{ControlText.Name(s.Control, brand)} {s.Percent}%"
        : ControlText.Name(s.Control, brand);

    public static IReadOnlyList<ControlOption> ControlOptions(PadBrand brand) =>
        PadControls.All.Select(c => new ControlOption(c, ControlText.Name(c, brand))).ToList();
}
