using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace StickyNotes.App.Screenshot;

public partial class ScreenshotOverlay : Window
{
    private readonly BitmapSource _screen;
    private Point _origin;
    private Rect _current;
    private bool _dragging;

    public ScreenshotOverlay(BitmapSource screen)
    {
        InitializeComponent();

        _screen = screen;
        Backdrop.Source = screen;

        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;

        PreviewMouseLeftButtonDown += OnMouseDown;
        PreviewMouseMove += OnMouseMove;
        PreviewMouseLeftButtonUp += OnMouseUp;
        PreviewKeyDown += OnKeyDown;

        Loaded += (_, _) =>
        {
            Activate();
            Focus();
        };
    }

    /// <summary>用户框选的图像；取消时为 null。</summary>
    public BitmapSource? SelectedImage { get; private set; }

    private double ScaleX => PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1d;

    private double ScaleY => PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M22 ?? 1d;

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        _origin = e.GetPosition(this);
        _dragging = true;
        Selection.Visibility = Visibility.Visible;
        UpdateSelection(_origin);
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        UpdateSelection(e.GetPosition(this));
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        _dragging = false;

        if (_current.Width < 4 || _current.Height < 4)
        {
            DialogResult = false;
            Close();
            return;
        }

        SelectedImage = Crop(_current);
        DialogResult = true;
        Close();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
        }
    }

    private void UpdateSelection(Point point)
    {
        _current = new Rect(
            Math.Min(_origin.X, point.X),
            Math.Min(_origin.Y, point.Y),
            Math.Abs(point.X - _origin.X),
            Math.Abs(point.Y - _origin.Y));

        Canvas.SetLeft(Selection, _current.X);
        Canvas.SetTop(Selection, _current.Y);
        Selection.Width = _current.Width;
        Selection.Height = _current.Height;

        // 选区内显示原亮度：用同一张截图按相对坐标裁出视口
        if (_current.Width > 0 && _current.Height > 0 && ActualWidth > 0 && ActualHeight > 0)
        {
            var brush = new ImageBrush(_screen) { Stretch = Stretch.Fill };
            brush.ViewboxUnits = BrushMappingMode.RelativeToBoundingBox;
            brush.Viewbox = new Rect(
                _current.X / ActualWidth,
                _current.Y / ActualHeight,
                _current.Width / ActualWidth,
                _current.Height / ActualHeight);
            Selection.Fill = brush;
        }

        HintText.Text = $"{Math.Round(_current.Width * ScaleX)} × {Math.Round(_current.Height * ScaleY)} px";
    }

    private BitmapSource? Crop(Rect rect)
    {
        var x = (int)Math.Round(rect.X * ScaleX);
        var y = (int)Math.Round(rect.Y * ScaleY);
        var width = (int)Math.Round(rect.Width * ScaleX);
        var height = (int)Math.Round(rect.Height * ScaleY);

        x = Math.Clamp(x, 0, Math.Max(_screen.PixelWidth - 1, 0));
        y = Math.Clamp(y, 0, Math.Max(_screen.PixelHeight - 1, 0));
        width = Math.Clamp(width, 1, _screen.PixelWidth - x);
        height = Math.Clamp(height, 1, _screen.PixelHeight - y);

        return new CroppedBitmap(_screen, new Int32Rect(x, y, width, height));
    }
}
