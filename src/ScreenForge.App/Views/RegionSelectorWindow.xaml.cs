using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ScreenForge.Core.Configuration;

namespace ScreenForge.App.Views;

public partial class RegionSelectorWindow : Window
{
    private Point _startPoint;
    private bool _isDragging;

    public CaptureRegion? SelectedRegion { get; private set; }

    public RegionSelectorWindow()
    {
        InitializeComponent();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
        }
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        _startPoint = e.GetPosition(OverlayCanvas);
        _isDragging = true;
        SelectionBox.Visibility = Visibility.Visible;
        OverlayCanvas.CaptureMouse();
        UpdateSelection(_startPoint);
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging) return;
        UpdateSelection(e.GetPosition(OverlayCanvas));
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        OverlayCanvas.ReleaseMouseCapture();

        var end = e.GetPosition(OverlayCanvas);
        int x = (int)Math.Min(_startPoint.X, end.X);
        int y = (int)Math.Min(_startPoint.Y, end.Y);
        int w = (int)Math.Abs(end.X - _startPoint.X);
        int h = (int)Math.Abs(end.Y - _startPoint.Y);

        if (w >= 32 && h >= 32)
        {
            SelectedRegion = new CaptureRegion(x, y, w, h);
            DialogResult = true;
        }
        else
        {
            DialogResult = false;
        }
        Close();
    }

    private void UpdateSelection(Point current)
    {
        double x = Math.Min(_startPoint.X, current.X);
        double y = Math.Min(_startPoint.Y, current.Y);
        double w = Math.Abs(current.X - _startPoint.X);
        double h = Math.Abs(current.Y - _startPoint.Y);

        Canvas.SetLeft(SelectionBox, x);
        Canvas.SetTop(SelectionBox, y);
        SelectionBox.Width = w;
        SelectionBox.Height = h;
        SizeLabel.Text = $"{(int)w} × {(int)h}";
    }
}
