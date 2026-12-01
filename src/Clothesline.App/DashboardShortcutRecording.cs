using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Clothesline.Core;

namespace Clothesline.App;

internal sealed partial class Dashboard
{
    private (string Id, ShortcutSettingButton Control)? recordingShortcut;

    private void StartShortcutRecording(string id, ShortcutSettingButton control)
    {
        if (!control.IsEnabled) return;
        var restart = recordingShortcut?.Id != id;
        StopShortcutRecording();
        if (!restart) return;
        if (control.IsVisible) control.Focus();
        recordingShortcut = (id, control);
        library?.Desktop?.SetShortcutRecorder(RecordRegisteredShortcut);
        UpdateShortcutRecordingPrompt();
    }

    private bool RecordRegisteredShortcut(string gesture)
    {
        if (recordingShortcut is null || !IsActive) return false;
        StopShortcutRecording(gesture);
        return true;
    }

    private void UpdateShortcutRecordingPrompt(string? error = null)
    {
        if (recordingShortcut is not { } target) return;
        var prompt = error is null ? T("请按组合键") : T("组合键无效");
        var hint = error ?? T("点击并按下组合键。录制时按 Delete 清除，按 Esc 取消。");
        target.Control.ShowRecordingPrompt(prompt, hint);
        PostSettings(new { type = "shortcut-recording", id = target.Id, prompt, hint });
    }

    private void StopShortcutRecording(string? gesture = null)
    {
        if (recordingShortcut is not { } target) return;
        recordingShortcut = null;
        library?.Desktop?.SetShortcutRecorder(null);
        if (gesture is not null) target.Control.Gesture = gesture;
        target.Control.ShowRecordingPrompt(null);
        PostSettings(new { type = "shortcut-recording", id = (string?)null });
        if (gesture is not null)
            PostSettings(new { type = "info", values = new Dictionary<string, string> { [target.Id] = gesture } });
    }

    private bool HandleNativeShortcutKey(KeyEventArgs e)
    {
        if (recordingShortcut is not { } target || !target.Control.IsKeyboardFocusWithin) return false;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = Keyboard.Modifiers;
        if (key == Key.Tab && modifiers is ModifierKeys.None or ModifierKeys.Shift) return false;
        e.Handled = true;
        if (e.IsRepeat || key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return true;
        var primary = key is >= Key.D0 and <= Key.D9 ? ((int)(key - Key.D0)).ToString(CultureInfo.InvariantCulture) : key.ToString();
        RecordShortcutKey(primary, modifiers);
        return true;
    }

    private void RecordShortcutKey(string key, ModifierKeys modifiers)
    {
        if (modifiers == ModifierKeys.None && key is "Escape" or "Delete" or "Backspace" or "Back")
        {
            StopShortcutRecording(key == "Escape" ? null : "");
            return;
        }
        if ((modifiers & ~(ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift)) != 0)
        {
            UpdateShortcutRecordingPrompt(T("修饰键仅支持 Ctrl、Alt、Shift，且不能重复。"));
            return;
        }
        var shortcut = ((modifiers & ModifierKeys.Control) != 0 ? "Ctrl+" : "")
            + ((modifiers & ModifierKeys.Alt) != 0 ? "Alt+" : "")
            + ((modifiers & ModifierKeys.Shift) != 0 ? "Shift+" : "") + key;
        try { StopShortcutRecording(ShortcutGesture.Parse(shortcut).Display); }
        catch (ArgumentException error) { UpdateShortcutRecordingPrompt(error.Message); }
    }
}

internal sealed class ShortcutSettingButton : Button
{
    private string gesture = "";
    private string? helpBeforeRecording;
    internal event Action? GestureChanged;

    internal ShortcutSettingButton() => UpdateContent();

    internal string Gesture
    {
        get => gesture;
        set
        {
            if (gesture == value) return;
            gesture = value;
            UpdateContent();
            GestureChanged?.Invoke();
        }
    }

    internal void ShowRecordingPrompt(string? prompt, string? hint = null)
    {
        if (prompt is null)
        {
            if (helpBeforeRecording is not null) AutomationProperties.SetHelpText(this, helpBeforeRecording);
            helpBeforeRecording = null;
            UpdateContent();
            return;
        }
        helpBeforeRecording ??= AutomationProperties.GetHelpText(this);
        Content = prompt;
        AutomationProperties.SetItemStatus(this, prompt);
        AutomationProperties.SetHelpText(this, hint ?? "");
    }

    private void UpdateContent()
    {
        Content = gesture.Length > 0 ? gesture : T("未设置快捷键");
        AutomationProperties.SetItemStatus(this, (string)Content);
    }
}
