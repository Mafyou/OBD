namespace OBD.Mobile.Views;

/// <summary>
/// A picture that two fingers pinch to zoom (up to five times), one finger moves once zoomed, and a double tap zooms
/// in on, or brings back whole. Nothing leaves the phone: it only shows the file it is given.
/// </summary>
public sealed class ZoomImage : ContentView
{
    private const double MaxScale = 5, TapScale = 2.5;

    private static readonly TimeSpan Back = TimeSpan.FromMilliseconds(180);

    private readonly Image _image;
    private double _startScale = 1;
    private double _x;
    private double _y;

    public ZoomImage(ImageSource source)
    {
        _image = new Image { Source = source, Aspect = Aspect.AspectFit, AnchorX = 0, AnchorY = 0 };
        Content = _image;
        IsClippedToBounds = true;

        var pinch = new PinchGestureRecognizer();
        pinch.PinchUpdated += OnPinch;
        var pan = new PanGestureRecognizer { TouchPoints = 1 };
        pan.PanUpdated += OnPan;
        var twice = new TapGestureRecognizer { NumberOfTapsRequired = 2 };
        twice.Tapped += OnTwice;
        GestureRecognizers.Add(pinch);
        GestureRecognizers.Add(pan);
        GestureRecognizers.Add(twice);
    }

    /// <summary>Whether the picture is zoomed in.</summary>
    public bool IsZoomed => _image.Scale > 1.01;

    // The point between the fingers stays under them while the picture grows or shrinks
    private void OnPinch(object? sender, PinchGestureUpdatedEventArgs e)
    {
        switch (e.Status)
        {
            case GestureStatus.Started:
                _startScale = _image.Scale;
                break;
            case GestureStatus.Running when Width > 0 && Height > 0:
                var scale = Math.Clamp(_image.Scale + ((e.Scale - 1) * _startScale), 1, MaxScale);
                var originX = e.ScaleOrigin.X * Width;
                var originY = e.ScaleOrigin.Y * Height;
                var ratio = scale / _image.Scale;
                Place(originX - ((originX - _image.TranslationX) * ratio), originY - ((originY - _image.TranslationY) * ratio), scale);
                break;
            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                (_x, _y) = (_image.TranslationX, _image.TranslationY);
                break;
        }
    }

    // Zoomed in, the picture moves under the finger, never past its edges
    private void OnPan(object? sender, PanUpdatedEventArgs e)
    {
        if (!IsZoomed)
        {
            return;
        }

        switch (e.StatusType)
        {
            case GestureStatus.Running:
                Place(_x + e.TotalX, _y + e.TotalY, _image.Scale);
                break;
            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                (_x, _y) = (_image.TranslationX, _image.TranslationY);
                break;
        }
    }

    private async void OnTwice(object? sender, TappedEventArgs e)
    {
        if (IsZoomed)
        {
            await Task.WhenAll(_image.ScaleToAsync(1, (uint)Back.TotalMilliseconds, Easing.CubicOut), _image.TranslateToAsync(0, 0, (uint)Back.TotalMilliseconds, Easing.CubicOut));
            (_x, _y) = (0, 0);
            return;
        }

        // Zoomed in on the point tapped
        var point = e.GetPosition(this) ?? new Point(Width / 2, Height / 2);
        var (x, y) = Clamped(point.X - (point.X * TapScale), point.Y - (point.Y * TapScale), TapScale);
        await Task.WhenAll(_image.ScaleToAsync(TapScale, (uint)Back.TotalMilliseconds, Easing.CubicOut), _image.TranslateToAsync(x, y, (uint)Back.TotalMilliseconds, Easing.CubicOut));
        (_x, _y) = (x, y);
    }

    private void Place(double x, double y, double scale)
    {
        var (clampedX, clampedY) = Clamped(x, y, scale);
        _image.Scale = scale;
        _image.TranslationX = clampedX;
        _image.TranslationY = clampedY;
    }

    // Anchored at its top left, a picture grown by scale moves between 0 and what it grew by
    private (double X, double Y) Clamped(double x, double y, double scale) =>
        (Math.Clamp(x, -Width * (scale - 1), 0), Math.Clamp(y, -Height * (scale - 1), 0));
}
