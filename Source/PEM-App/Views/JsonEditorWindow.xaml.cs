using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;
using CodKbmBridge.Services;
using CodKbmBridge.Themes;

namespace CodKbmBridge.Views;

// Plain JSON editor. The validator throws with a readable message when the text
// can't be used; Apply only closes the window after it passed.
public partial class JsonEditorWindow : PemWindow
{
    private readonly Action<string> _validate;
    private readonly string _original;

    public string Text => Editor.Text;

    public JsonEditorWindow(string title, string hint, string json, Action<string> validate)
    {
        InitializeComponent();
        Title = title;
        HintText.Text = hint;
        _validate = validate;
        _original = json;
        Editor.Text = json;
        SetStatus("", ok: true);
    }

    private bool Validate()
    {
        try
        {
            _validate(Editor.Text);
            SetStatus(Loc.T("S.Json.Valid"), ok: true);
            return true;
        }
        catch (JsonException ex)
        {
            var where = ex.LineNumber is long l ? " " + Loc.F("S.Json.Line", l + 1, (ex.BytePositionInLine ?? 0) + 1) : "";
            SetStatus(Loc.T("S.Json.Invalid") + where + "\n" + ex.Message, ok: false);
        }
        catch (Exception ex)
        {
            SetStatus(Loc.T("S.Json.Invalid") + "\n" + ex.Message, ok: false);
        }
        return false;
    }

    private void SetStatus(string text, bool ok)
    {
        Status.Text = text;
        Status.Foreground = (Brush)FindResource(ok ? "GoodBrush" : "DangerBrush");
    }

    private void Editor_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (Status is not null && Status.Text.Length > 0) SetStatus("", ok: true);
    }

    private void Format_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var node = JsonNode.Parse(Editor.Text, documentOptions: new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            });
            Editor.Text = node?.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) ?? Editor.Text;
            SetStatus(Loc.T("S.Json.Formatted"), ok: true);
        }
        catch (Exception ex)
        {
            SetStatus(Loc.T("S.Json.Invalid") + "\n" + ex.Message, ok: false);
        }
    }

    private void Check_Click(object sender, RoutedEventArgs e) => Validate();

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (!Validate()) return;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (Editor.Text != _original &&
            !PemMessage.Confirm(Loc.T("S.Json.DiscardConfirm"), Title, Loc.T("S.Json.Discard")))
            return;
        DialogResult = false;
    }
}
