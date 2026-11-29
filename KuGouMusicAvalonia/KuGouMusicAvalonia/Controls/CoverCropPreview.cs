using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using System;

namespace KuGouMusicAvalonia.Controls;

public sealed class CoverCropPreview : Control
{
    public static readonly StyledProperty<Bitmap?> SourceProperty =
        AvaloniaProperty.Register<CoverCropPreview, Bitmap?>(nameof(Source));

    public static readonly StyledProperty<double> ZoomProperty =
        AvaloniaProperty.Register<CoverCropPreview, double>(nameof(Zoom), 1);

    public static readonly StyledProperty<double> OffsetXProperty =
        AvaloniaProperty.Register<CoverCropPreview, double>(nameof(OffsetX), 0.5);

    public static readonly StyledProperty<double> OffsetYProperty =
        AvaloniaProperty.Register<CoverCropPreview, double>(nameof(OffsetY), 0.5);

    private IPointer? _dragPointer;
    private Point _lastPosition;

    static CoverCropPreview()
    {
        AffectsRender<CoverCropPreview>(SourceProperty, ZoomProperty, OffsetXProperty, OffsetYProperty);
    }

    public Bitmap? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public double Zoom
    {
        get => GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    public double OffsetX
    {
        get => GetValue(OffsetXProperty);
        set => SetValue(OffsetXProperty, value);
    }

    public double OffsetY
    {
        get => GetValue(OffsetYProperty);
        set => SetValue(OffsetYProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var viewport = new Rect(Bounds.Size);
        context.FillRectangle(Brushes.Black, viewport);

        var source = Source;
        if (source is null || source.PixelSize.Width <= 0 || source.PixelSize.Height <= 0)
            return;

        var imageRect = GetImageRect(source);
        using (context.PushClip(viewport))
        {
            context.DrawImage(source,
                new Rect(0, 0, source.PixelSize.Width, source.PixelSize.Height),
                imageRect);

            var guidePen = new Pen(new SolidColorBrush(Color.FromArgb(112, 255, 255, 255)), 1);
            var thirdWidth = viewport.Width / 3;
            var thirdHeight = viewport.Height / 3;
            context.DrawLine(guidePen, new Point(thirdWidth, 0), new Point(thirdWidth, viewport.Height));
            context.DrawLine(guidePen, new Point(thirdWidth * 2, 0), new Point(thirdWidth * 2, viewport.Height));
            context.DrawLine(guidePen, new Point(0, thirdHeight), new Point(viewport.Width, thirdHeight));
            context.DrawLine(guidePen, new Point(0, thirdHeight * 2), new Point(viewport.Width, thirdHeight * 2));
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Source is null)
            return;

        _dragPointer = e.Pointer;
        _lastPosition = e.GetPosition(this);
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragPointer != e.Pointer)
            return;

        var position = e.GetPosition(this);
        var delta = position - _lastPosition;
        _lastPosition = position;

        var (overflowX, overflowY) = GetOverflow();
        if (overflowX > 0)
            OffsetX = Math.Clamp(OffsetX - delta.X / overflowX, 0, 1);
        if (overflowY > 0)
            OffsetY = Math.Clamp(OffsetY - delta.Y / overflowY, 0, 1);

        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_dragPointer != e.Pointer)
            return;

        _dragPointer = null;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    private Rect GetImageRect(Bitmap source)
    {
        var width = source.PixelSize.Width;
        var height = source.PixelSize.Height;
        var scale = Math.Max(Bounds.Width / width, Bounds.Height / height) *
                    (double.IsFinite(Zoom) ? Math.Clamp(Zoom, 1, 4) : 1);
        var imageWidth = width * scale;
        var imageHeight = height * scale;
        var (overflowX, overflowY) = GetOverflow(imageWidth, imageHeight);
        return new Rect(
            -overflowX * Math.Clamp(OffsetX, 0, 1),
            -overflowY * Math.Clamp(OffsetY, 0, 1),
            imageWidth,
            imageHeight);
    }

    private (double X, double Y) GetOverflow()
    {
        var source = Source;
        if (source is null || source.PixelSize.Width <= 0 || source.PixelSize.Height <= 0)
            return (0, 0);

        var scale = Math.Max(Bounds.Width / source.PixelSize.Width, Bounds.Height / source.PixelSize.Height) *
                    (double.IsFinite(Zoom) ? Math.Clamp(Zoom, 1, 4) : 1);
        return GetOverflow(source.PixelSize.Width * scale, source.PixelSize.Height * scale);
    }

    private (double X, double Y) GetOverflow(double imageWidth, double imageHeight) =>
        (Math.Max(0, imageWidth - Bounds.Width), Math.Max(0, imageHeight - Bounds.Height));
}
