using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using D4Companion.Messages;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Media.Imaging;
using Windows.Win32.Foundation;

namespace D4Companion.ViewModels
{
    public class DebugScreenWindowViewModel : ObservableObject
    {
        private static readonly string[] SupportedExtensions = [".png", ".jpg", ".jpeg", ".bmp"];

        private static string? _lastDirectory = null;

        private readonly ILogger _logger;

        private HWND _handle = HWND.Null;
        private BitmapSource? _imageSource = null;
        private string? _imagePath = null;

        // Start of Constructors region

        #region Constructors

        public DebugScreenWindowViewModel(ILogger<DebugScreenWindowViewModel> logger)
        {
            // Init services
            _logger = logger;

            // Init messages
            WeakReferenceMessenger.Default.Register<DebugScreenCloseRequestMessage>(this, HandleDebugScreenCloseRequestMessage);
        }

        #endregion

        // Start of Events region

        #region Events

        public event EventHandler? CloseRequest;
        public event EventHandler? ImageChanged;

        #endregion

        // Start of Properties region

        #region Properties

        public HWND Handle
        {
            get => _handle;
            set
            {
                _handle = value;
                PublishDebugScreenChanged();
            }
        }

        public bool HasImage => ImageSource != null;

        public string ImageInfo => ImageSource == null || ImagePath == null
            ? string.Empty
            : $"{Path.GetFileName(ImagePath)} ({ImageSource.PixelWidth}x{ImageSource.PixelHeight})";

        public string? ImagePath
        {
            get => _imagePath;
            private set => SetProperty(ref _imagePath, value);
        }

        public BitmapSource? ImageSource
        {
            get => _imageSource;
            private set
            {
                if (SetProperty(ref _imageSource, value))
                {
                    OnPropertyChanged(nameof(HasImage));
                }
            }
        }

        #endregion

        // Start of Event handlers region

        #region Event handlers

        private void HandleDebugScreenCloseRequestMessage(object recipient, DebugScreenCloseRequestMessage message)
        {
            CloseRequest?.Invoke(this, EventArgs.Empty);
        }

        #endregion

        // Start of Methods region

        #region Methods

        public void Closed()
        {
            WeakReferenceMessenger.Default.UnregisterAll(this);

            _handle = HWND.Null;
            PublishDebugScreenChanged();
        }

        public static bool IsSupportedImage(string path)
        {
            return SupportedExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());
        }

        public void LoadImage(string path)
        {
            try
            {
                // OnLoad reads the whole file and closes it, so the image can still be replaced or deleted.
                var bitmapImage = new BitmapImage();
                bitmapImage.BeginInit();
                bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                bitmapImage.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                bitmapImage.UriSource = new Uri(Path.GetFullPath(path));
                bitmapImage.EndInit();
                bitmapImage.Freeze();

                ImagePath = Path.GetFullPath(path);
                ImageSource = bitmapImage;
                OnPropertyChanged(nameof(ImageInfo));
                _lastDirectory = Path.GetDirectoryName(ImagePath);

                ImageChanged?.Invoke(this, EventArgs.Empty);
                PublishDebugScreenChanged();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"{MethodBase.GetCurrentMethod()?.Name}: {path}");
                WeakReferenceMessenger.Default.Send(new ErrorOccurredMessage(new ErrorOccurredMessageParams
                {
                    Message = $"Failed to load image: {Path.GetFileName(path)}"
                }));
            }
        }

        public void LoadImageFromDialog()
        {
            var openFileDialog = new OpenFileDialog
            {
                Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|All files (*.*)|*.*"
            };

            string initialDirectory = _lastDirectory ?? Path.GetFullPath("Screenshots");
            if (Directory.Exists(initialDirectory))
            {
                openFileDialog.InitialDirectory = initialDirectory;
            }

            if (openFileDialog.ShowDialog() == true)
            {
                LoadImage(openFileDialog.FileName);
            }
        }

        public void LoadNextImage()
        {
            LoadSiblingImage(1);
        }

        public void LoadPreviousImage()
        {
            LoadSiblingImage(-1);
        }

        private void LoadSiblingImage(int step)
        {
            if (ImagePath == null) return;

            string? directory = Path.GetDirectoryName(ImagePath);
            if (directory == null || !Directory.Exists(directory)) return;

            var images = Directory.EnumerateFiles(directory)
                .Where(IsSupportedImage)
                .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (images.Count == 0) return;

            int index = images.FindIndex(file => file.Equals(ImagePath, StringComparison.OrdinalIgnoreCase));
            int nextIndex = index < 0 ? 0 : (index + step + images.Count) % images.Count;

            LoadImage(images[nextIndex]);
        }

        private void PublishDebugScreenChanged()
        {
            // Only hand the window to the screen capture once an image is loaded.
            // Until then there is nothing to scan, and capture keeps looking for Diablo IV.
            WeakReferenceMessenger.Default.Send(new DebugScreenChangedMessage(new DebugScreenChangedMessageParams
            {
                WindowHandle = ImageSource != null ? _handle : HWND.Null,
                ImagePath = _imagePath
            }));
        }

        #endregion
    }
}
