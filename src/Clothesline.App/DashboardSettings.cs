using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Clothesline.Core;

namespace Clothesline.App;

internal sealed partial class Dashboard
{
    // Both the coss form and the offline native fallback edit the same draft controls.
    private sealed record Setting(string Id, Func<string> GetLabel, FrameworkElement Control, string HelpKey = "", bool Folder = false)
    {
        public string Label => GetLabel();
        public string Help => T(HelpKey);
        public string Kind => Control switch { CheckBox => "switch", ComboBox => "choice", TextBox => Folder ? "folder" : "text", ShortcutSettingButton => "shortcut", System.Windows.Controls.Button => "button", _ => "info" };
        public object? Value => Control switch { CheckBox c => c.IsChecked == true, ComboBox c when Id == "capacity" => c.SelectedValue ?? 0, ComboBox c => c.SelectedIndex, TextBox t => t.Text, TextBlock t => t.Text, ShortcutSettingButton b => b.Gesture, _ => null };
        public string[]? Choices => Control is ComboBox combo && Id != "capacity" ? combo.Items.Cast<object>().Select(item => item is UiText.Locale locale ? locale.Name : item.ToString()!).ToArray() : null;
    }
    private sealed record CapacityOption(int Value, string Label);
    private sealed record SettingGroup(string Id, string Title, Setting[] Fields);
    private CapacityOption[] capacityOptions = [];
    private readonly SettingGroup[] settingsGroups;
    private readonly Dictionary<string, Setting> settingsById;
    private readonly Viewbox nativeSettings = new() { StretchDirection = StretchDirection.DownOnly };
    private Popup? imageFormatsPopup;

    private SettingGroup[] CreateSettingGroups()
    {
        Setting Field(string id, string label, FrameworkElement control, string help = "", bool folder = false)
            => new(id, () => T(label), control, help, folder);
        shortcutEnabled.Checked += (_, _) => showShortcut.IsEnabled = hideShortcut.IsEnabled = clearShortcut.IsEnabled = true;
        shortcutEnabled.Unchecked += (_, _) => { StopShortcutRecording(); showShortcut.IsEnabled = hideShortcut.IsEnabled = clearShortcut.IsEnabled = false; };
        foreach (var (id, control) in new[] { ("showShortcut", showShortcut), ("hideShortcut", hideShortcut), ("clearShortcut", clearShortcut) })
        {
            control.Click += (_, _) => StartShortcutRecording(id, control);
            control.LostKeyboardFocus += (_, _) => { if (recordingShortcut?.Control == control) StopShortcutRecording(); };
        }
        var retry = Button("重试当前注册", () => { library?.Desktop?.RetryShortcut(); UpdateShortcutHint(); SendSettingInfo(); });
        var formats = Button("图片格式支持", ShowNativeImageFormats);
        return [
            new("sources", "来源与设置", [
                Field("screenshot", "截图目录", screenshot, "首次选择只监听新增文件；已有文件可手动导入。", true),
                Field("video", "录像目录", videoFolder, "支持 H.264 视频与 AAC 音频或无音轨，最高 4K、单文件 2 GiB。首次选择不导入旧录像；留空关闭。", true),
                .. extras.Select((box, i) => new Setting("extra" + i, () => T("额外目录 {0}", i + 1), box,
                    i == 2 ? "额外目录：最多 3 个，不包含子目录" : "", true))]),
            new("collection", "收集行为", [
                Field("clipboard", "收集剪贴板图片和文字（默认开启）", clipboard),
                Field("popup", "新项目加入时短暂展开", popup), Field("full", "全屏时自动收起", full),
                Field("retention", "历史期限", retention, "取下或超出容量会进入历史。到期时外部原文件保留；应用保存的内容仅尝试移入回收站，失败保留记录。"),
                Field("storage", "自管内容上限", storage),
                Field("capacity", "晾衣绳容量", capacity, "自动随屏幕和卡片大小变化。手动容量按偶数选择，图片与录像、文字各用一半，超出的同类最旧项目会移入历史。")]),
            new("shortcuts", "快捷键与启动", [
                Field("shortcutEnabled", "启用全局快捷键", shortcutEnabled),
                Field("showShortcut", "显示快捷键", showShortcut, "点击并按下组合键。录制时按 Delete 清除，按 Esc 取消。"),
                Field("hideShortcut", "收回快捷键", hideShortcut, "组合至少包含 Ctrl 或 Alt，可增加 Shift；支持字母、数字、Up/Down（↑/↓）和 F1–F24（不含 F12）。关闭后仍可使用顶部悬停或托盘。"),
                Field("clearShortcut", "全部取下或挂回快捷键", clearShortcut, "取下晾衣绳上的图片、文字和录像。再次按下会挂回刚取下的一批。"),
                Field("shortcutStatus", "全局快捷键", interactionHint), Field("retry", "重试当前注册", retry),
                Field("login", "登录 Windows 时启动到托盘（默认关闭）", login, "登录时启动到托盘，不弹出控制面板。移动便携版目录后，请从新位置打开应用并重新保存设置以更新启动路径。Windows 的启动应用设置可能另外禁用此项。")]),
            new("appearance", "外观与语言", [
                Field("cardSize", "卡片大小", cardSize, "大小立即生效；每类名额随屏幕和卡片大小调整，超额的同类最旧项目进入历史。"),
                Field("protection", "展开保护期", protection, "给鼠标移入晾衣绳预留时间；保存后立即生效，已展开时重新计时。"),
                Field("motion", "减少动画", motion, "关闭卡片入场、摆动、取下及绳线淡入；Windows 关闭动画时也会自动停用。鼠标进入卡片时立即停稳。"),
                Field("sound", "自动收集新项目时播放提示音（默认关闭）", sound, "连续收集最多每 2 秒播放一次；暂停或当前屏幕全屏时静音。提示音遵循 Windows 声音方案和音量设置。"),
                Field("language", "界面语言", language),
                Field("imageFormats", "图片格式支持", formats)])
        ];
    }

    private void ShowNativeImageFormats()
    {
        if (imageFormatsPopup is null)
        {
            imageFormatsPopup = new Popup
            {
                PlacementTarget = settingsById["imageFormats"].Control,
                Placement = PlacementMode.Top,
                VerticalOffset = -6,
                StaysOpen = false,
                Child = new Border
                {
                    Background = Brush("SurfaceBrush"),
                    BorderBrush = Brush("LineStrongBrush"),
                    BorderThickness = new Thickness(1),
                    Child = new ScrollViewer { Width = 380, Height = 330, Content = new ImageFormatPanel() }
                }
            };
            IsVisibleChanged += (_, _) => { if (!IsVisible) imageFormatsPopup.IsOpen = false; };
        }
        imageFormatsPopup.IsOpen = true;
    }

    private void BuildNativeSettings()
    {
        var columns = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Width = 1110 };
        nativeSettings.Child = columns;
        foreach (var group in settingsGroups)
        {
            var fields = Stack();
            foreach (var field in group.Fields)
            {
                if (field.Control is ShortcutSettingButton shortcut)
                {
                    shortcut.SetResourceReference(StyleProperty, typeof(Button));
                    Localize(() => shortcut.ShowRecordingPrompt(null));
                }
                var row = field.Control is CheckBox || field.Kind == "button" ? field.Control :
                    Field(field.GetLabel, field.Folder ? FolderRow((TextBox)field.Control) : field.Control);
                fields.Children.Add(row);
                Localize(() =>
                {
                    AutomationProperties.SetName(field.Control, field.Label);
                    if (field.Control is CheckBox box) box.Content = field.Label;
                    if (field.HelpKey.Length == 0) return;
                    row.ToolTip = field.Help;
                    AutomationProperties.SetHelpText(field.Control, field.Help);
                });
            }
            var card = Card(group.Title, fields);
            columns.Children.Add(card);
        }
    }
}
