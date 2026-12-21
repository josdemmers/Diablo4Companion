using D4Companion.Helpers;
using D4Companion.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Windows.Win32.Foundation;

namespace D4Companion.Views
{
    /// <summary>
    /// Borderless window that shows a screenshot at one image pixel per screen pixel.
    /// While open, the screen capture uses this window instead of the Diablo IV window.
    /// </summary>
    public partial class DebugScreenWindow : Window
    {
        // Work area of the monitor the window is placed on, in device independent units.
        private Rect _workArea = Rect.Empty;

        #region Constructors

        public DebugScreenWindow()
        {
            DataContext = App.Current.Services.GetRequiredService<DebugScreenWindowViewModel>();
            InitializeComponent();

            ViewModel.CloseRequest += ViewModel_CloseRequest;
            ViewModel.ImageChanged += ViewModel_ImageChanged;
        }

        #endregion

        #region Properties

        public DebugScreenWindowViewModel ViewModel => (DebugScreenWindowViewModel)DataContext;

        #endregion

        #region Event handlers

        private void ViewModel_CloseRequest(object? sender, EventArgs e)
        {
            Close();
        }

        private void ViewModel_ImageChanged(object? sender, EventArgs e)
        {
            UpdateWindowSize(resetScroll: true);
        }

        private void Window_Closed(object? sender, EventArgs e)
        {
            ViewModel.CloseRequest -= ViewModel_CloseRequest;
            ViewModel.ImageChanged -= ViewModel_ImageChanged;
            ViewModel.Closed();
        }

        private void Window_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = GetDroppedImage(e) != null ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void Window_Drop(object sender, DragEventArgs e)
        {
            string? file = GetDroppedImage(e);
            if (file != null)
            {
                ViewModel.LoadImage(file);
            }
        }

        private void Window_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // The window has no title bar: drag it with the left mouse button.
            // Preview event, because the ScrollViewer marks left clicks as handled. Clicks on the scrollbars still scroll.
            if (e.ButtonState != MouseButtonState.Pressed) return;
            if (IsInsideScrollBar(e.OriginalSource as DependencyObject)) return;

            DragMove();

            // The window may now be on another monitor with a different work area.
            UpdateWorkArea(new WindowInteropHelper(this).Handle);
            UpdateWindowSize(resetScroll: false);
        }

        private void Window_SourceInitialized(object? sender, EventArgs e)
        {
            // Place the window at the top-left of the work area of the monitor the main window is on.
            var mainWindow = Application.Current.MainWindow;
            var referenceHandle = mainWindow != null && !ReferenceEquals(mainWindow, this)
                ? new WindowInteropHelper(mainWindow).Handle
                : new WindowInteropHelper(this).Handle;

            UpdateWorkArea(referenceHandle);
            Left = _workArea.Left;
            Top = _workArea.Top;
            UpdateWindowSize(resetScroll: true);

            ViewModel.Handle = (HWND)new WindowInteropHelper(this).Handle;
        }

        #endregion

        #region Methods

        private static bool IsInsideScrollBar(DependencyObject? element)
        {
            while (element != null)
            {
                if (element is ScrollBar) return true;
                element = element is Visual || element is System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(element)
                    : LogicalTreeHelper.GetParent(element);
            }

            return false;
        }

        private static string? GetDroppedImage(DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return null;

            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            return files?.FirstOrDefault(DebugScreenWindowViewModel.IsSupportedImage);
        }

        private void UpdateWorkArea(nint referenceHandle)
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            // Work area in screen pixels (the app is per-monitor DPI aware, see app.manifest); converted with this window's DPI below.
            RECT? workArea = ScreenCapture.GetMonitorWorkArea((HWND)referenceHandle);
            _workArea = workArea.HasValue
                ? new Rect(
                    workArea.Value.left / dpi.DpiScaleX,
                    workArea.Value.top / dpi.DpiScaleY,
                    (workArea.Value.right - workArea.Value.left) / dpi.DpiScaleX,
                    (workArea.Value.bottom - workArea.Value.top) / dpi.DpiScaleY)
                : SystemParameters.WorkArea;
        }

        private void UpdateWindowSize(bool resetScroll)
        {
            var imageSource = ViewModel.ImageSource;
            if (imageSource == null || _workArea.IsEmpty) return;

            // One image pixel per screen pixel, independent of the DPI stored in the image file.
            var dpi = VisualTreeHelper.GetDpi(this);
            double imageWidth = imageSource.PixelWidth / dpi.DpiScaleX;
            double imageHeight = imageSource.PixelHeight / dpi.DpiScaleY;
            DebugImage.Width = imageWidth;
            DebugImage.Height = imageHeight;

            // Images larger than the work area get scrollbars. Only the visible part is captured.
            bool needsHorizontalScrollBar = imageWidth > _workArea.Width;
            bool needsVerticalScrollBar = imageHeight > _workArea.Height;
            double width = imageWidth + (needsVerticalScrollBar ? SystemParameters.VerticalScrollBarWidth : 0);
            double height = imageHeight + (needsHorizontalScrollBar ? SystemParameters.HorizontalScrollBarHeight : 0);

            Width = Math.Min(width, _workArea.Width);
            Height = Math.Min(height, _workArea.Height);

            if (resetScroll)
            {
                ImageScrollViewer.ScrollToHome();
                ImageScrollViewer.ScrollToLeftEnd();
            }
        }

        #endregion
    }
}
