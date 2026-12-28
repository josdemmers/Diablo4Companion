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
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace D4Companion.ViewModels
{
    public class OptimizerViewModel : ObservableObject
    {
        private readonly ILogger _logger;
        private readonly ISettingsManager _settingsManager;
        private readonly IPresetOptimizer _presetOptimizer;

        private CancellationTokenSource? _sweep;
        private OptimizerAnnotation _annotation = new();
        private OptimizerDetection _detection = new();
        private bool _isInitialized;
        private OptimizerRecommendation? _recommendation;
        private List<OptimizerSweepResult> _results = new();
        private OptimizerIconType _chartIconType = OptimizerIconType.Affix;
        private OptimizerScreenshotVM? _selectedScreenshot;
        private ImageSource? _image;
        private OptimizerIconType _addIconType = OptimizerIconType.Affix;
        private string _folder;
        private string _status = string.Empty;
        private double _progress;
        // A logarithmic scale has no zero, lower values are drawn at this value.
        private const double LogMinimum = 0.001;
        private double _chartMaximum = 0.10;
        private int _minimum = 30;
        private int _maximum = 150;
        private int _step = 5;
        private int _detectThreshold;
        private int _imageWidth;
        private int _imageHeight;
        private int _loadVersion;
        // Left edge of the shown tooltip in screenshot pixels.
        private int _imageOffsetX;

        // Start of Constructors region

        #region Constructors

        public OptimizerViewModel(ILogger<OptimizerViewModel> logger, ISettingsManager settingsManager, IPresetOptimizer presetOptimizer)
        {
            // Init services
            _logger = logger;
            _settingsManager = settingsManager;
            _presetOptimizer = presetOptimizer;

            // Init messages
            WeakReferenceMessenger.Default.Register<SystemPresetChangedMessage>(this, HandleSystemPresetChangedMessage);

            // Init view commands
            SelectFolderCommand = new RelayCommand(SelectFolderExecute, () => !IsRunning);
            ReloadCommand = new RelayCommand(LoadScreenshots, () => !IsRunning);
            DetectCommand = new AsyncRelayCommand(DetectExecute, () => SelectedScreenshot != null && !IsRunning);
            RunCommand = new AsyncRelayCommand(RunExecute, () => !IsRunning && Screenshots.Any(s => s.IsVerified));
            CancelCommand = new RelayCommand(() => _sweep?.Cancel(), () => IsRunning);
            ApplyCommand = new RelayCommand(ApplyExecute, () => _recommendation != null && !IsRunning);

            // Init
            _folder = Path.GetFullPath("Screenshots");
            _detectThreshold = _settingsManager.Settings.ThresholdMin;
        }

        #endregion

        // Start of Properties region

        #region Properties

        public ObservableCollection<OptimizerScreenshotVM> Screenshots { get; } = new();
        public ObservableCollection<OptimizerIconVM> Icons { get; } = new();
        public IReadOnlyList<OptimizerIconType> IconTypes { get; } = Enum.GetValues<OptimizerIconType>();

        public ISeries[] Series { get; private set; } = Array.Empty<ISeries>();
        public ISeries[] LogSeries { get; private set; } = Array.Empty<ISeries>();
        // The chart's own legend does not fit this many lines, so it is a separate list.
        public List<OptimizerLegendItem> Legend { get; private set; } = new();
        // Each chart needs its own axis objects.
        public Axis[] XAxes { get; } = { new Axis { Name = "Brightness Threshold", MinStep = 1 } };
        public Axis[] YAxes { get; } = { new Axis { Name = "Similarity (linear)", MinLimit = 0, MaxLimit = 0.10, Labeler = value => value.ToString("0.00") } };
        public Axis[] LogXAxes { get; } = { new Axis { Name = "Brightness Threshold", MinStep = 1 } };
        // The values are plotted as their base 10 logarithm.
        public Axis[] LogYAxes { get; } =
        {
            new Axis
            {
                Name = "Similarity (logarithmic)", MinLimit = Math.Log10(LogMinimum), MaxLimit = 0, MinStep = 1, ForceStepToMin = true,
                Labeler = value => Math.Pow(10, value).ToString("0.###")
            }
        };

        /// <summary>
        /// Top of the linear chart.
        /// </summary>
        public double ChartMaximum
        {
            get => _chartMaximum;
            set
            {
                if (SetProperty(ref _chartMaximum, value)) YAxes[0].MaxLimit = value;
            }
        }

        public RelayCommand SelectFolderCommand { get; }
        public RelayCommand ReloadCommand { get; }
        public AsyncRelayCommand DetectCommand { get; }
        public AsyncRelayCommand RunCommand { get; }
        public RelayCommand CancelCommand { get; }
        public RelayCommand ApplyCommand { get; }

        public string SystemPreset => _settingsManager.Settings.SelectedSystemPreset;
        public bool IsRunning => _sweep != null;

        public string Folder { get => _folder; private set => SetProperty(ref _folder, value); }
        public string Status { get => _status; private set => SetProperty(ref _status, value); }
        public double Progress { get => _progress; private set => SetProperty(ref _progress, value); }
        public int Minimum { get => _minimum; set => SetProperty(ref _minimum, value); }
        public int Maximum { get => _maximum; set => SetProperty(ref _maximum, value); }
        public int Step { get => _step; set => SetProperty(ref _step, value); }
        public int DetectThreshold { get => _detectThreshold; set => SetProperty(ref _detectThreshold, value); }
        public ImageSource? Image { get => _image; private set => SetProperty(ref _image, value); }
        public int ImageWidth { get => _imageWidth; private set => SetProperty(ref _imageWidth, value); }
        public int ImageHeight { get => _imageHeight; private set => SetProperty(ref _imageHeight, value); }
        public OptimizerIconType AddIconType { get => _addIconType; set => SetProperty(ref _addIconType, value); }

        /// <summary>
        /// The chart shows the templates of one icon type.
        /// </summary>
        public OptimizerIconType ChartIconType
        {
            get => _chartIconType;
            set
            {
                if (SetProperty(ref _chartIconType, value)) UpdateChart();
            }
        }

        public OptimizerScreenshotVM? SelectedScreenshot
        {
            get => _selectedScreenshot;
            set
            {
                if (!SetProperty(ref _selectedScreenshot, value)) return;

                OnPropertyChanged(nameof(IsVerified));
                DetectCommand.NotifyCanExecuteChanged();
                _ = LoadSelectedScreenshotAsync();
            }
        }

        /// <summary>
        /// Only verified screenshots are used by the sweep.
        /// </summary>
        public bool IsVerified
        {
            get => SelectedScreenshot?.IsVerified ?? false;
            set
            {
                if (SelectedScreenshot == null || IsRunning) return;

                SelectedScreenshot.IsVerified = value;
                SaveAnnotation();
                OnPropertyChanged(nameof(IsVerified));
                RunCommand.NotifyCanExecuteChanged();
            }
        }

        #endregion

        // Start of Event handlers region

        #region Event handlers

        private void HandleSystemPresetChangedMessage(object recipient, SystemPresetChangedMessage message)
        {
            Application.Current?.Dispatcher?.Invoke(() =>
            {
                _sweep?.Cancel();
                OnPropertyChanged(nameof(SystemPreset));
                foreach (var screenshot in Screenshots) CheckResolution(screenshot);
                DetectThreshold = _settingsManager.Settings.ThresholdMin;
                ClearResults();
                _ = LoadSelectedScreenshotAsync();
            });
        }

        #endregion

        // Start of Methods region

        #region Methods

        /// <summary>
        /// Loads the screenshots the first time the view is shown.
        /// </summary>
        public void Initialize()
        {
            if (_isInitialized) return;

            _isInitialized = true;
            LoadScreenshots();
        }

        /// <summary>
        /// Removes the icon at the given position of the shown image, or adds one when there is none.
        /// </summary>
        public void ToggleIcon(double x, double y)
        {
            if (SelectedScreenshot == null || Image == null || IsRunning) return;

            int screenX = (int)x + _imageOffsetX;
            int screenY = (int)y;

            var existing = _annotation.Icons.LastOrDefault(i => screenX >= i.X && screenX < i.X + i.Width && screenY >= i.Y && screenY < i.Y + i.Height);
            if (existing != null)
            {
                _annotation.Icons.Remove(existing);
            }
            else
            {
                if (!_detection.IconSizes.TryGetValue(AddIconType, out var size)) return;

                _annotation.Icons.Add(new OptimizerIcon
                {
                    Type = AddIconType,
                    X = screenX - size.Width / 2,
                    Y = screenY - size.Height / 2,
                    Width = size.Width,
                    Height = size.Height
                });
            }

            SaveAnnotation();
            UpdateIcons();
        }

        private void LoadScreenshots()
        {
            Screenshots.Clear();
            foreach (string file in _presetOptimizer.GetScreenshots(Folder))
            {
                var screenshot = new OptimizerScreenshotVM(file, _presetOptimizer.LoadAnnotation(file)?.IsVerified ?? false, ReadImageSize(file));
                CheckResolution(screenshot);
                Screenshots.Add(screenshot);
            }

            ClearResults();
            SelectedScreenshot = Screenshots.FirstOrDefault();
            Status = $"{Screenshots.Count} screenshots, {Screenshots.Count(s => s.IsVerified)} verified";
            RunCommand.NotifyCanExecuteChanged();
        }

        private void CheckResolution(OptimizerScreenshotVM screenshot) => screenshot.CheckResolution(SystemPreset, _presetOptimizer);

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

            Image = null;
            Icons.Clear();
            _annotation = new OptimizerAnnotation();
            _detection = new OptimizerDetection();
            if (screenshot == null) return;

            try
            {
                var saved = _presetOptimizer.LoadAnnotation(screenshot.FileName);
                int threshold = DetectThreshold;
                var (detection, image) = await Task.Run(() =>
                {
                    var result = _presetOptimizer.Analyze(screenshot.FileName, threshold);
                    return (result, LoadImage(screenshot.FileName, result.Tooltip));
                });

                // Another screenshot has been selected in the meantime.
                if (version != _loadVersion) return;

                _detection = detection;
                _annotation = saved ?? new OptimizerAnnotation { Icons = detection.Icons };
                _imageOffsetX = detection.Tooltip.IsEmpty ? 0 : detection.Tooltip.X;
                ImageWidth = image.PixelWidth;
                ImageHeight = image.PixelHeight;
                Image = image;
                UpdateIcons();

                if (detection.Tooltip.IsEmpty) Status = $"No tooltip found on {screenshot.Name}";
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

        private void UpdateIcons()
        {
            Icons.Clear();
            foreach (var icon in _annotation.Icons)
            {
                Icons.Add(new OptimizerIconVM(icon, icon.X - _imageOffsetX));
            }
        }

        private void SaveAnnotation()
        {
            if (SelectedScreenshot == null) return;

            try
            {
                _annotation.IsVerified = SelectedScreenshot.IsVerified;
                _presetOptimizer.SaveAnnotation(SelectedScreenshot.FileName, _annotation);
                // Results no longer match the answers.
                ClearResults();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save annotation");
                Status = ex.Message;
            }
        }

        private void SelectFolderExecute()
        {
            var dialog = new OpenFolderDialog { InitialDirectory = Folder };
            if (dialog.ShowDialog() != true) return;

            Folder = dialog.FolderName;
            LoadScreenshots();
        }

        private async Task DetectExecute()
        {
            var screenshot = SelectedScreenshot;
            if (screenshot == null) return;

            try
            {
                int threshold = DetectThreshold;
                var detection = await Task.Run(() => _presetOptimizer.Analyze(screenshot.FileName, threshold));
                if (screenshot != SelectedScreenshot) return;

                _detection = detection;
                _annotation.Icons = detection.Icons;
                // New icons have to be checked again.
                screenshot.IsVerified = false;
                SaveAnnotation();
                OnPropertyChanged(nameof(IsVerified));
                RunCommand.NotifyCanExecuteChanged();
                UpdateIcons();
                Status = $"{detection.Icons.Count} icons detected at {threshold}";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to analyze {screenshot.FileName}");
                Status = ex.Message;
            }
        }

        private async Task RunExecute()
        {
            ClearResults();
            var sweep = new CancellationTokenSource();
            _sweep = sweep;
            UpdateRunningState();

            try
            {
                Status = "Running...";
                var progress = new Progress<double>(value => Progress = value);
                var files = Screenshots.Where(s => s.IsVerified).Select(s => s.FileName).ToList();
                var results = await _presetOptimizer.RunSweepAsync(files, Minimum, Maximum, Step, progress, sweep.Token);

                ShowResults(results);
            }
            catch (OperationCanceledException)
            {
                Status = "Cancelled";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Brightness threshold sweep failed");
                Status = ex.Message;
            }
            finally
            {
                _sweep = null;
                sweep.Dispose();
                Progress = 0;
                UpdateRunningState();
            }
        }

        private void UpdateChart()
        {
            var legend = new List<OptimizerLegendItem>();

            LineSeries<ObservablePoint> CreateSeries(string name, SKColor color, IEnumerable<ObservablePoint> values)
            {
                legend.Add(new OptimizerLegendItem(name, new SolidColorBrush(Color.FromRgb(color.Red, color.Green, color.Blue))));
                return new()
                {
                    Name = name,
                    Values = values.ToArray(),
                    Stroke = new SolidColorPaint(color, 2),
                    Fill = null,
                    GeometryFill = null,
                    GeometryStroke = null,
                    LineSmoothness = 0
                };
            }

            var templates = _results
                .SelectMany(r => r.Similarities)
                .Where(s => s.Type == ChartIconType)
                .Select(s => s.Template)
                .Distinct()
                .OrderBy(name => name)
                .ToList();

            // Spread the hues, so every template has its own color.
            var series = templates
                .Select((template, index) => CreateSeries(Path.GetFileNameWithoutExtension(template),
                    SKColor.FromHsl(index * 360f / templates.Count, 80, index % 2 == 0 ? 65 : 45),
                    TemplatePoints(template)))
                .ToList();

            if (series.Count > 0)
            {
                // An icon is only detected when its similarity is below this limit.
                var settings = _settingsManager.Settings;
                double limit = ChartIconType switch
                {
                    OptimizerIconType.Affix => settings.ThresholdSimilarityAffixLocation,
                    OptimizerIconType.Aspect => settings.ThresholdSimilarityAspectLocation,
                    _ => settings.ThresholdSimilaritySplitterLocation
                };
                series.Add(CreateSeries($"Limit {limit:0.00}", SKColors.White,
                    _results.Select(r => new ObservablePoint(r.Threshold, limit))));
            }

            Series = series.Cast<ISeries>().ToArray();
            LogSeries = series.Select(ToLogarithmic).ToArray();
            OnPropertyChanged(nameof(LogSeries));
            Legend = legend;
            OnPropertyChanged(nameof(Series));
            OnPropertyChanged(nameof(Legend));
        }

        /// <summary>
        /// A template has no value from the threshold where it is blank. The first of those is drawn as zero,
        /// which a blank template scores on an empty area, so the line ends at the bottom of the chart.
        /// </summary>
        private IEnumerable<ObservablePoint> TemplatePoints(string template)
        {
            double? previous = null;
            foreach (var result in _results)
            {
                double? similarity = result.Similarities.FirstOrDefault(s => s.Template == template)?.Similarity;
                yield return new ObservablePoint(result.Threshold, similarity ?? (previous.HasValue ? 0 : null));
                previous = similarity;
            }
        }

        private static ISeries ToLogarithmic(LineSeries<ObservablePoint> series) => new LineSeries<ObservablePoint>
        {
            Name = series.Name,
            Values = series.Values!.Select(p => new ObservablePoint(p.X, p.Y is double y ? Math.Log10(Math.Max(y, LogMinimum)) : null)).ToArray(),
            // Show the similarity instead of its logarithm.
            YToolTipLabelFormatter = point => Math.Pow(10, point.Coordinate.PrimaryValue).ToString("0.000"),
            Stroke = series.Stroke,
            Fill = null,
            GeometryFill = null,
            GeometryStroke = null,
            LineSmoothness = 0
        };

        private void ShowResults(List<OptimizerSweepResult> results)
        {
            _results = results;
            UpdateChart();

            _recommendation = _presetOptimizer.Recommend(results);
            Status = _recommendation == null ? "No icons were found at any threshold." :
                $"Recommended: {_recommendation.Threshold} (best range {_recommendation.RangeStart} - {_recommendation.RangeEnd}, score {_recommendation.Score:P0})";
        }

        private void ClearResults()
        {
            _recommendation = null;
            _results = new List<OptimizerSweepResult>();
            UpdateChart();
            ApplyCommand.NotifyCanExecuteChanged();
        }

        private void ApplyExecute()
        {
            if (_recommendation == null) return;

            _settingsManager.Settings.ThresholdMin = _recommendation.Threshold;
            _settingsManager.SaveSettings();
            DetectThreshold = _recommendation.Threshold;
            WeakReferenceMessenger.Default.Send(new BrightnessThresholdChangedMessage());
            Status = $"ThresholdMin set to {_recommendation.Threshold}";
        }

        private void UpdateRunningState()
        {
            OnPropertyChanged(nameof(IsRunning));
            SelectFolderCommand.NotifyCanExecuteChanged();
            ReloadCommand.NotifyCanExecuteChanged();
            DetectCommand.NotifyCanExecuteChanged();
            RunCommand.NotifyCanExecuteChanged();
            CancelCommand.NotifyCanExecuteChanged();
            ApplyCommand.NotifyCanExecuteChanged();
        }

        #endregion
    }

    public record OptimizerLegendItem(string Name, Brush Color);

    public class OptimizerScreenshotVM : ObservableObject
    {
        private bool _isVerified;
        private bool _isResolutionMismatch;
        private readonly System.Drawing.Size _size;

        public OptimizerScreenshotVM(string fileName, bool isVerified, System.Drawing.Size size)
        {
            _size = size;
            FileName = fileName;
            _isVerified = isVerified;
        }

        public string FileName { get; }
        public string Name => Path.GetFileName(FileName);
        public bool IsVerified { get => _isVerified; set => SetProperty(ref _isVerified, value); }
        public string Resolution => $"{_size.Width} x {_size.Height}";
        public bool IsResolutionMismatch { get => _isResolutionMismatch; private set => SetProperty(ref _isResolutionMismatch, value); }

        public void CheckResolution(string systemPreset, IPresetOptimizer presetOptimizer)
        {
            IsResolutionMismatch = !_size.IsEmpty && !presetOptimizer.IsResolutionMatch(systemPreset, _size.Height);
        }
    }

    public class OptimizerIconVM
    {
        public OptimizerIconVM(OptimizerIcon icon, int left)
        {
            Type = icon.Type;
            Left = left;
            Top = icon.Y;
            Width = icon.Width;
            Height = icon.Height;
        }

        public OptimizerIconType Type { get; }
        public int Left { get; }
        public int Top { get; }
        public int Width { get; }
        public int Height { get; }
    }
}
