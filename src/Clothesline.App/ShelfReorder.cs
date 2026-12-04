using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using Clothesline.Core;

namespace Clothesline.App;

internal sealed partial class ShelfController
{
    internal enum ReorderExit { Committed, Cancelled, Export }
    private sealed class ReorderGesture(CardWindow source, PixelPoint cursor, int offset, bool poll)
    {
        public readonly CardWindow Source = source;
        public readonly int GripOffset = offset;
        public readonly bool PollInput = poll;
        public readonly TaskCompletionSource<ReorderExit> Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public PixelPoint Cursor = cursor;
        public int Slot = -1, Page = -1;
        public string? Before;
        public bool Ending, Committed, RevealingCards;
    }
    private ReorderGesture? localReorder;
    private readonly HashSet<CardWindow> previewCards = new();
    private async Task<string> DragCardWithPreview(CardWindow card)
    {
        var outcome = await BeginLocalReorder(card, Native.Cursor);
        if (outcome == ReorderExit.Export && !disposed && !SessionBlocked) return DragCard(card, null);
        if (outcome != ReorderExit.Committed) return T("拖拽未完成，原文件和卡片已保留。");
        Status?.Invoke(T("已调整晾衣绳顺序，文件保留。"));
        return "";
    }
    internal Task<ReorderExit> BeginLocalReorder(CardWindow source, PixelPoint cursor, bool pollInput = true)
    {
        if (!textHover.ReleaseCleanPreview() || !hoverPreview.ReleaseCleanPreview() || localReorder is not null || !presented || activeMonitor is null || !cards.Contains(source)) return Task.FromResult(ReorderExit.Cancelled);
        var slots = RowSlots;
        var slot = cards.IndexOf(source) - page * DragCapacity;
        if (slot < 0 || slot >= slots.Count) return Task.FromResult(ReorderExit.Cancelled);
        Native.GetWindowRect(new System.Windows.Interop.WindowInteropHelper(source).Handle, out var sourceBounds);
        var grip = (int)System.Math.Round((cursor.X - sourceBounds.Left) * slots[slot].Width / (double)System.Math.Max(1, sourceBounds.Right - sourceBounds.Left));
        ResetShelfHover();
        var gesture = new ReorderGesture(source, cursor, grip, pollInput);
        localReorder = gesture; pageDirection = 0;
        try
        {
            ShowDropTarget(activeMonitor, true, T("拖动调整顺序；在左右边缘停留可翻页。"));
            UpdateLocalReorder(cursor, true, false, clock.ElapsedMilliseconds);
            if (pollInput && localReorder == gesture && !gesture.Ending)
            {
                if (!dropTarget.CaptureMouse()) { CancelLocalReorder(); return gesture.Completion.Task; }
                CompositionTarget.Rendering += ReorderFrame;
            }
        }
        catch (Exception ex) { CleanupReorder(gesture); gesture.Completion.TrySetException(ex); }
        return gesture.Completion.Task;
    }
    private void ReorderFrame(object? sender, EventArgs e) => PollLocalReorder();
    private void PollLocalReorder()
    {
        if (localReorder is not { PollInput: true, Ending: false }) return;
        UpdateLocalReorder(Native.Cursor, Native.GetAsyncKeyState(1) < 0, Native.GetAsyncKeyState(0x1B) < 0 || !dropTarget.IsMouseCaptured, clock.ElapsedMilliseconds);
    }
    internal void UpdateLocalReorder(PixelPoint cursor, bool leftDown, bool escape, long now)
    {
        if (localReorder is not { Ending: false } gesture) return;
        try
        {
            if (disposed || SessionBlocked || !presented) { CancelLocalReorder(); return; }
            gesture.Cursor = cursor;
            var monitor = activeMonitor!;
            var slots = DragSlots;
            var band = new PixelRect(monitor.Bounds.X, monitor.Bounds.Y, monitor.Bounds.Width, slots[0].Bottom - monitor.Bounds.Y + (int)(52 * scale));
            if (escape) { _ = FinishLocalReorder(ReorderExit.Cancelled); return; }
            if (!band.Contains(cursor)) { _ = FinishLocalReorder(leftDown ? ReorderExit.Export : ReorderExit.Cancelled); return; }
            UpdateDragPage(cursor, monitor, now);
            slots = DragSlots; // A short final page re-centers the complete mixed row.
            if (gesture.Page != page) { gesture.Page = page; gesture.Slot = -1; }
            var count = Math.Min(slots.Count, DragCards.Count - page * DragCapacity);
            gesture.Slot = ShelfDropGeometry.StableSlot(slots, count, gesture.Slot, cursor.X, (int)(8 * scale));
            var before = DragCards.ElementAtOrDefault(page * DragCapacity + gesture.Slot)?.Item;
            gesture.Before = before?.EntryId ?? before?.Path;
            if (!leftDown) { _ = FinishLocalReorder(ReorderExit.Committed); return; }
            RenderLocalReorder(gesture, cursor, false);
        }
        catch (Exception ex) { CleanupReorder(gesture); gesture.Completion.TrySetException(ex); }
    }
    private void RenderLocalReorder(ReorderGesture gesture, PixelPoint cursor, bool settling)
    {
        var monitor = activeMonitor!;
        var slots = DragSlots;
        var order = DragCards;
        if (!settling)
        {
            var target = order.FirstOrDefault(c => (c.Item.EntryId ?? c.Item.Path) == gesture.Before);
            if (target != gesture.Source) { order.Remove(gesture.Source); order.Insert(target is null ? order.Count : order.IndexOf(target), gesture.Source); }
        }
        var sourceIndex = order.IndexOf(gesture.Source);
        ShowDropTarget(monitor, true, T("拖动调整顺序；在左右边缘停留可翻页。"));
        dropTarget.BeginPreviewFrame();
        for (var i = 0; i < slots.Count && page * DragCapacity + i < order.Count; i++)
        {
            var index = page * DragCapacity + i; var card = order[index];
            var originalSlot = DragCards.IndexOf(card) - page * DragCapacity;
            var origin = slots[Math.Clamp(originalSlot, 0, slots.Count - 1)];
            if (card == gesture.Source && !settling) continue;
            // Positive WPF rotation about the pin leans the lower edge left.
            var angle = settling || !MotionAllowed ? 0 : index == sourceIndex - 1 ? 5 : index == sourceIndex + 1 ? -5 : 0;
            dropTarget.Preview(card, origin, slots[i], dropBounds, scale, angle, MotionAllowed);
        }
        if (!settling)
        {
            var originalSlot = Math.Clamp(DragCards.IndexOf(gesture.Source) - page * DragCapacity, 0, slots.Count - 1);
            var origin = slots[originalSlot];
            var zone = InteractionArea;
            var x = Math.Clamp(cursor.X - gesture.GripOffset, zone.X, Math.Max(zone.X, zone.Right - origin.Width));
            dropTarget.Preview(gesture.Source, origin, origin with { X = x, Y = origin.Y - (int)(4 * scale) }, dropBounds, scale, 0, false, true);
        }
        dropTarget.EndPreviewFrame(); HidePreviewCards();
    }
    private async Task FinishLocalReorder(ReorderExit result)
    {
        if (localReorder is not { Ending: false } gesture) return;
        gesture.Ending = true; CompositionTarget.Rendering -= ReorderFrame;
        try
        {
            if (result == ReorderExit.Committed)
            {
                MoveCardBefore(gesture.Source, gesture.Before, false); gesture.Committed = true;
                page = DragCards.IndexOf(gesture.Source) / DragCapacity;
            }
            if (result != ReorderExit.Export && presented)
            {
                RenderLocalReorder(gesture, gesture.Cursor, true);
                if (dropTarget.PreviewAnimating) await WaitForReorderFrames(gesture, 1, waitForMotion: true);
                if (localReorder != gesture) return;
                // Move the real windows underneath the settled preview, keeping the same topmost overlay.
                if (gesture.Committed) Present();
                gesture.RevealingCards = true;
                RevealPreviewCards();
                // Rendering is raised before a frame is submitted. Keep the preview over the first revealed frame.
                await WaitForReorderFrames(gesture, 2);
                if (localReorder != gesture) return;
            }
            CleanupReorder(gesture); gesture.Completion.TrySetResult(result);
        }
        catch (Exception ex) { CleanupReorder(gesture); gesture.Completion.TrySetException(ex); }
    }
    private async Task WaitForReorderFrames(ReorderGesture gesture, int frames, bool waitForMotion = false)
    {
        var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        TimeSpan? last = null;
        void OnFrame(object? sender, EventArgs e)
        {
            if (e is not RenderingEventArgs frame || frame.RenderingTime == last || (waitForMotion && dropTarget.PreviewAnimating)) return;
            last = frame.RenderingTime;
            if (--frames == 0) rendered.TrySetResult();
        }
        CompositionTarget.Rendering += OnFrame;
        try { await Task.WhenAny(rendered.Task, gesture.Completion.Task, Task.Delay(350)); }
        finally { CompositionTarget.Rendering -= OnFrame; }
    }
    private void CoverPreviewCard(CardWindow card)
    {
        if (previewCards.Add(card)) card.SetPreviewCoverage(true);
    }
    private void HidePreviewCards()
    {
        foreach (var card in cards.Where(c => c.IsVisible)) CoverPreviewCard(card);
    }
    private void RevealPreviewCards()
    {
        foreach (var card in previewCards) if (cards.Contains(card)) card.SetPreviewCoverage(false);
        previewCards.Clear();
    }
    private void RestorePreviewCards()
    {
        RevealPreviewCards(); dropTarget.ClearPreview();
    }
    private void CleanupReorder(ReorderGesture gesture)
    {
        if (localReorder != gesture) return;
        localReorder = null; CompositionTarget.Rendering -= ReorderFrame;
        if (dropTarget.IsMouseCaptured) dropTarget.ReleaseMouseCapture();
        RestorePreviewCards(); if (dropTarget.IsVisible) dropTarget.Dismiss();
        pageDirection = 0; dropNearSince = null;
        if (!disposed && presented) gate.Show(clock.ElapsedMilliseconds);
    }
    private void CancelLocalReorder()
    {
        if (localReorder is not { } gesture) return;
        CleanupReorder(gesture); gesture.Completion.TrySetResult(gesture.Committed ? ReorderExit.Committed : ReorderExit.Cancelled);
    }
    private void RenderIncomingGap()
    {
        if (cards.Count == 0) return;
        var slots = DragSlots;
        var count = Math.Min(slots.Count, DragCards.Count - page * DragCapacity);
        var slot = Math.Clamp(hoverSlot, 0, count);
        dropTarget.BeginPreviewFrame();
        for (var i = 0; i < count; i++)
        {
            var rect = slots[i]; var shift = (int)(24 * scale) * (i < slot ? -1 : 1);
            var zone = InteractionArea;
            var x = Math.Clamp(rect.X + shift, zone.X, Math.Max(zone.X, zone.Right - rect.Width));
            var angle = !MotionAllowed ? 0 : i == slot - 1 ? 5 : i == slot ? -5 : 0;
            dropTarget.Preview(DragCards[page * DragCapacity + i], rect, rect with { X = x }, dropBounds, scale, angle, MotionAllowed);
        }
        dropTarget.EndPreviewFrame(); HidePreviewCards();
    }
}
