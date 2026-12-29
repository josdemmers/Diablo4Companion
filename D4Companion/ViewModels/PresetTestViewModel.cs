using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using D4Companion.Entities;
using D4Companion.Interfaces;
using D4Companion.Messages;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace D4Companion.ViewModels
{
    public class PresetTestViewModel : ObservableObject
    {
        private readonly ILogger _logger;
        private readonly ISettingsManager _settingsManager;
        private readonly IPresetTester _presetTester;

        private bool _isInitialized;
        private PresetTestScreenshotVM? _selectedScreenshot;
        private ImageSource? _image;
        private string _folder;
        private string _status = string.Empty;
        private int _imageWidth;
        private int _imageHeight;
        private int _loadVersion;
        // Minimum scores used for the current results.
        private (double, double, double, double, double) _analyzedThresholds;

        // Start of Constructors region

        #region Constructors

        public PresetTestViewModel(ILogger<PresetTestViewModel> logger, ISettingsManager settingsManager, IPresetTester presetTester)
        {
            // Init services
            _logger = logger;
            _settingsManager = settingsManager;
            _presetTester = presetTester;

            // Init messages
            WeakReferenceMessenger.Default.Register<SystemPresetChangedMessage>(this, HandleSystemPresetChangedMessage);

            // Init view commands
            SelectFolderCommand = new RelayCommand(SelectFolderExecute);
            ReloadCommand = new RelayCommand(LoadScreenshots);

            // Init
            _folder = Path.GetFullPath("Screenshots");
        }

        #endregion

        // Start of Properties region

        #region Properties

        public ObservableCollection<PresetTestScreenshotVM> Screenshots { get; } = new();
        public ObservableCollection<PresetTestIconVM> Icons { get; } = new();

        /// <summary>
        /// Best score of every template on the selected screenshot.
        /// </summary>
        public ISeries[] Series { get; private set; } = Array.Empty<ISeries>();
        public Axis[] XAxes { get; } = { new Axis { LabelsRotation = -45, MinStep = 1, ForceStepToMin = true, TextSize = 11 } };
        public Axis[] YAxes { get; } = { new Axis { Name = "Score", MinLimit = 0, MaxLimit = 1, Labeler = value => value.ToString("0.00") } };

        public RelayCommand SelectFolderCommand { get; }
        public RelayCommand ReloadCommand { get; }

        public string SystemPreset => _settingsManager.Settings.SelectedSystemPreset;

        public string Folder { get => _folder; private set => SetProperty(ref _folder, value); }
        public string Status { get => _status; private set => SetProperty(ref _status, value); }
        public ImageSource? Image { get => _image; private set => SetProperty(ref _image, value); }
        public int ImageWidth { get => _imageWidth; private set => SetProperty(ref _imageWidth, value); }
        public int ImageHeight { get => _imageHeight; private set => SetProperty(ref _imageHeight, value); }

        public PresetTestScreenshotVM? SelectedScreenshot
        {
            get => _selectedScreenshot;
            set
            {
                if (!SetProperty(ref _selectedScreenshot, value)) return;

                _ = LoadSelectedScreenshotAsync();
            }
        }

        #endregion

        // Start of Event handlers region

        #region Event handlers

        private void HandleSystemPresetChangedMessage(object recipient, SystemPresetChangedMessage message)
        {
            Application.Current?.Dispatcher?.Invoke(() =>
            {
                OnPropertyChanged(nameof(SystemPreset));
                foreach (var screenshot in Screenshots) CheckResolution(screenshot);
                _ = LoadSelectedScreenshotAsync();
            });
        }

        #endregion

        // Start of Methods region

        #region Methods

        /// <summary>
        /// Loads the screenshots the first time the view is shown. After that it only analyzes the
        /// selected screenshot again when a minimum score has been changed in the meantime.
        /// </summary>
        public void OnViewLoaded()
        {
            if (!_isInitialized)
            {
                _isInitialized = true;
                LoadScreenshots();
            }
            else if (_analyzedThresholds != GetThresholds())
            {
                _ = LoadSelectedScreenshotAsync();
            }
        }

        private (double, double, double, double, double) GetThresholds()
        {
            var settings = _settingsManager.Settings;
            return (settings.ThresholdScoreTooltip, settings.ThresholdScoreAffixLocation, settings.ThresholdScoreAspectLocation,
                settings.ThresholdScoreSocketLocation, settings.ThresholdScoreSplitterLocation);
        }

        private void LoadScreenshots()
        {
            Screenshots.Clear();
            foreach (string file in _presetTester.GetScreenshots(Folder))
            {
                var screenshot = new PresetTestScreenshotVM(file, ReadImageSize(file));
                CheckResolution(screenshot);
                Screenshots.Add(screenshot);
            }

            SelectedScreenshot = Screenshots.FirstOrDefault();
            if (SelectedScreenshot == null) Status = "No screenshots found";
        }

        private void CheckResolution(PresetTestScreenshotVM screenshot) => screenshot.CheckResolution(SystemPreset, _presetTester);

        private System.Drawing.Size ReadImageSize(string fileName)
        {
            try
            {
                // Only reads the header, not the pixels.
                using var stream = File.OpenRead(fileName);
                var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
                return new System.Drawing.Size(frame.PixelWidth, frame.PixelHeight);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to read {fileName}");
                return System.Drawing.Size.Empty;
            }
        }

        private async Task LoadSelectedScreenshotAsync()
        {
            var screenshot = SelectedScreenshot;
            int version = ++_loadVersion;
            _analyzedThresholds = GetThresholds();

            Image = null;
            Icons.Clear();
            UpdateChart(new List<PresetTestTemplateScore>());
            Status = string.Empty;
            if (screenshot == null) return;

            try
            {
                var (detection, image) = await Task.Run(() =>
                {
                    var result = _presetTester.Analyze(screenshot.FileName);
                    return (result, LoadImage(screenshot.FileName, result.Tooltip));
                });

                // Another screenshot has been selected in the meantime.
                if (version != _loadVersion) return;

                ImageWidth = image.PixelWidth;
                ImageHeight = image.PixelHeight;
                Image = image;

                int left = detection.Tooltip.IsEmpty ? 0 : detection.Tooltip.X;
                foreach (var icon in detection.Icons) Icons.Add(new PresetTestIconVM(icon, icon.X - left));
                UpdateChart(detection.TemplateScores);

                Status = detection.Tooltip.IsEmpty ? $"No tooltip found on {screenshot.Name}" : $"{detection.Icons.Count} icons found";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to analyze {screenshot.FileName}");
                if (version == _loadVersion) Status = ex.Message;
            }
        }

        private static BitmapSource LoadImage(string fileName, System.Drawing.Rectangle tooltip)
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(Path.GetFullPath(fileName));
            bitmap.EndInit();

            BitmapSource result = tooltip.IsEmpty ? bitmap :
                new CroppedBitmap(bitmap, new Int32Rect(tooltip.X, tooltip.Y, tooltip.Width, tooltip.Height));
            result.Freeze();
            return result;
        }

        /// <summary>
        /// One bar per template, colored by icon type, with a line at the minimum score.
        /// </summary>
        private void UpdateChart(List<PresetTestTemplateScore> scores)
        {
            XAxes[0].Labels = scores.Select(s => Path.GetFileNameWithoutExtension(s.Template).Replace("dot-", string.Empty)).ToArray();

            // Half a position on both sides, so the bars and the minimum score line fill the whole axis.
            XAxes[0].MinLimit = scores.Count > 0 ? -0.5 : null;
            XAxes[0].MaxLimit = scores.Count > 0 ? scores.Count - 0.5 : null;

            var series = scores
                .Select((score, index) => (score, index))
                .GroupBy(s => s.score.Type)
                .Select(group => (ISeries)new ColumnSeries<ObservablePoint>
                {
                    Name = group.Key.ToString(),
                    Values = group.Select(s => new ObservablePoint(s.index, s.score.Score)).ToArray(),
                    Fill = new SolidColorPaint(GetColor(group.Key)),
                    // Every position has only one bar, so the types don't have to share the width.
                    IgnoresBarPosition = true
                })
                .ToList();

            if (scores.Count > 0)
            {
                series.Add(new LineSeries<ObservablePoint>
                {
                    Name = "Minimum score",
                    // Two points per template give a flat step for each, from edge to edge.
                    Values = scores.SelectMany((score, index) => new[]
                    {
                        new ObservablePoint(index - 0.5, score.MinimumScore),
                        new ObservablePoint(index + 0.5, score.MinimumScore)
                    }).ToArray(),
                    // The tooltip is meant for the bars.
                    IsHoverable = false,
                    Stroke = new SolidColorPaint(SKColors.Gray, 2),
                    Fill = null,
                    GeometryFill = null,
                    GeometryStroke = null,
                    LineSmoothness = 0
                });
            }

            Series = series.ToArray();
            OnPropertyChanged(nameof(Series));
        }

        // Same colors as the boxes on the screenshot.
        private static SKColor GetColor(PresetTestIconType type) => type switch
        {
            PresetTestIconType.Affix => SKColor.Parse("#EF4444"),
            PresetTestIconType.Aspect => SKColor.Parse("#38BDF8"),
            PresetTestIconType.Splitter => SKColor.Parse("#FBBF24"),
            PresetTestIconType.Socket => SKColor.Parse("#A78BFA"),
            _ => SKColor.Parse("#A3E635")
        };

        private void SelectFolderExecute()
        {
            var dialog = new OpenFolderDialog { InitialDirectory = Folder };
            if (dialog.ShowDialog() != true) return;

            Folder = dialog.FolderName;
            LoadScreenshots();
        }

        #endregion
    }

    public class PresetTestScreenshotVM : ObservableObject
    {
        private bool _isResolutionMismatch;
        private readonly System.Drawing.Size _size;

        public PresetTestScreenshotVM(string fileName, System.Drawing.Size size)
        {
            _size = size;
            FileName = fileName;
        }

        public string FileName { get; }
        public string Name => Path.GetFileName(FileName);
        public string Resolution => $"{_size.Width} x {_size.Height}";
        public bool IsResolutionMismatch { get => _isResolutionMismatch; private set => SetProperty(ref _isResolutionMismatch, value); }

        public void CheckResolution(string systemPreset, IPresetTester presetTester)
        {
            IsResolutionMismatch = !_size.IsEmpty && !presetTester.IsResolutionMatch(systemPreset, _size.Height);
        }
    }

    public class PresetTestIconVM
    {
        public PresetTestIconVM(PresetTestIcon icon, int left)
        {
            Type = icon.Type;
            Description = $"{icon.Template} {icon.Score:0.000}";
            Left = left;
            Top = icon.Y;
            Width = icon.Width;
            Height = icon.Height;
        }

        public PresetTestIconType Type { get; }
        public string Description { get; }
        public int Left { get; }
        public int Top { get; }
        public int Width { get; }
        public int Height { get; }
    }
}
