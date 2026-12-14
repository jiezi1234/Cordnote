using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Clothesline.Core;
using Clothesline.Storage;
using Microsoft.Web.WebView2.Core;
using Forms = System.Windows.Forms;

namespace Clothesline.App;

internal static class DashboardDiagnostics
{
    internal static int Run(Application app, string directory)
    {
        directory = Path.GetFullPath(directory); Directory.CreateDirectory(directory);
        var checks = new List<object>(); var passed = true;
        void Check(string name, bool ok) { checks.Add(new { name, passed = ok }); passed &= ok; }
        app.Dispatcher.BeginInvoke((Action)(async () =>
        {
            Dashboard? dashboard = null; var initialLanguage = UiText.Language;
            try
            {
                using var shelf = new ShelfController();
                using var runtime = new LibraryRuntime(shelf, Path.Combine(directory, "library-" + Guid.NewGuid().ToString("N")));
                runtime.ApplySettings(runtime.Settings with { Capacity = 25, ClipboardEnabled = false }, false);
                dashboard = new Dashboard(shelf, false, runtime) { Exiting = true };
                using var trayMenu = Program.CreateTrayMenu(shelf, runtime, dashboard, () => { });
                Check("tray-menu-order-and-separators", trayMenu.Items.Cast<Forms.ToolStripItem>()
                    .Select(item => item is Forms.ToolStripSeparator ? null : item.Text)
                    .SequenceEqual([T("显示/收起晾衣绳"), T("暂停/恢复收集"), T("打开控制面板"), null,
                        T("本地历史"), T("来源目录"), T("收集设置"), T("快捷键与启动"), T("外观设置"), null, T("退出")]));
                void ClickTray(string label) => trayMenu.Items.OfType<Forms.ToolStripMenuItem>().Single(item => item.Text == T(label)).PerformClick();
                var githubWeb = UiAccessibility.Descendants((DependencyObject)dashboard.Content).OfType<GreatUIHoverCard>().Single();
                var contributionRequests = 0;
                githubWeb.CoreWebView2InitializationCompleted += (_, e) =>
                {
                    if (!e.IsSuccess) return;
                    var core = githubWeb.CoreWebView2;
                    core.AddWebResourceRequestedFilter("https://github-contributions-api.jogruber.de/v4/*", CoreWebView2WebResourceContext.All,
                        CoreWebView2WebResourceRequestSourceKinds.All);
                    core.WebResourceRequested += (_, request) =>
                    {
                        var responseNumber = ++contributionRequests;
                        var json = JsonSerializer.SerializeToUtf8Bytes(new
                        {
                            contributions = new[] { new { date = DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), count = responseNumber * 11, level = 1 } }
                        });
                        request.Response = core.Environment.CreateWebResourceResponse(new MemoryStream(json, false),
                            responseNumber == 3 ? 503 : 200, responseNumber == 3 ? "Service Unavailable" : "OK",
                            "Content-Type: application/json\r\nAccess-Control-Allow-Origin: *");
                    };
                };
                dashboard.Show(); dashboard.UpdateLayout();
                async Task<bool> GithubShowsContributions(int total)
                {
                    var value = JsonSerializer.Serialize($"{total} contributions in");
                    var tooltip = JsonSerializer.Serialize($"{total} contributions");
                    var expression = $$"""
                        document.querySelector('.cordnote-card')?.textContent.includes({{value}}) === true
                          && [...document.querySelectorAll('.cordnote-card [class~="group/cell"] span')]
                            .some(span => span.textContent === {{tooltip}})
                        """;
                    for (var i = 0; i < 40; i++)
                    {
                        if (await githubWeb.CoreWebView2.ExecuteScriptAsync(expression) == "true") return true;
                        await Task.Delay(50);
                    }
                    return false;
                }
                TControl Named<TControl>(string name) where TControl : FrameworkElement { dashboard.UpdateLayout(); return UiAccessibility.Descendants(dashboard).OfType<TControl>().Single(c => AutomationProperties.GetName(c) == T(name)); }
                Button Action(string title)
                {
                    dashboard.UpdateLayout();
                    bool Matches(Button b) => b.IsVisible && (b.Content as string == T(title) || AutomationProperties.GetName(b) == T(title));
                    var local = dashboard.ActiveDesktopContent is { } active ? UiAccessibility.Descendants(active).OfType<Button>().Where(Matches).ToArray() : [];
                    return local.Length == 1 ? local[0] : UiAccessibility.Descendants(dashboard).OfType<Button>().Single(Matches);
                }
                Rect Bounds(FrameworkElement element) { var content = (FrameworkElement)dashboard.Content; return element.TransformToAncestor(content).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight)); }
                void Click(string title) => Action(title).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check("shelf-has-accessible-empty-state", Named<ListBox>("晾衣绳列表").IsVisible && UiAccessibility.Descendants(dashboard).OfType<TextBlock>().Any(t => t.Text == T("暂时没有图片") && t.IsVisible));
                if (!await dashboard.SettingsReady.WaitAsync(TimeSpan.FromSeconds(15))) throw new InvalidOperationException("Settings WebView failed to initialize.");
                Task<string> Web(string js) => dashboard.InspectSettings(js);
                async Task<bool> WaitForWeb(string expression)
                {
                    var deadline = DateTime.UtcNow.AddSeconds(8);
                    do { if (await Web(expression) == "true") return true; await Task.Delay(75); } while (DateTime.UtcNow < deadline);
                    return false;
                }
                Task<bool> WebContentReservesFooterGap()
                {
                    var frame = (Grid)((Border)dashboard.Content).Child;
                    var header = frame.Children.OfType<Border>().Single(bar => Grid.GetRow(bar) == 0);
                    var footer = frame.Children.OfType<Border>().Single(bar => Grid.GetRow(bar) == 2);
                    return WaitForWeb(FormattableString.Invariant($$"""
                        (() => {
                          const content = document.querySelector('main');
                          const panel = content.getBoundingClientRect();
                          const cards = document.querySelector('.settings-sheet').getBoundingClientRect();
                          const style = getComputedStyle(content);
                          const gap = parseFloat(style.rowGap) * Number(style.zoom);
                          const footerTop = innerHeight - {{footer.ActualHeight}};
                          return Math.abs(innerHeight - {{frame.ActualHeight}}) <= 1
                            && Math.abs(panel.top - {{header.ActualHeight}}) <= 1
                            && Math.abs(panel.bottom - footerTop) <= 1
                            && gap >= 8 && Math.abs(footerTop - cards.bottom - gap) <= 1;
                        })()
                        """));
                }
                Check("dashboard-backdrop-spans-window-and-cards-clear-footer", await WebContentReservesFooterGap());
                await Web("""
                    const forest = getComputedStyle(document.body, '::before').backgroundImage.match(/^url\("([^"]+)"\)$/);
                    window.dashboardForestProbe = new Image();
                    if (forest) window.dashboardForestProbe.src = forest[1];
                    """);
                Check("dashboard-forest-decodes-from-local-resource", await WaitForWeb("""
                    !matchMedia('(forced-colors: none) and (prefers-contrast: no-preference) and (prefers-reduced-transparency: no-preference)').matches
                      || (window.dashboardForestProbe.src === 'https://assets.cordnote.invalid/dashboard-forest.png'
                        && window.dashboardForestProbe.naturalWidth === 3360 && window.dashboardForestProbe.naturalHeight === 1186
                        && getComputedStyle(document.body, '::before').filter.includes('#golden-forest-leaves'))
                    """));
                async Task SetInput(string id, string value)
                {
                    await Web($"var input = document.getElementById('{id}'); Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, {JsonSerializer.Serialize(value)}); input.dispatchEvent(new Event('input', {{bubbles:true}}))");
                }
                async Task SetChoice(string id, int index)
                {
                    await Web($"var el = document.getElementById('{id}'); el.value = '{index}'; el.dispatchEvent(new Event('change', {{ bubbles: true }}))");
                    await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }
                Check("coss-settings-share-one-page", await Web("document.querySelectorAll('.settings-sheet section[data-slot=card]').length === 4 && document.querySelectorAll('[role=switch]').length === 7 && document.querySelectorAll('select').length === 6 && document.querySelectorAll('#sources input').length === 5 && !!document.querySelector('#history-search') && document.querySelectorAll('button.shortcut-recorder').length === 3") == "true");
                Check("clear-shortcut-shows-default-in-settings", await Web($"document.querySelector('#clearShortcut.shortcut-recorder')?.textContent.includes('{LibrarySettings.DefaultClearShortcut}')") == "true");
                Check("format-detection-is-in-settings-and-closed-by-default", await Web("!!document.querySelector('#appearance #imageFormats') && !document.querySelector('[data-image-format-popup]')") == "true"
                    && !UiAccessibility.Descendants(dashboard).OfType<TextBlock>().Any(text => text.IsVisible && AutomationProperties.GetName(text) == T("图片格式检测结果")));
                await Web("document.getElementById('imageFormats').click()");
                Check("opening-format-settings-checks-both-samples", await WaitForWeb("document.querySelectorAll('[data-format-result]').length === 2 && document.querySelector('[data-image-format-popup]').textContent.includes('WebP') && document.querySelector('[data-image-format-popup]').textContent.includes('HEIC')"));
                await Web("document.querySelector('[data-image-format-popup] button').click()");
                Check("closing-format-settings-keeps-dashboard-open", await WaitForWeb("!document.querySelector('[data-image-format-popup]')") && dashboard.IsVisible);
                await Task.Delay(400); // Allow the composition surface to present its first frame.
                Capture(dashboard, Path.Combine(directory, "dashboard-empty.png"));
                var files = DemoAssets.Create(Path.Combine(directory, "fixtures", Guid.NewGuid().ToString("N")));
                foreach (var item in files)
                {
                    var path = Path.Combine(Path.GetDirectoryName(item.Path)!, item.Title + ".png"); File.Copy(item.Path, path);
                    runtime.Store.Add(path, Ownership.External, "Fixture", Guid.NewGuid().ToString("N"), LibraryRuntime.Now, 25);
                }
                var notePath = Path.Combine(Path.GetDirectoryName(files[0].Path)!, "sample-note.txt"); File.WriteAllText(notePath, "A short dashboard note.");
                runtime.Store.Add(notePath, Ownership.External, "Fixture", Guid.NewGuid().ToString("N"), LibraryRuntime.Now + 1, 25);
                dashboard.ShowShelfList(); await Task.Delay(250); dashboard.UpdateLayout();
                const string shelfCaption = "[data-library=shelf] .caption";
                Check("shelf-displays-note-body", await WaitForWeb("document.querySelector('#shelf-stage .note-cover p')?.textContent === 'A short dashboard note.'"));
                Check("shelf-mixed-entries-and-copy", await WaitForWeb("document.querySelector('#shelf-stage .file-cover') && document.querySelector('[data-library=shelf] [data-action=copy]')?.disabled === false && document.querySelector('[data-library=shelf] .counter')?.textContent.endsWith('/ 4')"));
                Check("coverflow-renders-local-thumbnails", await WaitForWeb("[...document.querySelectorAll('#shelf-stage img')].filter(img => img.naturalWidth > 0 && img.src.startsWith('https://thumbnails.cordnote.invalid/')).length === 3"));
                Check("paper-line-centers-selection-and-tilts-neighbors", await Web("document.querySelector('#shelf-stage [data-active=true]')?.dataset.offset === '0' && [...document.querySelectorAll('#shelf-stage [data-active=false]')].some(el => Math.abs(new DOMMatrix(getComputedStyle(el).transform).m12) > .02)") == "true");
                var firstId = await Web($"document.querySelector('{shelfCaption}').dataset.selected");
                await Web("document.getElementById('shelf-stage').dispatchEvent(new KeyboardEvent('keydown', {key:'ArrowRight', bubbles:true}))");
                Check("coverflow-keyboard-updates-caption", await WaitForWeb($"document.querySelector('{shelfCaption}').dataset.selected !== {firstId}"));
                await Task.Delay(330);
                Check("shelf-image-uses-a-single-view-and-edit-command", await Web("""
                    (() => {
                      const toolbar = document.querySelector('[data-library=shelf] .media-actions');
                      const label = toolbar?.querySelector('[data-action=preview]')?.getAttribute('aria-label');
                      const image = !!document.querySelector('#shelf-stage [data-active=true] img');
                      return !!label && !toolbar.querySelector('[data-action=edit]') && /编辑|edit/.test(label) === image;
                    })()
                    """) == "true");
                Check("paper-line-navigation-stays-above-covers", await Web("""
                    (() => [...document.querySelectorAll('.rack-navigation button')].every(button => {
                      const r = button.getBoundingClientRect();
                      return button.contains(document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2));
                    }))()
                    """) == "true");
                await Web("document.querySelector('[data-library=shelf] .rack-navigation button:last-child').click()");
                await Task.Delay(330);
                Check("coverflow-navigation-follows-selection", await Web("document.querySelector('#shelf-stage [data-active=true]').dataset.cover === document.querySelector('[data-library=shelf] .caption').dataset.selected") == "true");
                var toggleBounds = Bounds(Action("显示 / 收起")); var importBounds = Bounds(Action("导入图片或录像…"));
                Check("header-actions-share-top-edge-and-height", Math.Abs(toggleBounds.Top - importBounds.Top) <= 1 && Math.Abs(toggleBounds.Height - importBounds.Height) <= 1);
                var githubText = UiAccessibility.Descendants(dashboard).OfType<TextBlock>()
                    .Single(text => text.Inlines.FirstInline is Run { Text: "Find me on " });
                var githubLink = githubText.Inlines.OfType<Hyperlink>().Single();
                var githubBounds = dashboard.GithubLinkBounds;
                var prefixBounds = githubText.ContentStart.GetCharacterRect(LogicalDirection.Forward);
                Check("github-footer-has-one-text-line-with-a-dashed-link", githubText.IsVisible && githubLink.Focusable
                    && githubLink.TextDecorations.Single() is { Location: TextDecorationLocation.Underline, Pen.DashStyle.Dashes.Count: 2 }
                    && githubBounds.Width > 0 && githubBounds.Left > prefixBounds.Left && Math.Abs(githubBounds.Top - prefixBounds.Top) <= 1
                    && Bounds(githubText).Bottom >= dashboard.ActualHeight - 18);
                Check("footer-removes-donation-action", !UiAccessibility.Descendants(dashboard).OfType<Button>()
                    .Any(button => (button.Content as string) == T("捐赠") || AutomationProperties.GetName(button) == T("捐赠")));
                githubLink.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
                dashboard.PauseGithubHoverForDiagnostics();
                await Task.Delay(150);
                Check("github-card-opens-on-hover", dashboard.GithubCardOpen);
                await Task.WhenAny(dashboard.GithubCardReady, Task.Delay(8000));
                Check("github-contributions-load-on-first-panel-open", await GithubShowsContributions(11) && contributionRequests == 1);
                await Task.Delay(1500);
                checks.Add(new { name = "github-card-state-before-capture", passed = true, state = dashboard.GithubCardState });
                checks.Add(new { name = "github-card-position", passed = true, bounds = dashboard.GithubCardBounds, position = dashboard.GithubCardPosition, link = githubBounds });
                var linkCenter = new Point(githubBounds.Left + githubBounds.Width / 2, githubBounds.Top + githubBounds.Height / 2);
                dashboard.UpdateGithubPointerForDiagnostics(linkCenter);
                await Task.Delay(350);
                var centerTransform = await dashboard.GithubCardTransformForDiagnostics();
                dashboard.UpdateGithubPointerForDiagnostics(new Point(githubBounds.Right - 1, githubBounds.Top + 1));
                await Task.Delay(350);
                var edgeTransform = await dashboard.GithubCardTransformForDiagnostics();
                Check("github-card-follows-pointer-with-original-transform", centerTransform.Length > 0 && edgeTransform.Length > 0 && centerTransform != edgeTransform);
                Check("github-card-fits-webview-at-right-tilt", await dashboard.GithubCardFitsViewportForDiagnostics());
                await dashboard.CaptureGithubCardForDiagnostics(Path.Combine(directory, "github-card-right.png"));
                dashboard.UpdateGithubPointerForDiagnostics(new Point(githubBounds.Left + 1, githubBounds.Bottom - 1));
                await Task.Delay(350);
                Check("github-card-fits-webview-at-left-tilt", await dashboard.GithubCardFitsViewportForDiagnostics());
                dashboard.CloseGithubCardForDiagnostics();
                githubLink.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent));
                await Task.Delay(150);
                Check("github-card-opens-on-click", dashboard.GithubCardOpen);
                Check("github-hover-tracking-restarts-after-close", dashboard.GithubHoverTracking);
                var buttonCenter = githubText.PointToScreen(linkCenter);
                var outsideButton = githubText.PointToScreen(new Point(githubBounds.Left - 4, linkCenter.Y));
                var outsideWindow = dashboard.PointToScreen(new Point(-100, -100));
                dashboard.CheckGithubHoverForDiagnostics(buttonCenter, 1000);
                dashboard.CheckGithubHoverForDiagnostics(outsideButton, 1100);
                dashboard.CheckGithubHoverForDiagnostics(outsideButton, 1319);
                Check("github-card-keeps-transfer-grace-period", dashboard.GithubCardOpen);
                dashboard.CheckGithubHoverForDiagnostics(outsideButton, 1320);
                Check("github-card-closes-over-the-nonlink-prefix", !dashboard.GithubCardOpen && !dashboard.GithubHoverTracking);

                githubLink.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent));
                dashboard.CheckGithubHoverForDiagnostics(outsideButton, 2000);
                dashboard.CheckGithubHoverForDiagnostics(dashboard.GithubCardScreenCenter, 2100);
                dashboard.CheckGithubHoverForDiagnostics(dashboard.GithubCardScreenCenter, 2500);
                Check("github-card-stays-open-when-entering-card", dashboard.GithubCardOpen);
                dashboard.CheckGithubHoverForDiagnostics(outsideWindow, 2600);
                dashboard.CheckGithubHoverForDiagnostics(buttonCenter, 2700);
                dashboard.CheckGithubHoverForDiagnostics(buttonCenter, 3000);
                Check("github-card-stays-open-when-returning-to-button", dashboard.GithubCardOpen);
                dashboard.CheckGithubHoverForDiagnostics(outsideWindow, 3100);
                dashboard.CheckGithubHoverForDiagnostics(outsideWindow, 3320);
                Check("github-card-closes-after-leaving-window", !dashboard.GithubCardOpen);
                Check("github-card-hover-reuses-recent-contributions", contributionRequests == 1);

                githubLink.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent));
                dashboard.Hide();
                Check("github-card-closes-with-dashboard", !dashboard.GithubCardOpen && !dashboard.GithubHoverTracking);
                dashboard.Show(); dashboard.UpdateLayout();
                githubLink.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
                Check("github-hover-tracking-restarts-after-dashboard-reopens", dashboard.GithubCardOpen && dashboard.GithubHoverTracking);
                dashboard.CheckGithubHoverForDiagnostics(outsideWindow, 4000);
                dashboard.CheckGithubHoverForDiagnostics(outsideWindow, 4220);
                Check("github-card-closes-after-dashboard-reopens", !dashboard.GithubCardOpen);
                dashboard.CloseGithubCardForDiagnostics();
                Check("reopening-panel-refreshes-github-contributions-once", await GithubShowsContributions(22) && contributionRequests == 2);
                ClickTray("来源目录");
                Check("tray-focuses-source-folders", await WaitForWeb("document.activeElement.id === 'screenshot'"));
                ClickTray("收集设置");
                Check("tray-focuses-collection-settings", await WaitForWeb("document.activeElement.matches('[data-field=clipboard] [role=switch]')"));
                ClickTray("快捷键与启动");
                Check("tray-focuses-shortcut-settings", await WaitForWeb("document.activeElement.matches('[data-field=shortcutEnabled] [role=switch]')"));
                ClickTray("外观设置");
                Check("tray-focuses-appearance", await Web("document.activeElement.id") == JsonSerializer.Serialize("cardSize"));
                dashboard.ShowShelfList();
                Check("tray-focuses-shelf", await Web("document.activeElement.id") == JsonSerializer.Serialize("shelf-stage"));
                Capture(dashboard, Path.Combine(directory, "dashboard-shelf.png"));
                var entry = runtime.Store.Entries(EntryState.Shelf).First(item => !MediaFiles.IsText(item.Path)); runtime.Store.Archive(entry.Id, LibraryRuntime.Now);
                ClickTray("本地历史"); dashboard.UpdateLayout();
                Check("tray-opens-local-history", await WaitForWeb("document.querySelector('[data-media-scope=history]') !== null"));
                Check("history-restore-enabled-for-selected-record", await WaitForWeb($"document.querySelector('[data-media-scope=history] .caption')?.dataset.selected === {JsonSerializer.Serialize(entry.Id)} && !document.querySelector('[data-action=restore]').disabled"));
                Check("history-copy-available-alongside-restore", await Web("document.querySelector('[data-media-scope=history] [data-action=copy]')?.disabled === false && !!document.querySelector('[data-media-scope=history] [data-action=restore]')") == "true");
                Check("history-image-uses-a-single-view-and-edit-command", await Web("""
                    (() => {
                      const toolbar = document.querySelector('[data-media-scope=history] .media-actions');
                      const preview = toolbar?.querySelector('[data-action=preview]');
                      return !!preview && !toolbar.querySelector('[data-action=edit]') && /编辑|edit/.test(preview.getAttribute('aria-label'));
                    })()
                    """) == "true");
                await SetInput("history-search", "not-a-fixture-" + Guid.NewGuid().ToString("N"));
                Check("history-search-has-no-destructive-side-effects", await WaitForWeb("!document.querySelector('[data-action=restore]') && !!document.querySelector('#media-list .gallery-empty') && !!document.querySelector('#shelf-stage .gallery-empty')") && runtime.Store.Find(entry.Id)?.State == EntryState.History && File.Exists(entry.Path));
                await SetInput("history-search", Path.GetFileName(entry.Path).ToUpperInvariant());
                Check("history-search-matches-file-name-case-insensitively", await WaitForWeb("!!document.querySelector('[data-media-scope=history] .caption')"));
                await SetInput("history-search", ""); Capture(dashboard, Path.Combine(directory, "dashboard-history.png"));
                await Web("document.querySelector('[data-action=restore]').click()"); await Task.Delay(150); dashboard.ShowShelfList();
                Check("history-restore-returns-original-file-to-shelf", runtime.Store.Find(entry.Id)?.State == EntryState.Shelf && File.Exists(entry.Path));
                foreach (var item in files)
                {
                    var copy = Path.Combine(Path.GetDirectoryName(item.Path)!, item.Title + " (1).png"); File.Copy(item.Path, copy);
                    var added = runtime.Store.Add(copy, Ownership.External, "Fixture", Guid.NewGuid().ToString("N"), LibraryRuntime.Now, 25);
                    runtime.Store.Archive(added.Id, LibraryRuntime.Now);
                }
                dashboard.ShowShelfList(); await Web("document.activeElement.blur()");
                await Web("document.querySelector('[data-scope=history]').click()");
                Check("history-list-loads-local-thumbnails", await WaitForWeb("[...document.querySelectorAll('#media-list [role=option] img')].filter(i => i.naturalWidth > 0).length === 3"));
                await Web("document.getElementById('media-list').dispatchEvent(new KeyboardEvent('keydown', { key: 'End', bubbles: true }))");
                Check("history-keyboard-selection-updates-actions", await WaitForWeb("document.querySelector('#media-list [role=option]:last-child[aria-selected=true]')?.dataset.mediaId === document.querySelector('[data-media-scope=history] .caption')?.dataset.selected"));
                await Web("document.querySelector('#media-list [role=option]:first-child').click()");
                const string synchronizedCover = "document.querySelector('#shelf-stage [data-active=true]')?.dataset.offset === '0' && document.querySelector('#shelf-stage [data-active=true]').dataset.cover === document.querySelector('#media-list [aria-selected=true]')?.dataset.mediaId";
                Check("history-click-scrolls-to-the-selected-cover", await WaitForWeb($"document.querySelector('#media-list [role=option]:first-child[aria-selected=true]') !== null && ({synchronizedCover})"));
                await Web("document.querySelector('[data-scope=shelf]').click()");
                Check("switching-to-shelf-restores-shelf-cards-and-actions", await WaitForWeb($"document.querySelector('[data-media-scope=shelf] [data-action=copy]') !== null && document.querySelectorAll('#media-list [role=option]').length === 4 && ({synchronizedCover})"));
                await Web("document.querySelector('[data-scope=history]').click()");
                Check("switching-back-restores-history-selection", await WaitForWeb($"document.querySelector('[data-media-scope=history] [data-action=restore]') !== null && document.querySelector('#media-list [role=option]:first-child[aria-selected=true]') !== null && ({synchronizedCover})"));
                await Task.Delay(400); Capture(dashboard, Path.Combine(directory, "dashboard-gallery.png"));
                var note = runtime.Store.Entries(EntryState.Shelf).Single(item => item.Path == notePath);
                runtime.Store.Archive(note.Id, LibraryRuntime.Now);
                dashboard.ShowHistory();
                await SetInput("history-search", "sample-note.txt");
                Check("history-displays-note-body-on-the-paper-line", await WaitForWeb("document.querySelector('#shelf-stage [data-active=true] .note-cover p')?.textContent === 'A short dashboard note.'"));
                await SetInput("history-search", "");
                foreach (var item in files)
                {
                    var path = Path.Combine(Path.GetDirectoryName(item.Path)!, item.Title + " (2).png"); File.Copy(item.Path, path);
                    var added = runtime.Store.Add(path, Ownership.External, "Fixture", Guid.NewGuid().ToString("N"), LibraryRuntime.Now, 25);
                    runtime.Store.Archive(added.Id, LibraryRuntime.Now);
                }
                dashboard.ShowHistory();
                Check("history-has-scrollable-rows", await WaitForWeb("document.getElementById('media-list').scrollHeight > document.getElementById('media-list').clientHeight"));
                await Web("document.getElementById('media-list').scrollTop = 0; document.querySelector('#media-list [role=option]:first-child').click()");
                var selectedBeforeScroll = await Web("document.querySelector('#media-list [aria-selected=true]').dataset.mediaId");
                await Web("var mediaList = document.getElementById('media-list'); mediaList.scrollTop = mediaList.scrollHeight");
                Check("scrolling-history-follows-visible-items", await WaitForWeb($"document.querySelector('#media-list [aria-selected=true]')?.dataset.mediaId !== {selectedBeforeScroll} && ({synchronizedCover})"));
                dashboard.ShowSources(); dashboard.UpdateLayout();
                var source = Named<TextBox>("截图目录"); var chosen = Path.Combine(directory, "incoming"); Directory.CreateDirectory(chosen);
                await SetInput("screenshot", chosen);
                await Web("document.querySelector('[data-field=motion] [role=switch]').click()");
                Check("switch-edits-draft-in-coss-form", Named<CheckBox>("减少动画").IsChecked == true);
                Check("changed-source-enables-save-and-discard", dashboard.HasUnsavedChanges && Action("保存设置").IsEnabled && Action("撤销更改").IsEnabled);
                dashboard.ShowAppearance(); dashboard.UpdateLayout();
                var size = Named<ComboBox>("卡片大小"); await SetChoice("cardSize", 2);
                var protection = Named<ComboBox>("展开保护期");
                Check("protection-defaults-to-ten-seconds-with-five-choices", protection.SelectedIndex == 1 && protection.Items.Count == 5 && shelf.RevealProtectionSeconds == 10);
                await SetChoice("protection", 3);
                var maxCapacity = runtime.ShelfCapacityMaximum(120);
                Check("capacity-options-follow-draft-card-size", await WaitForWeb($"+document.querySelector('#capacity option:last-child').value === {maxCapacity}"));
                await SetChoice("capacity", 2);
                Check("capacity-draft-does-not-apply-until-saved", Named<ComboBox>("晾衣绳容量").SelectedValue is 2 && runtime.Settings.ShelfCapacityLimit == 0);
                dashboard.ShowSources(); dashboard.UpdateLayout();
                Check("focus-changes-retain-unsaved-fields", source.Text == chosen && size.SelectedIndex == 2 && protection.SelectedIndex == 3 && dashboard.HasUnsavedChanges);
                Click("暂停收集"); Check("pausing-collection-keeps-settings-draft", runtime.Settings.Paused && source.Text == chosen && dashboard.HasUnsavedChanges && shelf.RevealProtectionSeconds == 10);
                Rect SettingsStatusBounds(string message)
                {
                    dashboard.UpdateLayout();
                    var text = UiAccessibility.Descendants(dashboard).OfType<TextBlock>().SingleOrDefault(t => t.IsVisible && t.Text == T(message));
                    return text is null ? Rect.Empty : Bounds(text);
                }
                var discardBounds = Bounds(Action("撤销更改"));
                var saveBounds = Bounds(Action("保存设置"));
                var unsavedBounds = SettingsStatusBounds("有未保存的更改");
                Click("保存设置");
                Check("saving-applies-draft-across-sections", runtime.Store.LoadSettings().ScreenshotFolder == chosen && runtime.Store.LoadSettings().CardSizePercent == 120 && runtime.Settings.Paused && !dashboard.HasUnsavedChanges && !Action("保存设置").IsEnabled);
                var savedBounds = SettingsStatusBounds("已保存");
                Check("settings-feedback-shares-save-row-with-stable-actions", !unsavedBounds.IsEmpty && !savedBounds.IsEmpty
                    && discardBounds.Left - unsavedBounds.Right is > 0 and <= 14
                    && Math.Abs(unsavedBounds.Right - savedBounds.Right) <= 1
                    && Math.Abs((unsavedBounds.Top + unsavedBounds.Bottom - saveBounds.Top - saveBounds.Bottom) / 2) <= 1
                    && Math.Abs(unsavedBounds.Top - savedBounds.Top) <= 1
                    && Bounds(Action("撤销更改")) == discardBounds && Bounds(Action("保存设置")) == saveBounds);
                Check("saving-protection-persists-and-applies-to-running-controller", runtime.Settings.RevealProtectionSeconds == 30 && runtime.Store.LoadSettings().RevealProtectionSeconds == 30 && shelf.RevealProtectionSeconds == 30);
                Check("saving-capacity-applies-live-quota", runtime.Store.LoadSettings().ShelfCapacityLimit == 2 && runtime.Capacity == 2);
                Click("恢复收集"); dashboard.ShowDesktopSettings(); dashboard.UpdateLayout();
                async Task<bool> StartRecorder(string id)
                {
                    await Web($"document.getElementById('{id}').click()");
                    return await WaitForWeb($"document.getElementById('{id}').getAttribute('aria-pressed') === 'true'");
                }
                Task<string> TypeShortcut(string id, string keyOptions) =>
                    Web($"document.getElementById('{id}').dispatchEvent(new KeyboardEvent('keydown', {{bubbles:true, cancelable:true, {keyOptions}}}))");
                var show = Named<ShortcutSettingButton>("显示快捷键");
                var hide = Named<ShortcutSettingButton>("收回快捷键");
                var windowCount = app.Windows.Count;
                Check("recorder-starts-inline-without-opening-window", await StartRecorder("showShortcut") && app.Windows.Count == windowCount);
                await TypeShortcut("showShortcut", "key:'K', shiftKey:true");
                Check("recorder-keeps-listening-after-invalid-combination", await WaitForWeb("document.getElementById('showShortcut').textContent.includes('组合键无效') || document.getElementById('showShortcut').textContent.includes('Invalid shortcut')") && show.Gesture == "Ctrl+Down");
                await TypeShortcut("showShortcut", "key:'#', code:'Digit3', ctrlKey:true, shiftKey:true");
                Check("recorded-shortcut-updates-draft-and-coss-button", await WaitForWeb("document.getElementById('showShortcut').textContent.includes('Ctrl+Shift+3')") && show.Gesture == "Ctrl+Shift+3" && dashboard.HasUnsavedChanges && runtime.Store.LoadSettings().ShowShortcut == "Ctrl+Down");
                await StartRecorder("hideShortcut");
                await TypeShortcut("hideShortcut", "key:'Escape'");
                Check("escape-cancels-inline-without-hiding-panel", await WaitForWeb("document.getElementById('hideShortcut').getAttribute('aria-pressed') === 'false'") && hide.Gesture == "Ctrl+Up" && dashboard.IsVisible);
                await StartRecorder("showShortcut");
                await TypeShortcut("showShortcut", "key:'ArrowUp', ctrlKey:true");
                await WaitForWeb("document.getElementById('showShortcut').textContent.includes('Ctrl+Up')");
                Click("保存设置"); Check("failed-save-keeps-draft-and-persisted-settings", dashboard.HasUnsavedChanges && show.Gesture == hide.Gesture && runtime.Store.LoadSettings().ShowShortcut == "Ctrl+Down");
                Click("撤销更改"); Check("discard-restores-persisted-shortcuts", !dashboard.HasUnsavedChanges && show.Gesture == "Ctrl+Down" && hide.Gesture == "Ctrl+Up");
                Check("clear-shortcut-recording-starts-inline", await StartRecorder("clearShortcut"));
                await TypeShortcut("clearShortcut", "key:'J', ctrlKey:true, altKey:true");
                Check("clear-shortcut-uses-shortcut-draft", await WaitForWeb("document.getElementById('clearShortcut').textContent.includes('Ctrl+Alt+J')")
                    && dashboard.HasUnsavedChanges && runtime.Store.LoadSettings().ClearShortcut == LibrarySettings.DefaultClearShortcut);
                Click("保存设置");
                Check("clear-shortcut-saves-with-other-settings", !dashboard.HasUnsavedChanges && runtime.Store.LoadSettings().ClearShortcut == "Ctrl+Alt+J");
                Capture(dashboard, Path.Combine(directory, "dashboard-shortcuts.png"));
                dashboard.ShowSources(); dashboard.UpdateLayout(); Capture(dashboard, Path.Combine(directory, "dashboard-sources.png"));
                dashboard.ShowAppearance(); dashboard.UpdateLayout();
                protection.SelectedIndex = 4;
                Check("protection-only-change-enables-save-without-applying-draft", dashboard.HasUnsavedChanges && Action("保存设置").IsEnabled && shelf.RevealProtectionSeconds == 30);
                Click("撤销更改");
                Check("discard-restores-saved-protection", protection.SelectedIndex == 3 && !dashboard.HasUnsavedChanges && shelf.RevealProtectionSeconds == 30);
                protection.SelectedIndex = 1; Click("保存设置");
                Check("protection-can-return-to-default", runtime.Store.LoadSettings().RevealProtectionSeconds == 10 && shelf.RevealProtectionSeconds == 10);
                Capture(dashboard, Path.Combine(directory, "dashboard-appearance.png"));
                Check("coss-choice-reflects-saved-value", await Web("+document.getElementById('protection').value") == "1");
                dashboard.Width = dashboard.MinWidth; dashboard.Height = dashboard.MinHeight; dashboard.UpdateLayout();
                var button = Action("保存设置"); var bounds = button.TransformToAncestor((FrameworkElement)dashboard.Content).TransformBounds(new Rect(0, 0, button.ActualWidth, button.ActualHeight));
                Check("save-remains-inside-small-window", bounds.Left >= 0 && bounds.Bottom <= ((FrameworkElement)dashboard.Content).ActualHeight && bounds.Right <= ((FrameworkElement)dashboard.Content).ActualWidth);
                Check("dashboard-cards-clear-footer-at-minimum-size", await WebContentReservesFooterGap());
                await Task.Delay(400); // Wait for WebView2 to present the resized surface.
                Capture(dashboard, Path.Combine(directory, "dashboard-small.png"));
                protection.SelectedIndex = 2;
                Click("关闭控制面板");
                Check("dashboard-close-button-hides-without-quitting", !dashboard.IsVisible && app.Windows.Cast<Window>().Contains(dashboard));
                ClickTray("打开控制面板"); dashboard.UpdateLayout();
                Check("tray-reopens-dashboard-with-unsaved-settings", dashboard.IsVisible && dashboard.HasUnsavedChanges && protection.SelectedIndex == 2);
                for (var i = 0; i < 40 && contributionRequests < 3; i++) await Task.Delay(50);
                await Task.Delay(200);
                Check("failed-github-refresh-keeps-last-available-data", contributionRequests == 3 && await GithubShowsContributions(22));
                dashboard.CloseGithubCardForDiagnostics();
                await githubWeb.CoreWebView2.ExecuteScriptAsync("""
                    (() => {
                      const now = performance.now.bind(performance);
                      performance.now = () => now() + 61_000;
                    })()
                    """);
                try
                {
                    githubLink.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent));
                    dashboard.PauseGithubHoverForDiagnostics();
                    Check("reopening-github-card-refreshes-older-contributions", await GithubShowsContributions(44) && contributionRequests == 4);
                }
                finally
                {
                    dashboard.CloseGithubCardForDiagnostics();
                    await githubWeb.CoreWebView2.ExecuteScriptAsync("delete performance.now");
                }
                dashboard.Close(); dashboard = null;
                foreach (var locale in UiText.Languages)
                {
                    UiText.Language = locale.Code;
                    dashboard = new Dashboard(shelf, false, runtime) { Exiting = true }; dashboard.ShowAppearance(); dashboard.UpdateLayout();
                    await dashboard.SettingsReady.WaitAsync(TimeSpan.FromSeconds(15));
                    Check("localized-coss-settings-" + locale.Code, Action("保存设置").IsVisible && await Web("document.documentElement.lang") == JsonSerializer.Serialize(locale.Code) && await Web("document.querySelector('#language').options.length") == "2");
                    Capture(dashboard, Path.Combine(directory, "dashboard-" + locale.Code + ".png"));
                    dashboard.Width = dashboard.MinWidth; dashboard.Height = dashboard.MinHeight;
                    dashboard.UpdateLayout();
                    await Task.Delay(200);
                    var outside = await Web("""
                        (() => {
                          const outside = [...document.querySelectorAll('section,section label,section button,section select,section input:not([type=hidden]),section output,.caption')].filter(el => {
                            const r = el.getBoundingClientRect();
                            return !r.width || !r.height || r.left < -1 || r.top < -1 || r.right > innerWidth + 1 || r.bottom > innerHeight + 1;
                          }).map(el => [el.id || el.tagName, el.getBoundingClientRect().toJSON()]);
                          if (document.documentElement.scrollHeight > innerHeight + 1 || document.documentElement.scrollWidth > innerWidth + 1)
                            outside.push(['document', innerWidth, innerHeight, document.documentElement.scrollWidth, document.documentElement.scrollHeight]);
                          return outside;
                        })()
                        """);
                    checks.Add(new { name = "all-coss-options-fit-small-window-" + locale.Code, passed = outside == "[]", outside }); passed &= outside == "[]";
                    var overflow = new List<string>();
                    var content = (FrameworkElement)dashboard.Content;
                    foreach (var control in UiAccessibility.Descendants(dashboard).OfType<Control>().Where(c => c.IsVisible && c is Button or TextBox or ComboBox))
                    {
                        var rect = Bounds(control);
                        if (rect.Left < -1 || rect.Top < -1 || rect.Right > content.ActualWidth + 1 || rect.Bottom > content.ActualHeight + 1)
                            overflow.Add(AutomationProperties.GetName(control) + ":" + rect);
                    }
                    checks.Add(new { name = "native-actions-fit-small-window-" + locale.Code, passed = overflow.Count == 0, overflow }); passed &= overflow.Count == 0;
                    dashboard.Close(); dashboard = null;
                }
            }
            catch (Exception ex) { passed = false; checks.Add(new { name = "dashboard-diagnostics-completed", passed = false, error = ex.ToString() }); }
            finally
            {
                dashboard?.Close(); ImageDecoder.StopIdleWorkers(); UiText.Language = initialLanguage;
                File.WriteAllText(Path.Combine(directory, "dashboard-diagnostics.json"), JsonSerializer.Serialize(new { passed, checks }, new JsonSerializerOptions { WriteIndented = true })); app.Shutdown(passed ? 0 : 1);
            }
        }));
        return app.Run();
    }
    private static void Capture(Window window, string path)
    {
        window.UpdateLayout(); var content = (FrameworkElement)window.Content; var drawing = new DrawingVisual();
        using (var dc = drawing.RenderOpen()) dc.DrawRectangle(window.Background, null, new Rect(0, 0, content.ActualWidth, content.ActualHeight));
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth), (int)Math.Ceiling(content.ActualHeight), 96, 96, PixelFormats.Pbgra32); bitmap.Render(drawing); bitmap.Render(content); DemoAssets.Save(bitmap, path);
    }
}
