using ControlzEx.Theming;
using D4Companion.Interfaces;
using D4Companion.Services;
using D4Companion.ViewModels;
using LiveChartsCore;
using LiveChartsCore.Drawing;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.Themes;
using MahApps.Metro.Controls.Dialogs;
using SkiaSharp;
using Microsoft.Extensions.DependencyInjection;
using NLog;
using NLog.Extensions.Logging;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace D4Companion
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        private static Mutex? _mutex = null;
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        // Start of Constructors region

        #region Constructors

        public App()
        {
            InitializeComponent();

            ConfigureLiveCharts();

            Services = ConfigureServices();
        }

        #endregion

        // Start of Properties region

        #region Properties

        /// <summary>
        /// Gets the current <see cref="App"/> instance in use
        /// </summary>
        public new static App Current => (App)Application.Current;

        /// <summary>
        /// Gets the <see cref="IServiceProvider"/> instance to resolve application services.
        /// </summary>
        public IServiceProvider Services { get; }

        #endregion

        // Start of Event handlers region

        #region Event handlers

        protected override void OnStartup(StartupEventArgs e)
        {
            const string appName = "D4Companion";

            bool createdNew;

            _mutex = new Mutex(true, appName, out createdNew);

            if (!createdNew)
            {
                Application.Current.Shutdown();
            }

            base.OnStartup(e);

            SetupExceptionHandling();
            ApplyThemeOverridesToDialogs();

        }

        #endregion

        // Start of Methods region

        #region Methods

        private static void ConfigureLiveCharts()
        {
            // Longer names, like the preset test's template names, would wrap in the chart tooltips.
            LiveCharts.DefaultSettings.MaxTooltipsAndLegendsLabelsWidth = 400;

            LiveCharts.Configure(config => config.AddDarkTheme(theme =>
            {
                // Runs after the dark theme's own initialization.
                theme.OnInitialized(() =>
                {
                    // Match the MahApps Dark theme background (#252525).
                    theme.VirtualBackroundColor = new LvcColor(0x25, 0x25, 0x25);

                    // One distinct color per series, in performance graph order:
                    // Total, Tooltip, ItemTypePower, AffixLocations, AspectLocations, SocketLocations,
                    // SplitterLocations, AffixAreas, AspectAreas, Affixes, Aspects.
                    theme.Colors = new[]
                    {
                        "#EF4444", "#38BDF8", "#2DD4BF", "#FBBF24", "#F472B6", "#A78BFA",
                        "#A3E635", "#94A3B8", "#FB923C", "#F1F5F9", "#2563EB"
                    }.Select(hex =>
                    {
                        var c = SKColor.Parse(hex);
                        return new LvcColor(c.Red, c.Green, c.Blue, c.Alpha);
                    }).ToArray();
                });

                // Subtle grid lines that fit the grey background.
                theme.HasRuleForAxes(axis =>
                {
                    if (axis.SeparatorsPaint is not null)
                        axis.SeparatorsPaint = new SolidColorPaint(new SKColor(0x3A, 0x3A, 0x3A), 1);
                });
            }));
        }

        private static IServiceProvider ConfigureServices()
        {
            var services = new ServiceCollection();

            // Logging
            services.AddLogging(loggingBuilder => loggingBuilder.AddNLog(configFileRelativePath: "Config/NLog.config"));

            // Services
            services.AddSingleton<IAffixManager, AffixManager>();
            services.AddSingleton<IBuildsManagerD2Core, BuildsManagerD2Core>();
            services.AddSingleton<IBuildsManagerD4Builds, BuildsManagerD4Builds>();
            services.AddSingleton<IBuildsManagerInfinityBuilds, BuildsManagerInfinityBuilds>();
            services.AddSingleton<IBuildsManagerMaxroll, BuildsManagerMaxroll>();
            services.AddSingleton<IBuildsManagerMobalytics, BuildsManagerMobalytics>();
            services.AddSingleton<IDashboardManager, DashboardManager>();
            services.AddSingleton<IDialogCoordinator, DialogCoordinator>();
            services.AddSingleton<IHttpClientHandler, HttpClientHandler>();
            services.AddSingleton<IOcrHandler, OcrHandler>();
            services.AddSingleton<IOverlayHandler, OverlayHandler>();
            services.AddSingleton<IPresetTester, PresetTester>();
            services.AddSingleton<IReleaseManager, ReleaseManager>();
            services.AddSingleton<ISettingsManager, SettingsManager>();
            services.AddSingleton<IScreenCaptureHandler, ScreenCaptureHandler>();
            services.AddSingleton<IScreenProcessHandler, ScreenProcessHandler>();
            services.AddSingleton<ISystemPresetManager, SystemPresetManager>();
            services.AddSingleton<ITradeItemManager, TradeItemManager>();

            // ViewModels
            services.AddTransient<AffixViewModel>();
            services.AddTransient<DashboardViewModel>();
            services.AddTransient<DebugScreenWindowViewModel>();
            services.AddTransient<DebugViewModel>();
            services.AddTransient<LoggingViewModel>();
            services.AddTransient<MainWindowViewModel>();
            services.AddTransient<PresetTestViewModel>();
            services.AddTransient<SettingsViewModel>();
            services.AddTransient<ThumbnailWindowViewModel>();
            services.AddTransient<TradeViewModel>();

            return services.BuildServiceProvider();
        }

        /// <summary>
        /// Dialogs take their colors from the theme itself and skip the overrides in App.xaml,
        /// so those are written to the theme as well.
        /// </summary>
        private void ApplyThemeOverridesToDialogs()
        {
            var theme = ThemeManager.Current.DetectTheme(this);
            if (theme is null) return;

            foreach (var key in Resources.Keys)
            {
                theme.Resources[key] = Resources[key];
            }
        }

        private void SetupExceptionHandling()
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                LogUnhandledException((Exception)e.ExceptionObject, "AppDomain.CurrentDomain.UnhandledException");

            DispatcherUnhandledException += (s, e) =>
            {
                LogUnhandledException(e.Exception, "Application.Current.DispatcherUnhandledException");
                e.Handled = true;
            };

            TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                LogUnhandledException(e.Exception, "TaskScheduler.UnobservedTaskException");
                e.SetObserved();
            };
        }

        private void LogUnhandledException(Exception exception, string source)
        {
            string message = $"Unhandled exception ({source})";
            try
            {
                System.Reflection.AssemblyName assemblyName = System.Reflection.Assembly.GetExecutingAssembly().GetName();
                message = string.Format("Unhandled exception in {0} v{1}", assemblyName.Name, assemblyName.Version);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Exception in LogUnhandledException");
            }
            finally
            {
                _logger.Error(exception, message);
            }
        }

        #endregion
    }
}
