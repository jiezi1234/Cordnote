using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Clothesline.App;

internal sealed partial class Dashboard
{
    private DashboardPage currentSection = DashboardPage.Sources;
    private readonly Border titleBar = new();

    private FrameworkElement CreateDesktop(ShelfController controller)
    {
        var desk = new Grid { Background = Brush("CanvasBrush"), ClipToBounds = true };
        desk.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        desk.RowDefinitions.Add(new RowDefinition());
        desk.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        Button HeaderAction(string name, string glyph, string? label, Action run, string style)
        {
            var button = Button(null, run, style);
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
            content.Children.Add(icon);
            if (label is not null)
            {
                var text = new TextBlock { Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                Localize(() => text.Text = T(label));
                content.Children.Add(text);
            }
            button.Content = content;
            Localize(() =>
            {
                button.ToolTip = T(name);
                System.Windows.Automation.AutomationProperties.SetName(button, (string)button.ToolTip);
            });
            button.Height = 29; button.MinHeight = 29; button.Margin = new Thickness(2, 0, 0, 0);
            button.Padding = new Thickness(label is null ? 9 : 12, 0, label is null ? 9 : 12, 0);
            return button;
        }
        var commands = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        pauseCollection.Height = pauseCollection.MinHeight = 29;
        pauseCollection.Padding = new Thickness(8, 0, 8, 0);
        pauseCollection.Margin = new Thickness(0);
        commands.Children.Add(pauseCollection);
        commands.Children.Add(HeaderAction("显示 / 收起", "\uE890", null, controller.Toggle, "QuietButton"));
        commands.Children.Add(HeaderAction("导入图片或录像…", "\uE710", "导入", Import, "PrimaryButton"));
        commands.Children.Add(new Border { Background = Brush("LineBrush"), Width = 1, Height = 16, Margin = new Thickness(8, 0, 4, 0) });
        commands.Children.Add(HeaderAction("收起控制面板", "\uE921", null, Hide, "QuietButton"));
        commands.Children.Add(HeaderAction("关闭控制面板", "\uE8BB", null, Hide, "QuietButton"));
        var header = new DockPanel();
        DockPanel.SetDock(commands, Dock.Right);
        header.Children.Add(commands);
        header.Children.Add(new TextBlock
        {
            Text = "Cordnote", FontSize = 15, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, Foreground = Brush("TextBrush")
        });
        titleBar.Child = header; titleBar.Padding = new Thickness(16, 6, 12, 6);
        titleBar.Background = Brush("CanvasBrush"); titleBar.BorderBrush = Brush("LineBrush"); titleBar.BorderThickness = new Thickness(0, 0, 0, 1);
        titleBar.MouseLeftButtonDown += (_, _) => { try { DragMove(); } catch (InvalidOperationException) { } };
        Panel.SetZIndex(titleBar, 1);
        desk.Children.Add(titleBar);

        var body = new Grid { Margin = new Thickness(10, 6, 10, 6) };
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.35, GridUnitType.Star), MaxHeight = 430 });
        body.RowDefinitions.Add(new RowDefinition());
        body.ColumnDefinitions.Add(new ColumnDefinition());
        body.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumnSpan(nativeSettings, 2); body.Children.Add(nativeSettings);

        void AddLibrary(DashboardPage page, FrameworkElement panel, int column)
        {
            var surface = Card(titles[(int)page], panel);
            surface.Margin = new Thickness(column == 0 ? 2 : 5, 8, column == 0 ? 5 : 2, 6);
            sections.Add(page, surface);
            Grid.SetRow(surface, 1); Grid.SetColumn(surface, column); body.Children.Add(surface);
        }
        AddLibrary(DashboardPage.Shelf, ShelfListPanel(), 0);
        AddLibrary(DashboardPage.History, HistoryPanel(), 1);
        Grid.SetRow(body, 1); desk.Children.Add(body);
        Grid.SetRowSpan(settingsWeb, 3); desk.Children.Add(settingsWeb);

        var linkBrush = Brush("Ink2Brush");
        var underline = new TextDecoration
        {
            Location = TextDecorationLocation.Underline,
            Pen = new Pen(linkBrush, 1) { DashStyle = new DashStyle([2, 2], 0), DashCap = PenLineCap.Flat },
            PenThicknessUnit = TextDecorationUnit.Pixel,
            PenOffsetUnit = TextDecorationUnit.Pixel,
            PenOffset = 1
        };
        var github = new Hyperlink(new Run("GitHub"))
        {
            Foreground = linkBrush, TextDecorations = new TextDecorationCollection { underline },
            Focusable = true, Cursor = Cursors.Hand
        };
        var links = new TextBlock
        {
            FontSize = 12.5, Foreground = linkBrush, TextWrapping = TextWrapping.NoWrap,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        };
        links.Inlines.Add(new Run("Find me on "));
        links.Inlines.Add(github);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        settingsStatus.Margin = new Thickness(10, 0, 12, 0);
        settingsStatus.VerticalAlignment = VerticalAlignment.Center;
        settingsStatus.FontSize = 12;
        actions.Children.Add(settingsStatus);
        actions.Children.Add(discard); actions.Children.Add(save);
        foreach (var button in new[] { discard, save })
        {
            button.MinHeight = 28; button.Margin = new Thickness(0, 0, 3, 0);
            button.Padding = new Thickness(8, 2, 8, 2);
        }
        status.VerticalAlignment = VerticalAlignment.Center;
        status.Margin = new Thickness(10, 0, 12, 0);
        status.FontSize = 12; status.Foreground = Brush("MutedBrush"); status.TextTrimming = TextTrimming.CharacterEllipsis;
        var footer = new DockPanel(); DockPanel.SetDock(links, Dock.Left); DockPanel.SetDock(actions, Dock.Right);
        footer.Children.Add(links); footer.Children.Add(actions); footer.Children.Add(status);
        saveBar.Child = footer; saveBar.Background = Brush("SurfaceBrush"); saveBar.BorderBrush = Brush("LineBrush");
        saveBar.BorderThickness = new Thickness(0, 1, 0, 0); saveBar.Padding = new Thickness(8, 5, 7, 5);
        Panel.SetZIndex(saveBar, 1);
        Grid.SetRow(saveBar, 2); desk.Children.Add(saveBar);
        titleBar.SizeChanged += (_, e) => { if (e.HeightChanged) SendDashboardChrome(); };
        saveBar.SizeChanged += (_, e) => { if (e.HeightChanged) SendDashboardChrome(); };
        var footerTint = DemoAssets.Brush("#80F2F4F2");
        settingsWeb.IsVisibleChanged += (_, _) =>
        {
            bool useWebBackdrop = settingsWeb.Visibility == Visibility.Visible && !SystemParameters.HighContrast;
            titleBar.Background = useWebBackdrop ? Brushes.Transparent : Brush("CanvasBrush");
            saveBar.Background = useWebBackdrop ? footerTint : Brush("SurfaceBrush");
            titleBar.BorderBrush = saveBar.BorderBrush = useWebBackdrop ? Brushes.Transparent : Brush("LineBrush");
        };

        githubCard = CreateGithubCard(links, github, desk);
        var panelOpen = false;
        void UpdateGithubCardVisibility()
        {
            var show = IsVisible && WindowState != WindowState.Minimized;
            if (show == panelOpen) return;
            panelOpen = show;
            if (show) githubCard?.Card.RefreshContributions();
            else CloseGithubCard();
        }
        IsVisibleChanged += (_, _) => UpdateGithubCardVisibility();
        StateChanged += (_, _) => UpdateGithubCardVisibility();
        Closed += (_, _) => { CloseGithubCard(); githubCard?.Card.Dispose(); };
        Loaded += async (_, _) => await StartSettingsWeb();
        Closed += (_, _) => { webClosed = true; mediaClosing.Cancel(); settingsWeb.Dispose(); mediaClosing.Dispose(); };
        return desk;
    }

    private sealed class HoverCardSlot
    {
        internal HoverCardSlot(TextBlock text, Hyperlink link, GreatUIHoverCard card, Canvas overlay)
        {
            Text = text; Link = link; Card = card; Overlay = overlay;
        }
        internal TextBlock Text { get; }
        internal Hyperlink Link { get; }
        internal Rect LinkBounds
        {
            get
            {
                var first = Link.ContentStart.GetCharacterRect(LogicalDirection.Forward);
                // The link ends the non-wrapping line, whose rendered width includes the final glyph.
                return first.IsEmpty || first.X >= Text.ActualWidth
                    ? Rect.Empty
                    : new Rect(first.X, first.Y, Text.ActualWidth - first.X, first.Height);
            }
        }
        internal GreatUIHoverCard Card { get; }
        internal Canvas Overlay { get; }
        internal DispatcherTimer? Timer { get; set; }
        internal long OutsideSince { get; set; }
    }
    private HoverCardSlot? githubCard;
    private HoverCardSlot CreateGithubCard(TextBlock text, Hyperlink link, Grid root)
    {
        var overlay = new Canvas { Visibility = Visibility.Visible, IsHitTestVisible = false };
        Panel.SetZIndex(overlay, 10);
        Grid.SetRowSpan(overlay, Math.Max(1, root.RowDefinitions.Count)); root.Children.Add(overlay);
        var card = new GreatUIHoverCard { IsHitTestVisible = false };
        var slot = new HoverCardSlot(text, link, card, overlay);
        card.ProfileRequested += OpenGithubProfile;
        card.CardBoundsChanged += () => { if (overlay.IsHitTestVisible) ShowCard(slot); };
        overlay.Children.Add(card);
        Canvas.SetLeft(card, 0); Canvas.SetTop(card, 0);
        link.Click += (_, _) => ShowCard(slot);
        link.MouseEnter += (_, _) => { ShowCard(slot); UpdateCardPointer(slot, Mouse.GetPosition(text), slot.LinkBounds); };
        link.MouseMove += (_, e) => UpdateCardPointer(slot, e.GetPosition(text), slot.LinkBounds);
        slot.Timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        // WebView2 and other windows need not update WPF's cached mouse position.
        slot.Timer.Tick += (_, _) => { if (Native.GetCursorPos(out var cursor)) CheckCardHover(slot, new Point(cursor.X, cursor.Y), Environment.TickCount64); };
        return slot;
    }
    private void ShowCard(HoverCardSlot? slot)
    {
        if (!IsVisible || slot is null) return;
        var linkBounds = slot.LinkBounds;
        if (linkBounds.IsEmpty) return;
        var anchor = slot.Text.TranslatePoint(new Point(linkBounds.X + linkBounds.Width / 2, linkBounds.Top), slot.Overlay);
        var bounds = slot.Card.CardBounds;
        var overlayWidth = slot.Overlay.ActualWidth > 0 ? slot.Overlay.ActualWidth : ActualWidth;
        double left, top;
        if (bounds.Width > 0 && bounds.Height > 0)
        {
            // The page's symmetric padding gives the transformed card and shadow room inside the WebView.
            var targetWidth = bounds.Right + bounds.Left; var targetHeight = bounds.Bottom + bounds.Top;
            if (Math.Abs(slot.Card.Width - targetWidth) > .5) slot.Card.Width = targetWidth;
            if (Math.Abs(slot.Card.Height - targetHeight) > .5) slot.Card.Height = targetHeight;
            left = anchor.X - (bounds.Left + bounds.Width / 2);
            top = anchor.Y - 16 - (bounds.Top + bounds.Height);
            const double horizontalClearance = 28; // The card translates by up to 20 CSS pixels as it tilts.
            var minLeft = horizontalClearance - bounds.Left;
            var maxLeft = overlayWidth - horizontalClearance - bounds.Right;
            left = maxLeft >= minLeft ? Math.Clamp(left, minLeft, maxLeft) : minLeft;
            top = Math.Max(8 - bounds.Top, top);
        }
        else
        {
            left = Math.Max(8, anchor.X - slot.Card.Width / 2);
            top = Math.Max(8, anchor.Y - slot.Card.Height - 16);
        }
        Canvas.SetLeft(slot.Card, left);
        Canvas.SetTop(slot.Card, top);
        slot.Overlay.IsHitTestVisible = true;
        slot.Card.IsHitTestVisible = true;
        slot.Card.SetOpen(true);
        slot.OutsideSince = 0;
        // Closing the dashboard or opening the profile stops polling. Every new
        // hover must restart it, including after the dashboard is revealed again.
        slot.Timer?.Start();
    }
    private void CheckCardHover(HoverCardSlot? slot, Point screenPosition, long now)
    {
        if (slot is null) return;
        if (!IsVisible) { HideCard(slot); return; }
        if (!slot.Overlay.IsHitTestVisible) return;
        var overLink = slot.LinkBounds;
        var overCard = slot.Card.CardBounds;
        if (overCard.IsEmpty || overCard.Width <= 0 || overCard.Height <= 0)
            overCard = new Rect(0, 0, slot.Card.ActualWidth, slot.Card.ActualHeight);
        var linkPosition = slot.Text.PointFromScreen(screenPosition);
        if (overLink.Contains(linkPosition)) { UpdateCardPointer(slot, linkPosition, overLink); slot.OutsideSince = 0; return; }
        if (overCard.Contains(slot.Card.PointFromScreen(screenPosition))) { slot.OutsideSince = 0; return; }
        if (slot.OutsideSince == 0) { slot.OutsideSince = now; return; }
        if (now - slot.OutsideSince >= 220) HideCard(slot);
    }
    private static void UpdateCardPointer(HoverCardSlot slot, Point position, Rect linkBounds)
    {
        if (linkBounds.IsEmpty || linkBounds.Width <= 0 || linkBounds.Height <= 0) return;
        slot.Card.SetPointer(new Point(
            Math.Clamp(((position.X - linkBounds.X) / linkBounds.Width) * 2 - 1, -1, 1),
            Math.Clamp(((position.Y - linkBounds.Y) / linkBounds.Height) * 2 - 1, -1, 1)));
    }
    private void HideCard(HoverCardSlot? slot)
    {
        if (slot is null) return;
        slot.Timer?.Stop(); slot.OutsideSince = 0;
        slot.Card.SetPointer(new Point());
        slot.Overlay.IsHitTestVisible = false;
        slot.Card.IsHitTestVisible = false;
        slot.Card.SetOpen(false);
    }
    private void CloseGithubCard() => HideCard(githubCard);
    private void OpenGithubProfile()
    {
        CloseGithubCard();
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/jiezi1234") { UseShellExecute = true }); }
        catch (Exception ex) { SetStatus(ex.Message); }
    }


    internal FrameworkElement? ActiveDesktopContent => sections.GetValueOrDefault(currentSection);
    internal bool GithubCardOpen => githubCard?.Overlay.IsHitTestVisible == true;
    internal Task GithubCardReady => githubCard?.Card.Ready ?? Task.CompletedTask;
    internal string GithubCardState => githubCard?.Card.State ?? "none";
    internal Rect GithubCardBounds => githubCard?.Card.CardBounds ?? Rect.Empty;
    internal Point GithubCardPosition => githubCard is null ? default : new Point(Canvas.GetLeft(githubCard.Card), Canvas.GetTop(githubCard.Card));
    internal Rect GithubLinkBounds => githubCard?.LinkBounds ?? Rect.Empty;
    internal void CloseGithubCardForDiagnostics() => CloseGithubCard();
    internal void PauseGithubHoverForDiagnostics() => githubCard?.Timer?.Stop();
    internal bool GithubHoverTracking => githubCard?.Timer?.IsEnabled == true;
    internal void CheckGithubHoverForDiagnostics(Point screenPosition, long now) => CheckCardHover(githubCard, screenPosition, now);
    internal void UpdateGithubPointerForDiagnostics(Point position)
    {
        if (githubCard is { } slot) UpdateCardPointer(slot, position, slot.LinkBounds);
    }
    internal Task<string> GithubCardTransformForDiagnostics() => githubCard?.Card.CardTransformAsync() ?? Task.FromResult("");
    internal Task<bool> GithubCardFitsViewportForDiagnostics() => githubCard?.Card.CardFitsViewportAsync() ?? Task.FromResult(false);
    internal Task<bool> CaptureGithubCardForDiagnostics(string path) => githubCard?.Card.CaptureAsync(path) ?? Task.FromResult(false);
    internal Point GithubCardScreenCenter => githubCard is null ? default : githubCard.Card.PointToScreen(new Point(githubCard.Card.CardBounds.Left + githubCard.Card.CardBounds.Width / 2, githubCard.Card.CardBounds.Top + githubCard.Card.CardBounds.Height / 2));
}
