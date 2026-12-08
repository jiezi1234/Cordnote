using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Clothesline.Storage;

namespace Clothesline.App;

internal sealed partial class Dashboard
{
    private System.Threading.Tasks.Task CopySelectedShelf() => SelectedShelfEntry is { } entry ? CopyEntry(entry) : System.Threading.Tasks.Task.CompletedTask;
    private async System.Threading.Tasks.Task CopyEntry(LibraryEntry entry)
    {
        using var lease = library?.AcquireLease(entry.Path);
        try { var data = await ShellTransfer.CopyDataAsync(entry.Path); await ShellTransfer.WriteClipboardAsync(data); SetStatus(T("已复制：") + entry.Title); }
        catch (Exception ex) { SetStatus(ex.Message); }
    }
    private LibraryEntry? SelectedShelfEntry => shelfList.SelectedItem as LibraryEntry;
    private HistoryRow? SelectedHistoryRow => history.SelectedItem as HistoryRow ?? historyText.SelectedItem as HistoryRow;
    private sealed record HistoryRow(LibraryEntry Entry)
    {
        public string Label => $"{(Entry.Missing ? T("文件失效") : Entry.Source == LibraryStore.OriginalSource ? T("编辑原版快照") : Entry.Ownership == Ownership.Managed ? T("应用保存") : T("外部引用"))}\n{(Entry.ArchivedAt is long time ? DateTimeOffset.FromUnixTimeMilliseconds(time).LocalDateTime.ToString("yyyy-MM-dd HH:mm") : "")}  {Entry.Error}";
    }
    private void Selected(Action<LibraryEntry> action)
    { if (SelectedHistoryRow is { } row) { try { action(row.Entry); } catch (Exception ex) { SetStatus(ex.Message); } } else SetStatus(T("请先选择一条历史记录。")); }
    private void Preview(LibraryEntry entry)
    {
        library?.OpenWorkspace(entry.Id, false);
    }
    private void UpdateHistory()
    {
        var archived = library?.Store.Entries(EntryState.History).ToArray() ?? [];
        var entries = library?.Store.Entries(EntryState.Shelf).ToArray() ?? [];
        if (!webConnected) UpdateNativeMedia(entries, archived);
        SetDashboardMedia(entries, archived);
        UpdateCollectionState(); UpdateCapacity(); SendSettingInfo();
    }

    private void UpdateNativeMedia(LibraryEntry[] entries, LibraryEntry[] archived)
    {
        var id = SelectedHistoryRow?.Entry.Id;
        var query = historySearch.Text.Trim();
        var rows = archived.Where(e => query.Length == 0 || e.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase) || e.Path.Contains(query, StringComparison.CurrentCultureIgnoreCase)).Select(e => new HistoryRow(e)).ToArray();
        var imageRows = rows.Where(row => !Clothesline.Core.MediaFiles.IsText(row.Entry.Path)).ToArray();
        var textRows = rows.Where(row => Clothesline.Core.MediaFiles.IsText(row.Entry.Path)).ToArray();
        history.ItemsSource = imageRows; historyText.ItemsSource = textRows;
        var restoredHistory = rows.FirstOrDefault(row => row.Entry.Id == id) ?? imageRows.FirstOrDefault() ?? textRows.FirstOrDefault();
        history.SelectedItem = restoredHistory is not null && !Clothesline.Core.MediaFiles.IsText(restoredHistory.Entry.Path) ? restoredHistory : null;
        historyText.SelectedItem = restoredHistory is not null && Clothesline.Core.MediaFiles.IsText(restoredHistory.Entry.Path) ? restoredHistory : null;
        var shelfId = SelectedShelfEntry?.Id;
        if (!(shelfList.ItemsSource is LibraryEntry[] oldEntries && oldEntries.SequenceEqual(entries)))
        {
            shelfList.ItemsSource = entries;
            shelfList.SelectedItem = entries.FirstOrDefault(entry => entry.Id == shelfId) ?? entries.FirstOrDefault();
        }
        shelfEmpty.Visibility = entries.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        historyEmpty.Visibility = rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
    private int DraftCardSize => cardSizePercents[Math.Max(0, cardSize.SelectedIndex)];
    private int DraftCapacityLimit => capacity.SelectedValue is int value ? value : 0;

    private void UpdateCapacity(int? suggestedLimit = null)
    {
        var minimum = LibrarySettings.MinimumShelfCapacity;
        var maximum = Math.Max(minimum, library?.ShelfCapacityMaximum(DraftCardSize) ?? minimum);
        var limit = suggestedLimit ?? DraftCapacityLimit;
        CapacityOption[] options = [
            new(0, T("自动（{0}）", maximum)),
            .. Enumerable.Range(1, maximum / 2).Select(index => new CapacityOption(index * 2, T("{0} 项", index * 2))),
            // Keep the saved preference available when the current display has less room.
            .. (limit > maximum ? new[] { new CapacityOption(limit, $"{limit} → {maximum}") } : [])
        ];
        var choicesChanged = !capacityOptions.SequenceEqual(options);
        if (choicesChanged || DraftCapacityLimit != limit)
        {
            var wasFillingSettings = fillingSettings;
            fillingSettings = true;
            try
            {
                if (choicesChanged) capacity.ItemsSource = capacityOptions = options;
                capacity.SelectedValue = limit;
            }
            finally { fillingSettings = wasFillingSettings; }
        }
        capacity.ToolTip = T("当前屏幕可选 {0}–{1} 项。", minimum, maximum);
        System.Windows.Automation.AutomationProperties.SetHelpText(capacity, (string)capacity.ToolTip);
    }
    private void FillSettings()
    {
        if (library is null) return; StopShortcutRecording(); fillingSettings = true; var settings = library.Settings; screenshot.Text = settings.ScreenshotFolder; videoFolder.Text = settings.VideoFolder;
        for (var i = 0; i < 3; i++) extras[i].Text = i < settings.ExtraFolders.Length ? settings.ExtraFolders[i] : "";
        clipboard.IsChecked = settings.ClipboardEnabled; popup.IsChecked = settings.ShowNew; full.IsChecked = settings.SuppressFullscreen; motion.IsChecked = settings.ReduceMotion;
        retention.SelectedIndex = Array.IndexOf(new[] { 0, 7, 30 }, settings.RetentionDays);
        storage.SelectedIndex = settings.MaxManagedBytes >= 2L * 1024 * 1024 * 1024 ? 2 : settings.MaxManagedBytes >= 1024L * 1024 * 1024 ? 1 : 0;
        cardSize.SelectedIndex = Array.IndexOf(cardSizePercents, settings.CardSizePercent); sound.IsChecked = settings.CaptureSound;
        UpdateCapacity(settings.ShelfCapacityLimit);
        protection.SelectedIndex = Array.IndexOf(protectionDurations, settings.RevealProtectionSeconds);
        language.SelectedValue = settings.Language;
        shortcutEnabled.IsChecked = settings.ShowShortcut.Length > 0 || settings.HideShortcut.Length > 0 || settings.ClearShortcut.Length > 0;
        showShortcut.Gesture = shortcutEnabled.IsChecked == true ? settings.ShowShortcut : LibrarySettings.DefaultShowShortcut;
        hideShortcut.Gesture = shortcutEnabled.IsChecked == true ? settings.HideShortcut : LibrarySettings.DefaultHideShortcut;
        clearShortcut.Gesture = shortcutEnabled.IsChecked == true ? settings.ClearShortcut : LibrarySettings.DefaultClearShortcut;
        showShortcut.IsEnabled = hideShortcut.IsEnabled = clearShortcut.IsEnabled = shortcutEnabled.IsChecked == true;
        login.IsChecked = library.Desktop?.LoginEnabled ?? settings.RunAtLogin; UpdateShortcutHint();
        fillingSettings = false; savedFingerprint = DraftFingerprint(); UpdateDraftState(); SendSettingsDraft(); SendSettingInfo();
    }
    private void UpdateShortcutHint() => interactionHint.Text = library?.Desktop?.ShortcutStatus ?? (library is null ? T("诊断模式")
        : T("显示 {0}，收回 {1}，取下或挂回 {2}", library.Settings.ShowShortcut, library.Settings.HideShortcut, library.Settings.ClearShortcut));
    private void SaveSettings()
    {
        if (library is null) return;
        library.ApplySettings(library.Settings with { ScreenshotFolder = screenshot.Text.Trim(), VideoFolder = videoFolder.Text.Trim(), ExtraFolders = extras.Select(e => e.Text.Trim()).Where(p => p.Length > 0).ToArray(), ClipboardEnabled = clipboard.IsChecked == true, Paused = library.Settings.Paused, ShowNew = popup.IsChecked == true, SuppressFullscreen = full.IsChecked == true, ReduceMotion = motion.IsChecked == true,
            ShelfCapacityLimit = DraftCapacityLimit, RetentionDays = new[] { 0, 7, 30 }[Math.Max(0, retention.SelectedIndex)], MaxManagedBytes = new[] { 512L, 1024L, 2048L }[Math.Max(0, storage.SelectedIndex)] * 1024 * 1024,
            ShowShortcut = shortcutEnabled.IsChecked == true ? showShortcut.Gesture : "", HideShortcut = shortcutEnabled.IsChecked == true ? hideShortcut.Gesture : "", RunAtLogin = login.IsChecked == true,
            ClearShortcut = shortcutEnabled.IsChecked == true ? clearShortcut.Gesture : "",
            CardSizePercent = DraftCardSize, RevealProtectionSeconds = protection.SelectedIndex >= 0 ? protectionDurations[protection.SelectedIndex] : Clothesline.Core.RevealGate.DefaultProtectionSeconds,
            CaptureSound = sound.IsChecked == true, Language = language.SelectedValue as string ?? "zh-CN" });
        FillSettings();
        settingsStatus.Foreground = Brush("MutedBrush");
        settingsStatus.Text = T("已保存");
    }
    private async void Import()
    {
        if (library is null) return; var dialog = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Filter = T("图片与 MP4 录像|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif;*.webp;*.heic;*.heif;*.mp4|图片|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif;*.webp;*.heic;*.heif|MP4 录像|*.mp4") };
        if (dialog.ShowDialog(this) == true) await library.ImportFiles(dialog.FileNames);
    }
    private string DraftFingerprint() => System.Text.Json.JsonSerializer.Serialize(new
    {
        screenshot.Text, Video = videoFolder.Text, Extras = extras.Select(e => e.Text).ToArray(),
        Clipboard = clipboard.IsChecked, Popup = popup.IsChecked, Full = full.IsChecked, Motion = motion.IsChecked,
        Retention = retention.SelectedIndex, Storage = storage.SelectedIndex, Capacity = DraftCapacityLimit,
        ShortcutEnabled = shortcutEnabled.IsChecked, Show = showShortcut.Gesture, Hide = hideShortcut.Gesture, Clear = clearShortcut.Gesture, Login = login.IsChecked,
        Size = cardSize.SelectedIndex, Protection = protection.SelectedIndex, Sound = sound.IsChecked, Language = language.SelectedValue
    });
    private void AttachDraftTracking()
    {
        foreach (var text in new[] { screenshot, videoFolder }.Concat(extras)) text.TextChanged += (_, _) => UpdateDraftState();
        showShortcut.GestureChanged += UpdateDraftState;
        hideShortcut.GestureChanged += UpdateDraftState;
        clearShortcut.GestureChanged += UpdateDraftState;
        foreach (var check in new[] { clipboard, popup, full, motion, shortcutEnabled, login, sound }) { check.Checked += (_, _) => UpdateDraftState(); check.Unchecked += (_, _) => UpdateDraftState(); }
        foreach (var choice in new[] { retention, storage, protection, language }) choice.SelectionChanged += (_, _) => UpdateDraftState();
        capacity.SelectionChanged += (_, _) => UpdateCapacityDraft();
        cardSize.SelectionChanged += (_, _) => UpdateCapacityDraft();
    }
    private void UpdateCapacityDraft()
    {
        if (fillingSettings) return;
        UpdateCapacity();
        UpdateDraftState();
        SendSettingInfo();
    }
    private void UpdateDraftState()
    {
        if (fillingSettings) return;
        var dirty = library is not null && HasUnsavedChanges;
        settingsStatus.Foreground = Brush("AccentBrush");
        settingsStatus.Text = dirty ? T("有未保存的更改") : "";
        save.IsEnabled = discard.IsEnabled = dirty;
    }
    private void UpdateCollectionState()
    {
        var paused = library?.Settings.Paused == true;
        pauseCollection.Content = new TextBlock
        {
            Text = paused ? "\uE768" : "\uE769",
            FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"),
            FontSize = 13
        };
        pauseCollection.IsEnabled = library is not null;
        pauseCollection.ToolTip = paused ? T("恢复收集") : T("暂停收集");
        System.Windows.Automation.AutomationProperties.SetName(pauseCollection, paused ? T("恢复收集") : T("暂停收集"));
    }
    public void SetStatus(string text)
    {
        if (text == T("设置已保存，开始监听新增图片与录像；首次选择目录不会导入旧文件。")) text = "";
        if (library is not null && library.Settings.Language != Clothesline.Core.UiText.Language)
            text = string.Join(" · ", new[] { text, T("语言设置已保存，重启应用后生效。") }.Where(part => part.Length > 0));
        status.Text = text;
        status.ToolTip = status.Text;
    }
}
