using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.Manager;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Rightpad.Face.Preview.Tests")]

namespace Rightpad.Face.Preview;

// One view owns one preview subscription. No dispatcher callbacks are posted by
// the worker. When the dispatcher resumes it pulls at most one current picture.
public sealed class PreviewSurface : FrameworkElement, IDisposable
{
    private readonly WorkerRun owner;
    private readonly byte[] pixels = new byte[PreviewStamp.Bytes];
    private readonly WriteableBitmap bitmap = new(PreviewStamp.Width,PreviewStamp.Height,
        96,96,PixelFormats.Bgr32,null);
    private CancellationTokenSource? subscription;
    private Window? host;
    private bool requestedVisible;
    private PreviewStamp? pending, painted, pressed;
    private bool disposed;
    private static readonly Pen Border = new(Brushes.Orange,2);
    public PreviewStamp? Painted => painted != null && owner.Showing(painted) ? painted : null;

    public PreviewSurface(WorkerRun owner)
    {
        if (owner.Preview is not { } preview) throw new ArgumentException("Requires preview source",nameof(owner));
        requestedVisible = preview.Options.Visible;
        this.owner = owner;
        Loaded += VisibilityChanged;
        Unloaded += VisibilityChanged;
        IsVisibleChanged += (_,_) => FollowVisibility();
        RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.LowQuality);
    }

    // Never enqueue more than one UI operation. Arrival is paced at the source.
    // The optional renderer lets a detached STA visual use the identical pump.
    internal async Task Follow(CancellationToken token, Action? render = null)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                await owner.WaitForPreviewAsync(token).ConfigureAwait(false);
                bool live = await Dispatcher.InvokeAsync(() =>
                {
                    if (disposed || token.IsCancellationRequested) return false;
                    Refresh();
                    if (!owner.State.Active || owner.Preview?.Fault != PreviewFault.None)
                    {
                        Clear();
                        return false;
                    }
                    render?.Invoke();
                    return true;
                }, DispatcherPriority.Background,token).Task.ConfigureAwait(false);
                if (!live) return;
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || Dispatcher.HasShutdownStarted) { }
    }

    private void Unsubscribe()
    {
        subscription?.Cancel();
        subscription?.Dispose();
        subscription = null;
    }
    private void VisibilityChanged(object sender, RoutedEventArgs args)
    {
        if (disposed) return;
        if (host != null) host.StateChanged -= HostStateChanged;
        host = IsLoaded ? Window.GetWindow(this) : null;
        if (host != null) host.StateChanged += HostStateChanged;
        FollowVisibility();
    }
    private void HostStateChanged(object? sender, EventArgs e) => FollowVisibility();
    internal static bool CanDisplay(bool loaded, bool visible, WindowState? state) =>
        loaded && visible && state != WindowState.Minimized;

    private void FollowVisibility()
    {
        if (!disposed && owner.Preview is { } p)
            Apply(p.Options with { Visible = requestedVisible && CanDisplay(IsLoaded,IsVisible,host?.WindowState) });
    }

    public bool Configure(PreviewOptions options)
    {
        VerifyAccess();
        // Window visibility must not permanently undo a deliberate hide.
        bool visible = options.Visible && (host == null || CanDisplay(IsLoaded,IsVisible,host.WindowState));
        if (!Apply(options with { Visible = visible })) return false;
        requestedVisible = options.Visible;
        return true;
    }

    private bool Apply(PreviewOptions options)
    {
        if (disposed || owner.Preview is not { } p || !owner.SetPreview(p.Revision,options)) return false;
        if (p.Options != options) Clear();
        if (!IsLoaded || !IsVisible || !options.Enabled || !options.Visible) Unsubscribe();
        else if (subscription == null)
        {
            subscription = new();
            _ = Follow(subscription.Token);
        }
        return true;
    }

    private void Clear()
    {
        owner.ClearPresentation();
        pending = painted = pressed = null;
        Array.Clear(pixels);
        bitmap.WritePixels(new Int32Rect(0,0,bitmap.PixelWidth,bitmap.PixelHeight),pixels,PreviewStamp.Stride,0);
        InvalidateVisual();
    }

    public void Refresh()
    {
        VerifyAccess();
        if (disposed) return;
        if (owner.CopyPreview(pixels) is { } next)
        {
            bitmap.WritePixels(new Int32Rect(0,0,bitmap.PixelWidth,bitmap.PixelHeight),pixels,PreviewStamp.Stride,0);
            pending = next;
            InvalidateVisual();
        }
        else if (painted != null && !owner.Showing(painted)) Clear();
    }

    public Rect ImageBounds
    {
        get
        {
            double scale = Math.Min(RenderSize.Width / PreviewStamp.Width, RenderSize.Height / PreviewStamp.Height);
            double width = PreviewStamp.Width * scale, height = PreviewStamp.Height * scale;
            return new Rect((RenderSize.Width-width)/2,(RenderSize.Height-height)/2,width,height);
        }
    }

    // Normalize in the original unmirrored coordinate system, excluding letterbox bars.
    public Point? Original(Point cursor)
    {
        var b = ImageBounds;
        if (Painted is not { } frame || b.Width <= 0 || b.Height <= 0 || !b.Contains(cursor)) return null;
        double x = (cursor.X - b.Left) / b.Width;
        return new Point(frame.Mirror ? 1-x : x,(cursor.Y-b.Top)/b.Height);
    }

    public bool BeginConfirmation()
    {
        VerifyAccess();
        pressed = Painted;
        return pressed != null && owner.PressPreview(pressed);
    }

    public bool EndConfirmation()
    {
        VerifyAccess();
        var original = pressed;
        pressed = null;
        return original != null && Painted != null && owner.ConfirmPreview(original);
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Black,null,new Rect(RenderSize));
        var b = ImageBounds;
        if (disposed || pending == null || b.Width <= 0 || b.Height <= 0 || !owner.Present(pending))
        {
            owner.ClearPresentation();
            painted = pressed = null;
            return;
        }
        painted = pending;
        if (painted.Mirror) dc.PushTransform(new ScaleTransform(-1,1,RenderSize.Width/2,0));
        dc.DrawImage(bitmap,b);
        Point P(double x,double y) => new(b.Left+x*b.Width,b.Top+y*b.Height);
        var a = painted.Area;
        dc.DrawRectangle(null,Border,new Rect(P(a.X0,a.Y0),P(a.X1,a.Y1)));
        if (painted.Anchor is { } anchor)
            dc.DrawEllipse(null,Border,P(anchor.X,anchor.Y),6,6);
        if (painted.Mirror) dc.Pop();
        if (painted.Reading is { } reading) DrawObservation(dc,b,reading);
    }

    // Use the reading attached to this painting, never the worker's newer state.
    // Draw after restoring the transform so anatomical labels never reverse.
    internal static string Caption(ObservationReading reading)
    {
        if (reading.Source == EvidenceSource.Model)
            return "只观察 · 原版模型 · 合成图\n未检测到人脸";
        static string Value(double? value, SignalQuality quality) => quality switch
        {
            SignalQuality.Available when value.HasValue => $"{value:0.#}%",
            SignalQuality.Unreliable => "看不清",
            SignalQuality.Conflict => "矛盾",
            _ => "缺失"
        };
        var s = reading.Signals;
        return "只观察 · 构造信号\n" +
            $"左眼 {Value(s.LeftEye,reading.Eyes)}    右眼 {Value(s.RightEye,reading.Eyes)}    双眉 {Value(s.Brows,reading.Brows)}\n" +
            $"下巴左 {Value(s.JawLeft,reading.Jaw)}    下巴右 {Value(s.JawRight,reading.Jaw)}";
    }

    private void DrawObservation(DrawingContext dc, Rect bounds, ObservationReading reading)
    {
        var text = new FormattedText(Caption(reading),System.Globalization.CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),Math.Min(19,bounds.Width/26),
            Brushes.White,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        var y = bounds.Bottom-text.Height-12;
        dc.DrawRectangle(Brushes.Black,null,new Rect(bounds.Left,y,bounds.Width,text.Height+12));
        dc.DrawText(text,new Point(bounds.Left+8,y+6));
    }

    public void Dispose()
    {
        VerifyAccess();
        if (disposed) return;
        if (owner.Preview is { } p) owner.SetPreview(p.Revision,p.Options with { Visible = false });
        disposed = true;
        if (host != null) host.StateChanged -= HostStateChanged;
        host = null;
        Unsubscribe();
        Clear();
    }
}
