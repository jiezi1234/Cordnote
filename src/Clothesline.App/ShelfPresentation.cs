using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Clothesline.Core;

namespace Clothesline.App;

internal enum ShelfBatchMotion { None, Archive, TakeDown, Hang }

internal static class ShelfPresentation
{
    internal static TimeSpan BatchDelay(int index, int count)
        => TimeSpan.FromMilliseconds(index * Math.Min(42.0, 180.0 / Math.Max(1, count - 1)));

    internal static void Present(IReadOnlyList<(OverlayWindow Window, PixelRect Bounds)> row, MonitorInfo monitor, bool animate, OverlayWindow? cover = null)
    {
        try
        {
            foreach (var (window, bounds) in row)
            {
                window.PrepareShelfPresentation(bounds, monitor, raise: cover is null);
                if (cover is not null) Native.PutBehind(window, cover);
            }
            // A single clock gives every entering window exactly the same fade progress.
            var fade = animate && row.Any(item => item.Window.EntrancePrepared && !item.Window.CoveredByPreview)
                ? new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { FillBehavior = FillBehavior.Stop }.CreateClock()
                : null;
            foreach (var (window, _) in row) window.RevealPreparedEntrance(fade);
        }
        catch
        {
            // A failed preparation must not leave invisible, interactive windows behind.
            foreach (var (window, _) in row)
                if (window.EntrancePrepared) window.Dismiss();
            throw;
        }
    }

    internal static DispatcherTimer QueueBatchEntrance((OverlayWindow Window, PixelRect Bounds)[] row, MonitorInfo monitor)
    {
        var interval = Math.Max(16, BatchDelay(1, row.Length).TotalMilliseconds);
        var perTick = (row.Length + 11) / 12;
        var pending = new Queue<(OverlayWindow Window, PixelRect Bounds)>(row);
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += (_, _) =>
        {
            timer.Interval = TimeSpan.FromMilliseconds(interval);
            var started = Stopwatch.GetTimestamp();
            for (var i = 0; i < perTick && pending.TryDequeue(out var placement); i++)
            {
                var (window, bounds) = placement;
                try
                {
                    window.PrepareShelfPresentation(bounds, monitor);
                    var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(135)) { FillBehavior = FillBehavior.Stop };
                    window.RevealPreparedEntrance(fade.CreateClock(), swing: false);
                }
                catch
                {
                    timer.Stop();
                    if (window.EntrancePrepared) window.Dismiss();
                    throw;
                }
                // Showing a layered HWND can run synchronous WPF layout. Yield before preparing another if this tick used its budget.
                if (Stopwatch.GetElapsedTime(started).TotalMilliseconds >= 7) break;
            }
            if (pending.Count == 0) timer.Stop();
        };
        timer.Start();
        return timer;
    }

    internal static DispatcherTimer QueueBatchTakeDown(Queue<CardWindow> pending, Action cardHidden)
    {
        var interval = Math.Max(18, BatchDelay(1, pending.Count).TotalMilliseconds);
        var fadeDuration = TimeSpan.FromMilliseconds(interval * 1.5);
        var fading = new Queue<CardWindow>(2);
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(interval) };
        timer.Tick += (_, _) =>
        {
            // Limit translucent HWNDs to two at a time and perform at most one native hide per tick.
            if (fading.TryPeek(out var first) && (!first.BatchTakeDownPending || first.Opacity <= 0))
            {
                fading.Dequeue().FinishBatchTakeDown();
                cardHidden();
            }
            while (pending.TryPeek(out var next) && !next.BatchTakeDownPending) pending.Dequeue();
            if (fading.Count < 2 && pending.TryDequeue(out var card))
            {
                card.FadeForBatchTakeDown(fadeDuration);
                fading.Enqueue(card);
            }
            if (pending.Count == 0 && fading.Count == 0) timer.Stop();
        };
        timer.Start();
        return timer;
    }
}
