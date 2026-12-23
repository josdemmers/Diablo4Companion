using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using D4Companion.Extensions;
using D4Companion.SystemPresets.Entities;
using D4Companion.SystemPresets.Interfaces;
using D4Companion.SystemPresets.Messages;
using D4Companion.SystemPresets.ViewModels.Entities;
using D4Companion.SystemPresets.Views;
using Microsoft.Extensions.Logging;
using NHotkey;
using NHotkey.Wpf;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Win32.Foundation;

namespace D4Companion.SystemPresets.ViewModels
{
    public class MainWindowViewModel : ObservableObject
    {
        private readonly ILogger _logger;
        private readonly IScreenManager _screenManager;
        private readonly ISystemPresetManager _systemPresetManager;

        private ObservableCollection<IconType> _iconTypes = [];
        private ObservableCollection<ScreenCaptureVM> _screenCaptures = [];
        private ObservableCollection<SystemPreset> _systemPresets = [];

        private string _coordinates = string.Empty;
        private BitmapSource? _iconPreview = null;
        private BitmapSource? _iconTypeScreenshot = null;
        private BitmapSource? _iconTypeScreenshotCached = null;
        private bool _isLiveThumbnailOpen = false;
        private List<string> _localPrefsContent = [];
        private string _localPrefsFontScale = string.Empty;
        private string _localPrefsFontScaleSelected = string.Empty;
        private string _screenshotFileNameIndex = string.Empty;
        private IconType _selectedIconType = new IconType();
        private IconTypeVM? _selectedIconTypeEdit = null;
        private SystemPreset _selectedSystemPreset = new SystemPreset();
        private int _selectedTabIndex = 0;
        private string _systemPresetName = string.Empty;
        private string _windowTitle = $"Diablo IV Companion - System Presets v{Assembly.GetExecutingAssembly().GetName().Version}";        

        // Start of Constructors region

        #region Constructors

        public MainWindowViewModel(ILogger<MainWindowViewModel> logger, IScreenManager screenManager, ISystemPresetManager systemPresetManager)
        {
            // Init services
            _logger = logger;
            _screenManager = screenManager;
            _systemPresetManager = systemPresetManager;

            // Init messages
            WeakReferenceMessenger.Default.Register<CursorUpdatedMessage>(this, HandleCursorUpdatedMessage);
            WeakReferenceMessenger.Default.Register<IconTypeROIUpdatedMessage>(this, HandleIconTypeROIUpdatedMessage);
            WeakReferenceMessenger.Default.Register<ScreenAddedMessage>(this, HandleScreenAddedMessage);
            WeakReferenceMessenger.Default.Register<ScreenUpdatedMessage>(this, HandleScreenUpdatedMessage);
            WeakReferenceMessenger.Default.Register<SystemPresetsUpdatedMessage>(this, HandleSystemPresetsUpdatedMessage);

            // Init view commands
            ApplicationClosingCommand = new RelayCommand(ApplicationClosingExecute);
            ApplicationLoadedCommand = new RelayCommand(ApplicationLoadedExecute);
            AddSelectedIconTypeCommand = new RelayCommand(AddSelectedIconTypeExecute, CanAddSelectedIconTypeExecute);
            AddSystemPresetCommand = new RelayCommand(AddSystemPresetExecute, CanAddSystemPresetExecute);
            ApplySelectedIconTypeChangesCommand = new RelayCommand(ApplySelectedIconTypeChangesExecute, CanApplySelectedIconTypeChangesExecute);
            LocalPrefsRefreshCommand = new RelayCommand(LocalPrefsRefreshExecute, CanLocalPrefsRefreshExecute);
            LocalPrefsSaveCommand = new RelayCommand(LocalPrefsSaveExecute, CanLocalPrefsSaveExecute);
            RemoveIconTypeCommand = new RelayCommand<IconType>(RemoveIconTypeExecute);
            RemoveScreenshotCommand = new RelayCommand(RemoveScreenshotExecute, CanRemoveScreenshotExecute);
            RemoveScreenshotAllCommand = new RelayCommand(RemoveScreenshotAllExecute, CanRemoveScreenshotAllExecute);
            RemoveSystemPresetCommand = new RelayCommand(RemoveSystemPresetExecute, CanRemoveSystemPresetExecute);
            SaveIconTypeROIsCommand = new RelayCommand(SaveIconTypeROIsExecute, CanSaveIconTypeROIsExecute);
            SetSelectedIconTypeEditCommand = new RelayCommand<IconType>(SetSelectedIconTypeEditExecute);
            SetSelectedIconTypeEditToggleCommand = new RelayCommand<IconType>(SetSelectedIconTypeEditToggleExecute);
            ShowIconPreviewCommand = new RelayCommand(ShowIconPreviewExecute);
            ShowLiveThumbnailCommand = new RelayCommand(ShowLiveThumbnailExecute, CanShowLiveThumbnailExecute);

            // Init
            InitIconTypes();
            InitKeyBindings();
        }        

        #endregion

        // Start of Events region

        #region Events

        #endregion

        // Start of Properties region

        #region Properties

        public ObservableCollection<IconType> IconTypes { get => _iconTypes; set => _iconTypes = value; }
        public ObservableCollection<ScreenCaptureVM> ScreenCaptures { get => _screenCaptures; set => _screenCaptures = value; }
        public ObservableCollection<SystemPreset> SystemPresets { get => _systemPresets; set => _systemPresets = value; }

        public ICommand AddSelectedIconTypeCommand { get; }
        public ICommand ApplicationClosingCommand { get; }
        public ICommand ApplicationLoadedCommand { get; }        
        public ICommand AddSystemPresetCommand { get; }
        public ICommand ApplySelectedIconTypeChangesCommand { get; }
        public ICommand LocalPrefsRefreshCommand { get; }
        public ICommand LocalPrefsSaveCommand { get; }
        public ICommand RemoveIconTypeCommand { get; }
        public ICommand RemoveScreenshotCommand { get; }
        public ICommand RemoveScreenshotAllCommand { get; }
        public ICommand RemoveSystemPresetCommand { get; }
        public ICommand SaveIconTypeROIsCommand { get; }
        public ICommand SetSelectedIconTypeEditCommand { get; }
        public ICommand SetSelectedIconTypeEditToggleCommand { get; }
        public ICommand ShowIconPreviewCommand {  get; }
        public ICommand ShowLiveThumbnailCommand { get; }

        public string Coordinates
        {
            get
            {
                return _coordinates;
            }
            set
            {
                _coordinates = value;
                OnPropertyChanged(nameof(Coordinates));
            }
        }

        public BitmapSource? IconPreview
        {
            get => _iconPreview;
            set
            {
                _iconPreview = value;
                OnPropertyChanged(nameof(IconPreview));
            }
        }

        public BitmapSource? IconTypeScreenshot
        {
            get
            {
                return _iconTypeScreenshot;
            }
            set
            {
                _iconTypeScreenshot = value;
                OnPropertyChanged(nameof(IconTypeScreenshot));
            }
        }

        public BitmapSource? IconTypeScreenshotCached
        {
            get
            {
                return _iconTypeScreenshotCached;
            }
            set
            {
                _iconTypeScreenshotCached = value;
                OnPropertyChanged(nameof(IconTypeScreenshotCached));
            }
        }

        public string LocalPrefsFontScale
        {
            get => _localPrefsFontScale;
            set
            {
                _localPrefsFontScale = value;
                OnPropertyChanged(nameof(LocalPrefsFontScale));

            }
        }

        public string LocalPrefsFontScaleSelected
        {
            get => _localPrefsFontScaleSelected;
            set
            {
                _localPrefsFontScaleSelected = value;
                OnPropertyChanged(LocalPrefsFontScaleSelected);
            }
        }

        public string LocalPrefsPath
        {
            get
            {
                string myDocuments = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string localPrefsPath = Path.Combine(myDocuments, "Diablo IV", "LocalPrefs.txt");               
                return localPrefsPath;
            }
        }        

        public List<string> Screenshots
        {
            get
            {
                if (string.IsNullOrWhiteSpace(SelectedSystemPreset?.Name))
                {
                    return new List<string>();
                }

                string systemPresetsPath = Path.Combine(
                    ".",
                    "SystemPresets",
                    SelectedSystemPreset.Name
                );

                if (!Directory.Exists(systemPresetsPath))
                {
                    return new List<string>();
                }

                return Directory.GetFiles(systemPresetsPath, "*.png", SearchOption.TopDirectoryOnly).ToList();
            }
        }

        public string ScreenshotFileNameIndex
        {
            get
            {                
                return _screenshotFileNameIndex;
            }
            set
            {
                _screenshotFileNameIndex = value;
                OnPropertyChanged(nameof(ScreenshotFileNameIndex));
            }
        }

        public IconType SelectedIconType
        {
            get => _selectedIconType;
            set
            {
                _selectedIconType = value;

                Application.Current?.Dispatcher.Invoke(() =>
                {
                    ((RelayCommand)AddSelectedIconTypeCommand).NotifyCanExecuteChanged();
                });
            }
        }

        public IconTypeVM? SelectedIconTypeEdit
        {
            get => _selectedIconTypeEdit;
            set
            {
                _selectedIconTypeEdit = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SelectedIconTypeEdit));

                if (SelectedIconTypeEdit != null)
                {
                    if (string.IsNullOrWhiteSpace(SelectedIconTypeEdit?.SelectedScreenshot))
                    {
                        SelectedIconTypeEdit?.SelectedScreenshot = Screenshots.FirstOrDefault() ?? string.Empty;
                    }
                }
                
                LoadSelectedScreenshot();

                OnPropertyChanged(nameof(SelectedScreenshot));                
                OnPropertyChanged(nameof(Screenshots));

                ((RelayCommand)ApplySelectedIconTypeChangesCommand).NotifyCanExecuteChanged();
                ((RelayCommand)RemoveScreenshotCommand).NotifyCanExecuteChanged();
                ((RelayCommand)RemoveScreenshotAllCommand).NotifyCanExecuteChanged();
                ((RelayCommand)SaveIconTypeROIsCommand).NotifyCanExecuteChanged();
            }
        }

        public string SelectedScreenshot
        {
            get
            {
                if (string.IsNullOrWhiteSpace(SelectedIconTypeEdit?.Name))
                {
                    return string.Empty;
                }

                return SelectedIconTypeEdit.SelectedScreenshot;
            }
            set
            {
                if (value != null)
                {
                    SelectedIconTypeEdit?.SelectedScreenshot = value;
                    OnPropertyChanged(nameof(SelectedScreenshot));
                }                

                Application.Current?.Dispatcher.Invoke(() =>
                {
                    ((RelayCommand)RemoveScreenshotCommand).NotifyCanExecuteChanged();
                    ((RelayCommand)RemoveScreenshotAllCommand).NotifyCanExecuteChanged();
                });

                LoadSelectedScreenshot();
            }
        }

        public SystemPreset SelectedSystemPreset
        { 
            get => _selectedSystemPreset;
            set
            {
                _selectedSystemPreset = value;
                OnPropertyChanged();                

                Application.Current?.Dispatcher.Invoke(() =>
                {
                    ((RelayCommand)RemoveSystemPresetCommand).NotifyCanExecuteChanged();
                    ((RelayCommand)AddSelectedIconTypeCommand).NotifyCanExecuteChanged();
                });

                if (_selectedSystemPreset != null)
                {
                    SelectedIconTypeEdit = new IconTypeVM(SelectedSystemPreset.IconTypes.First());
                }                
            }
        }

        public int SelectedTabIndex
        {
            get => _selectedTabIndex;
            set
            {
                _selectedTabIndex = value;
                OnPropertyChanged();

                _screenManager.SelectedTabIndex = value;
            }
        }

        public string SystemPresetName 
        { 
            get => _systemPresetName;
            set 
            { 
                _systemPresetName = value;
                OnPropertyChanged(nameof(SystemPresetName));

                Application.Current?.Dispatcher.Invoke(() =>
                {
                    ((RelayCommand)AddSystemPresetCommand).NotifyCanExecuteChanged();
                });
            } 
        }

        public string WindowTitle
        {
            get => _windowTitle;
            set
            {
                _windowTitle = value;
                OnPropertyChanged(nameof(WindowTitle));
            }
        }        

        #endregion

        // Start of Event handlers region

        #region Event handlers

        private void ApplicationClosingExecute()
        {
            WeakReferenceMessenger.Default.Send(new ApplicationClosingMessage());
        }

        private void ApplicationLoadedExecute()
        {
            _logger.LogInformation(WindowTitle);

            WeakReferenceMessenger.Default.Send(new ApplicationLoadedMessage());
        }

        private void HandleCursorUpdatedMessage(object recipient, CursorUpdatedMessage message)
        {
            var cursorUpdatedMessage = message.Value;

            Application.Current?.Dispatcher?.Invoke(() =>
            {
                Coordinates = $"({cursorUpdatedMessage.X}, {cursorUpdatedMessage.Y})";
            });
        }

        private void HandleIconTypeROIUpdatedMessage(object recipient, IconTypeROIUpdatedMessage message)
        {
            IconTypeScreenshot = DrawROIsOnBitmap(IconTypeScreenshotCached);            
        }        

        private void HandleScreenAddedMessage(object recipient, ScreenAddedMessage message)
        {
            Application.Current?.Dispatcher?.Invoke(() =>
            {
                ScreenCaptures.Clear();
                foreach (var screenCapture in _screenManager.ScreenCaptures)
                {
                    ScreenCaptures.Add(new ScreenCaptureVM(screenCapture));
                }               
            });
        }

        private void HandleScreenUpdatedMessage(object recipient, ScreenUpdatedMessage message)
        {
            foreach (var screenCapture in ScreenCaptures)
            {
                screenCapture.Update();
            }
        }

        private void HandleSystemPresetsUpdatedMessage(object recipient, SystemPresetsUpdatedMessage message)
        {
            UpdateSystemPresets();
        }        

        private bool CanAddSelectedIconTypeExecute()
        {
            return !string.IsNullOrWhiteSpace(SelectedSystemPreset?.Name) && !string.IsNullOrWhiteSpace(SelectedIconType?.Name);
        }

        private void AddSelectedIconTypeExecute()
        {
            int count = SelectedSystemPreset.IconTypes.Count(preset => preset.Name.Equals(SelectedIconType.Name));
            SelectedSystemPreset.IconTypes.Add(new IconType
            {
                DisplayName = SelectedIconType.DisplayName,
                Name = SelectedIconType.Name,                
                Count = count + 1
            });            

            _systemPresetManager.Save(SelectedSystemPreset);

            UpdateSystemPresets();
        }

        private bool CanAddSystemPresetExecute()
        {
            return !string.IsNullOrWhiteSpace(SystemPresetName) &&
                !_systemPresets.Any(preset => preset.Name.Equals(SystemPresetName));
        }

        private void AddSystemPresetExecute()
        {
            _systemPresetManager.AddSystemPreset(SystemPresetName);
            SystemPresetName = string.Empty;

            UpdateSystemPresets();
        }

        private bool CanApplySelectedIconTypeChangesExecute()
        {
            return !string.IsNullOrWhiteSpace(SelectedIconTypeEdit?.Name);
        }

        private void ApplySelectedIconTypeChangesExecute()
        {
            // Update ScreenshotFileNameIndex
            string currentFileNameIndex = Path.GetFileName(SelectedScreenshot).Split("_")[^2];
            if (!currentFileNameIndex.Equals(ScreenshotFileNameIndex))
            {
                string oldScreenshot = SelectedScreenshot;
                string updatedScreenshot = @$".\SystemPresets\{SelectedSystemPreset.Name}\{SelectedSystemPreset.Name}_{ScreenshotFileNameIndex}_{DateTime.Now.Ticks}.png";                

                // Update icons to use the new screenshot
                foreach (var iconType in SelectedSystemPreset.IconTypes)
                {
                    if (iconType.SelectedScreenshot.Equals(oldScreenshot))
                    {
                        iconType.SelectedScreenshot = updatedScreenshot;
                    }
                }

                // Rename file on disk
                File.Move(oldScreenshot, updatedScreenshot);
            }

            _systemPresetManager.Save(SelectedSystemPreset);
            SelectedIconTypeEdit = SelectedIconTypeEdit;
        }

        private void HotkeyManager_HotkeyAlreadyRegistered(object? sender, HotkeyAlreadyRegisteredEventArgs hotkeyAlreadyRegisteredEventArgs)
        {
            _logger.LogWarning($"The hotkey {hotkeyAlreadyRegisteredEventArgs.Name} is already registered by another application.");
        }

        private bool CanLocalPrefsRefreshExecute()
        {
            return Path.Exists(LocalPrefsPath);
        }

        private void LocalPrefsRefreshExecute()
        {
            _localPrefsContent.Clear();
            _localPrefsContent = File.ReadAllLines(LocalPrefsPath).ToList();

            var line = _localPrefsContent.FirstOrDefault(l => l.StartsWith("FontScale \"")) ?? string.Empty;
            var value = line.Split("\"")[1];

            LocalPrefsFontScale = value;

            ((RelayCommand)LocalPrefsSaveCommand).NotifyCanExecuteChanged();
        }

        private bool CanLocalPrefsSaveExecute()
        {
            return Path.Exists(LocalPrefsPath) &&
                _localPrefsContent.Any();
        }

        private void LocalPrefsSaveExecute()
        {
            _localPrefsContent.Clear();
            _localPrefsContent = File.ReadAllLines(LocalPrefsPath).ToList();

            // FontScale
            int lineIndex = _localPrefsContent.FindIndex(l => l.StartsWith("FontScale \""));
            _localPrefsContent[lineIndex] = $"FontScale \"{LocalPrefsFontScaleSelected}\"";

            File.WriteAllLines(LocalPrefsPath, _localPrefsContent);

            LocalPrefsRefreshExecute();
        }

        private void RemoveIconTypeExecute(IconType? type)
        {
            var result = MessageBox.Show(
                $"Are you sure you want to delete icon '{type?.DisplayName ?? string.Empty}'?",
                "Confirm deletion",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                if (type == null) return;

                SelectedSystemPreset.IconTypes.Remove(type);
                _systemPresetManager.Save(SelectedSystemPreset);
                UpdateSystemPresets();
            }
        }

        private bool CanRemoveScreenshotExecute()
        {
            return !string.IsNullOrWhiteSpace(SelectedScreenshot);
        }

        private void RemoveScreenshotExecute()
        {
            var result = MessageBox.Show(
                $"Are you sure you want to delete screenshot '{SelectedScreenshot}'?",
                "Confirm deletion",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                if (File.Exists(SelectedScreenshot))
                {
                    File.Delete(SelectedScreenshot);
                    OnPropertyChanged(nameof(Screenshots));
                }
            }
        }

        private bool CanRemoveScreenshotAllExecute()
        {
            return !string.IsNullOrWhiteSpace(SelectedScreenshot);
        }

        private void RemoveScreenshotAllExecute()
        {
            var result = MessageBox.Show(
                $"Are you sure you want to delete all screenshots that are not being used?",
                "Confirm deletion",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                foreach (var screenshot in Screenshots)
                {
                    bool inUse = SelectedSystemPreset.IconTypes.Any(iconType => iconType.SelectedScreenshot.Equals(screenshot));

                    if (File.Exists(screenshot) && !inUse)
                    {
                        File.Delete(screenshot);
                    }
                }
                OnPropertyChanged(nameof(Screenshots));
            }
        }

        private bool CanRemoveSystemPresetExecute()
        {
            return !string.IsNullOrWhiteSpace(SelectedSystemPreset?.Name);
        }

        private void RemoveSystemPresetExecute()
        {
            var result = MessageBox.Show(
                $"Are you sure you want to delete preset '{SelectedSystemPreset.Name}'?",
                "Confirm deletion",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                _systemPresetManager.RemoveSystemPreset(SelectedSystemPreset.Name);
            }
        }

        private bool CanSaveIconTypeROIsExecute()
        {
            return !string.IsNullOrWhiteSpace(SelectedSystemPreset?.Name);
        }

        private void SaveIconTypeROIsExecute()
        {
            foreach (var iconType in SelectedSystemPreset.IconTypes)
            {
                if(!File.Exists(iconType.SelectedScreenshot)) continue;
                if (!iconType.IsEnabled) continue;

                using (var stream = new FileStream(iconType.SelectedScreenshot, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = stream;
                    bitmap.EndInit();
                    bitmap.Freeze();

                    var rect = new Int32Rect(iconType.PositionX, iconType.PositionY, iconType.Width, iconType.Height);
                    var cropped = new CroppedBitmap(bitmap, rect);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(cropped));

                    string outputDir = Path.Combine(".", "SystemPresets", SelectedSystemPreset.Name, "Images");
                    if (iconType.Name.StartsWith("tooltip"))
                    {
                        outputDir = Path.Combine(".", "SystemPresets", SelectedSystemPreset.Name, "Images", "Tooltips");
                    }
                    if (iconType.Name.StartsWith("tooltip_kb_space"))
                    {
                        outputDir = Path.Combine(".", "SystemPresets", SelectedSystemPreset.Name, "Images", "Tooltips", "Optional");
                    }
                    Directory.CreateDirectory(outputDir);

                    string fileName = iconType.Count > 1
                        ? $"{iconType.Name}_{iconType.Count}.png"
                        : $"{iconType.Name}.png";

                    string outputPath = Path.Combine(outputDir, fileName);
                    using (var fileStream = new FileStream(outputPath, FileMode.Create))
                    {
                        encoder.Save(fileStream);
                    }
                }
            }
        }

        private void SetSelectedIconTypeEditExecute(IconType? iconType)
        {
            if (iconType != null)
            {
                SelectedIconTypeEdit = new IconTypeVM(iconType);
            }
        }

        private void SetSelectedIconTypeEditToggleExecute(IconType? iconType)
        {
            if (iconType == null) return;

            iconType.IsEnabled = !iconType.IsEnabled;
            _systemPresetManager.Save(SelectedSystemPreset);
            UpdateSystemPresets();
        }

        private void ShowIconPreviewExecute()
        {
            if (IconPreview == null) return;

            var iconPreview = new IconPreviewWindow
            {
                DataContext = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
            };
            iconPreview.Show();
        }

        private bool CanShowLiveThumbnailExecute()
        {
            return !_isLiveThumbnailOpen;
        }

        private void ShowLiveThumbnailExecute()
        {
            var process = Process.GetProcessesByName("Diablo IV").Where(p => p.MainWindowHandle != 0).FirstOrDefault();
            if (process == null) return;

            _isLiveThumbnailOpen = true;
            ((RelayCommand)ShowLiveThumbnailCommand).NotifyCanExecuteChanged();

            ThumbnailWindow thumbnailWindow = new ThumbnailWindow((HWND)process.MainWindowHandle);
            ((ThumbnailWindowViewModel)thumbnailWindow.DataContext).Closing += ThumbnailWindowViewModel_Closing;
            ((ThumbnailWindowViewModel)thumbnailWindow.DataContext).ScreenshotCreated += ThumbnailWindowViewModel_ScreenshotCreated;
            ((ThumbnailWindowViewModel)thumbnailWindow.DataContext).ScreenshotUpdated += ThumbnailWindowViewModel_ScreenshotUpdated;

            thumbnailWindow.Show();            
        }

        private void ThumbnailWindowViewModel_Closing(object? sender, EventArgs e)
        {
            if (sender == null) return;

            ((ThumbnailWindowViewModel)sender).Closing -= ThumbnailWindowViewModel_Closing;
            ((ThumbnailWindowViewModel)sender).ScreenshotCreated -= ThumbnailWindowViewModel_ScreenshotCreated;
            ((ThumbnailWindowViewModel)sender).ScreenshotUpdated -= ThumbnailWindowViewModel_ScreenshotUpdated;
            
            _isLiveThumbnailOpen = false;
            ((RelayCommand)ShowLiveThumbnailCommand).NotifyCanExecuteChanged();
        }

        private void ThumbnailWindowViewModel_ScreenshotUpdated(object? sender, BitmapSource bitmapSource)
        {
            if (sender == null) return;

            if (!string.IsNullOrWhiteSpace(SelectedScreenshot) && bitmapSource != null)
            {
                string oldScreenshot = SelectedScreenshot;
                string updatedScreenshot = _systemPresetManager.UpdateScreenshot(bitmapSource, SelectedSystemPreset.Name, SelectedScreenshot);

                // Update icons to use the new screenshot
                foreach (var iconType in SelectedSystemPreset.IconTypes)
                {
                    if (iconType.SelectedScreenshot.Equals(oldScreenshot))
                    {
                        iconType.SelectedScreenshot = updatedScreenshot;
                    }
                }
                _systemPresetManager.Save(SelectedSystemPreset);
                OnPropertyChanged(nameof(Screenshots));
                OnPropertyChanged(nameof(SelectedScreenshot));
                LoadSelectedScreenshot();
            }
        }

        private void ThumbnailWindowViewModel_ScreenshotCreated(object? sender, BitmapSource bitmapSource)
        {
            if (sender == null) return;

            if (!string.IsNullOrWhiteSpace(SelectedSystemPreset?.Name) && bitmapSource != null)
            {
                _systemPresetManager.SaveScreenshot(bitmapSource, SelectedSystemPreset.Name);
                OnPropertyChanged(nameof(Screenshots));
            }
        }

        private void TakeScreenshotKeyBindingExecute(object? sender, HotkeyEventArgs hotkeyEventArgs)
        {
            hotkeyEventArgs.Handled = true;

            WeakReferenceMessenger.Default.Send(new TakeScreenshotMessage());
        }

        private void UpdateScreenshotKeyBindingExecute(object? sender, HotkeyEventArgs hotkeyEventArgs)
        {
            hotkeyEventArgs.Handled = true;

            WeakReferenceMessenger.Default.Send(new UpdateScreenshotMessage());
        }

        #endregion

        // Start of Methods region

        #region Methods

        private BitmapSource? DrawROIsOnBitmap(BitmapSource? source)
        {
            if (source == null) return null;

            try
            {
                var drawingVisual = new DrawingVisual();
                using (var drawingContext = drawingVisual.RenderOpen())
                {
                    // Draw original image
                    drawingContext.DrawImage(source, new Rect(0, 0, source.PixelWidth, source.PixelHeight));

                    // Draw ROIs
                    foreach (var iconType in SelectedSystemPreset.IconTypes)
                    {
                        if (!iconType.SelectedScreenshot.Equals(SelectedScreenshot)) continue;
                        if (string.IsNullOrWhiteSpace(SelectedIconTypeEdit?.Name)) continue;

                        Rect rect = new Rect(iconType.PositionX, iconType.PositionY, iconType.Width, iconType.Height);
                        Color strokeColor = ReferenceEquals(iconType, SelectedIconTypeEdit!.Model) ? Colors.Green : Colors.Red;
                        double strokeThickness = 2;
                        var pen = new Pen(new SolidColorBrush(strokeColor), strokeThickness);
                        drawingContext.DrawRectangle(null, pen, rect);
                    }

                    UpdateIconPreview();
                }

                var renderTargetBitmap = new RenderTargetBitmap(
                    source.PixelWidth,
                    source.PixelHeight,
                    source.DpiX,
                    source.DpiY,
                    PixelFormats.Pbgra32);

                renderTargetBitmap.Render(drawingVisual);
                renderTargetBitmap.Freeze(); // Freeze the bitmap to make it cross-thread accessible
                return renderTargetBitmap;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to draw ROI on screenshot: {SelectedScreenshot}");
            }

            return source;
        }

        private void InitIconTypes()
        {
            IconTypes.Clear();
            IconTypes.AddRange(_systemPresetManager.GetItemTypes());
        }

        private void InitKeyBindings()
        {
            try
            {
                HotkeyManager.HotkeyAlreadyRegistered += HotkeyManager_HotkeyAlreadyRegistered;

                KeyGesture takeScreenshotKeyGesture = new KeyGesture(Key.F6, ModifierKeys.Control);
                HotkeyManager.Current.AddOrReplace("Take Screenshot", takeScreenshotKeyGesture, TakeScreenshotKeyBindingExecute);

                KeyGesture updateScreenshotKeyGesture = new KeyGesture(Key.F5, ModifierKeys.Control);
                HotkeyManager.Current.AddOrReplace("Update Screenshot", updateScreenshotKeyGesture, UpdateScreenshotKeyBindingExecute);
            }
            catch (HotkeyAlreadyRegisteredException exception)
            {
                _logger.LogError(exception, MethodBase.GetCurrentMethod()?.Name);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, MethodBase.GetCurrentMethod()?.Name);
            }
        }

        private void LoadSelectedScreenshot()
        {
            if (string.IsNullOrWhiteSpace(SelectedScreenshot))
            {
                return;
            }
            if (!File.Exists(SelectedScreenshot))
            {
                return;
            }
            try
            {
                ScreenshotFileNameIndex = Path.GetFileName(SelectedScreenshot).Split("_")[^2];

                using (var stream = new FileStream(SelectedScreenshot, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = stream;
                    bitmap.EndInit();
                    bitmap.Freeze();

                    IconTypeScreenshotCached = bitmap;
                    IconTypeScreenshot = DrawROIsOnBitmap(bitmap);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to load screenshot: {SelectedScreenshot}");
            }
        }

        private void UpdateIconPreview()
        {
            if (IconTypeScreenshotCached != null && SelectedIconTypeEdit != null)
            {
                var region = new Int32Rect(SelectedIconTypeEdit.PositionX, SelectedIconTypeEdit.PositionY, SelectedIconTypeEdit.Width, SelectedIconTypeEdit.Height);

                BitmapSource cropped = new CroppedBitmap(IconTypeScreenshotCached, region);
                cropped.Freeze();
                IconPreview = cropped;
            }
        }

        private void UpdateSystemPresets()
        {
            string systemPresetName = SelectedSystemPreset.Name;

            SystemPresets.Clear();
            SystemPresets.AddRange(_systemPresetManager.SystemPresets);

            if (!string.IsNullOrWhiteSpace(systemPresetName))
            {
                SelectedSystemPreset = SystemPresets.FirstOrDefault(preset => preset.Name.Equals(systemPresetName)) ?? new();
            }
            else
            {
                SelectedSystemPreset = SystemPresets?.FirstOrDefault() ?? new();
            }
        }

        #endregion
    }
}
