using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Clothesline.App;

internal sealed partial class HoverPreviewWindow
{
    private (FrameworkElement Surface, Point Start, Point Offset)? imagePan;

    internal bool CanPanImage => IsEditing
        ? canvas.Tool == EditorTool.Pan && !canvas.Drawing && !canvas.Processing
            && (viewport.ScrollableWidth > 0 || viewport.ScrollableHeight > 0)
        : PreviewImage is not null && previewZoom.Matrix.M11 > 1;

    private void InitializeImagePan()
    {
        foreach (var surface in new FrameworkElement[] { image, canvas })
        {
            surface.PreviewMouseLeftButtonDown += (_, e) =>
            {
                if (!CanPanImage || !surface.CaptureMouse()) return;
                var offset = IsEditing ? new Point(viewport.HorizontalOffset, viewport.VerticalOffset)
                    : new Point(previewZoom.Matrix.OffsetX, previewZoom.Matrix.OffsetY);
                imagePan = (surface, e.GetPosition(ImagePanViewport), offset);
                UpdateImagePanCursor();
                e.Handled = true;
            };
            surface.PreviewMouseMove += (_, e) =>
            {
                if (imagePan is not { } pan || pan.Surface != surface) return;
                if (e.LeftButton == MouseButtonState.Pressed) PanImage(pan.Offset, e.GetPosition(ImagePanViewport) - pan.Start);
                else CancelImagePan();
                e.Handled = true;
            };
            surface.PreviewMouseLeftButtonUp += (_, e) =>
            {
                if (imagePan?.Surface == surface && CancelImagePan()) e.Handled = true;
            };
            surface.LostMouseCapture += (_, _) =>
            {
                if (imagePan?.Surface == surface && !surface.IsMouseCaptured) CancelImagePan();
            };
        }
        viewport.ScrollChanged += (_, _) => UpdateImagePanCursor();
    }

    private FrameworkElement ImagePanViewport => IsEditing ? viewport : previewSurface;

    internal void PanImage(Point offset, Vector drag)
    {
        if (IsEditing)
        {
            viewport.ScrollToHorizontalOffset(offset.X - drag.X);
            viewport.ScrollToVerticalOffset(offset.Y - drag.Y);
            return;
        }
        var transform = previewZoom.Matrix;
        transform.OffsetX = offset.X + drag.X;
        transform.OffsetY = offset.Y + drag.Y;
        SetPreviewTransform(transform);
    }

    private void SetPreviewTransform(Matrix transform)
    {
        var origin = VisualTreeHelper.GetOffset(image);
        transform.OffsetX = ConstrainPan(origin.X, transform.OffsetX, previewSurface.ActualWidth - image.ActualWidth * transform.M11);
        transform.OffsetY = ConstrainPan(origin.Y, transform.OffsetY, previewSurface.ActualHeight - image.ActualHeight * transform.M22);
        previewZoom.Matrix = transform;
    }

    private static double ConstrainPan(double origin, double offset, double remainingSpace)
        => (remainingSpace > 0 ? remainingSpace / 2 : Math.Clamp(origin + offset, remainingSpace, 0)) - origin;

    internal bool CancelImagePan()
    {
        if (imagePan is not { } pan) return false;
        imagePan = null;
        if (pan.Surface.IsMouseCaptured) pan.Surface.ReleaseMouseCapture();
        UpdateImagePanCursor();
        return true;
    }

    private void UpdateImagePanCursor()
    {
        var cursor = imagePan is not null ? Cursors.SizeAll : CanPanImage ? Cursors.Hand : Cursors.Arrow;
        if (IsEditing)
        {
            if (canvas.Tool == EditorTool.Pan) canvas.Cursor = cursor;
        }
        else image.Cursor = cursor;
    }
}
