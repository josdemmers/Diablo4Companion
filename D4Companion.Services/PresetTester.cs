using D4Companion.Entities;
using D4Companion.Helpers;
using D4Companion.Interfaces;
using Emgu.CV;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;

namespace D4Companion.Services
{
    /// <summary>
    /// Shows how well the icon templates of the selected system preset match a screenshot.
    /// The tooltip search is a copy of ScreenProcessHandler, the icons are found by the same <see cref="IconDetector"/>.
    /// </summary>
    public class PresetTester : IPresetTester
    {
        private readonly ISettingsManager _settingsManager;
        private readonly ISystemPresetManager _systemPresetManager;

        // Start of Constructors region

        #region Constructors

        public PresetTester(ISettingsManager settingsManager, ISystemPresetManager systemPresetManager)
        {
            // Init services
            _settingsManager = settingsManager;
            _systemPresetManager = systemPresetManager;
        }

        #endregion

        // Start of Methods region

        #region Methods

        public List<string> GetScreenshots(string folder)
        {
            if (!Directory.Exists(folder)) return new List<string>();

            return Directory.EnumerateFiles(folder)
                .Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public PresetTestDetection Analyze(string screenshot)
        {
            using var templates = LoadTemplates();
            using var screen = LoadScreen(screenshot, templates);
            return Detect(screen, templates);
        }

        private PresetTestTemplates LoadTemplates()
        {
            string preset = _settingsManager.Settings.SelectedSystemPreset;
            string directory = Path.Combine("Images", preset);
            if (!Directory.Exists(directory))
            {
                throw new DirectoryNotFoundException($"System preset not found at \"{directory}\". Go to settings to select one.");
            }

            var templates = new PresetTestTemplates();
            string tooltipDirectory = Path.Combine(directory, "Tooltips");
            if (Directory.Exists(tooltipDirectory))
            {
                var files = Directory.EnumerateFiles(tooltipDirectory, "*.png").ToList();
                var prefixes = _settingsManager.Settings.ControllerMode ? new[] { "tooltip_gc_", "tooltip_kb_" } : new[] { "tooltip_kb_" };
                foreach (string prefix in prefixes)
                {
                    var candidates = FilterLanguage(files.Where(f => Path.GetFileName(f).StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList());
                    foreach (string fileName in candidates)
                    {
                        if (_settingsManager.Settings.ControllerMode && !_systemPresetManager.IsControllerActive(Path.GetFileName(fileName).ToLower())) continue;
                        templates.Tooltips.Add((Path.GetFileName(fileName).ToLower(), EmguHelper.LoadGray(fileName)));
                    }
                }
            }

            foreach (string fileName in Directory.EnumerateFiles(directory, "*.png"))
            {
                string name = Path.GetFileName(fileName).ToLower();
                PresetTestIconType? type =
                    name.Contains("dot-affixes_") ? PresetTestIconType.Affix :
                    name.Contains("dot-aspects_") ? PresetTestIconType.Aspect :
                    name.Contains("dot-splitter") ? PresetTestIconType.Splitter :
                    name.Contains("dot-socket_") ? PresetTestIconType.Socket : null;

                if (type == null || name.EndsWith("_mask.png")) continue;

                // Socket templates are only compared outside of the gem, and are skipped without a mask.
                if (type == PresetTestIconType.Socket)
                {
                    string maskFileName = Path.Combine(directory, $"{Path.GetFileNameWithoutExtension(fileName)}_mask.png");
                    if (!File.Exists(maskFileName)) continue;

                    templates.Masks[name] = EmguHelper.LoadGray(maskFileName);
                }

                templates.Icons.Add((type.Value, name, EmguHelper.LoadGray(fileName)));
            }

            return templates;
        }

        private List<string> FilterLanguage(List<string> files)
        {
            string language = _settingsManager.Settings.SelectedAffixLanguage;
            var specific = files.Where(f => f.Contains($"_{language}", StringComparison.OrdinalIgnoreCase)).ToList();
            if (specific.Count > 0) return specific;

            string[] languages = { "deDE", "enUS", "esES", "esMX", "frFR", "itIT", "jaJP", "koKR", "plPL", "ptBR", "ruRU", "trTR", "zhCN", "zhTW" };
            return files.Where(f => !languages.Any(l => f.Contains(l, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        /// <summary>
        /// Loads a screenshot and crops it to the tooltip.
        /// Unlike the live search the full width is scanned, a screenshot has no mouse position.
        /// </summary>
        private PresetTestScreen LoadScreen(string screenshot, PresetTestTemplates templates)
        {
            using var gray = EmguHelper.LoadGray(screenshot);

            bool isControllerMode = _settingsManager.Settings.ControllerMode;
            int scanHeight = isControllerMode ? gray.Height : (int)(gray.Height * (_settingsManager.Settings.ScanHeight / 100.0));
            int offsetY = gray.Height - scanHeight;

            using var scanArea = EmguHelper.Crop(gray, new Rectangle(0, offsetY, gray.Width, scanHeight));

            double bestScore = _settingsManager.Settings.ThresholdScoreTooltip;
            Point? bestLocation = null;
            var scores = new List<PresetTestTemplateScore>();
            foreach (var (name, template) in templates.Tooltips.OrderBy(t => t.Name, StringComparer.Ordinal))
            {
                if (IconDetector.FindBest(scanArea, template) is not var (score, location)) continue;

                scores.Add(new PresetTestTemplateScore(name, PresetTestIconType.Tooltip, score, _settingsManager.Settings.ThresholdScoreTooltip));
                if (score > bestScore)
                {
                    bestScore = score;
                    bestLocation = location;
                }
            }

            if (bestLocation is not { } match) return new PresetTestScreen(Rectangle.Empty, null, scores);

            int width = Math.Min(_settingsManager.Settings.TooltipWidth, gray.Width - match.X);
            var tooltip = new Rectangle(match.X, 0, width, match.Y + offsetY);
            if (tooltip.Width <= 0 || tooltip.Height <= 0) return new PresetTestScreen(Rectangle.Empty, null, scores);

            return new PresetTestScreen(tooltip, EmguHelper.Crop(gray, tooltip), scores);
        }

        private PresetTestDetection Detect(PresetTestScreen screen, PresetTestTemplates templates)
        {
            var detection = new PresetTestDetection { Tooltip = screen.Tooltip };
            if (screen.Image == null)
            {
                detection.TemplateScores.AddRange(screen.TooltipScores);
                return detection;
            }

            var settings = _settingsManager.Settings;
            var image = screen.Image;
            int width = image.Width;
            int height = image.Height;

            void Find(PresetTestIconType type, Rectangle area, double minScore, IReadOnlyDictionary<string, Mat>? masks = null)
            {
                if (area.Width <= 0 || area.Height <= 0) return;

                using var searchArea = EmguHelper.Crop(image, area);
                var candidates = templates.Icons.Where(t => t.Type == type).ToList();

                var matches = IconDetector.Find(searchArea, candidates.Select(t => KeyValuePair.Create(t.Name, t.Image)), minScore, masks);
                detection.Icons.AddRange(matches.Select(m => new PresetTestIcon
                {
                    Type = type,
                    Template = m.Name,
                    X = screen.Tooltip.X + area.X + m.Location.X,
                    Y = area.Y + m.Location.Y,
                    Width = m.Location.Width,
                    Height = m.Location.Height,
                    Score = m.Score
                }));

                foreach (var template in candidates.OrderBy(t => t.Name, StringComparer.Ordinal))
                {
                    if (IconDetector.FindBest(searchArea, template.Image, masks?.GetValueOrDefault(template.Name)) is var (score, _))
                    {
                        detection.TemplateScores.Add(new PresetTestTemplateScore(template.Name, type, score, minScore));
                    }
                }
            }

            int splitterWidth = width / 7;

            // All matches are kept, unlike the live code which drops locations it considers invalid.
            Find(PresetTestIconType.Affix, new Rectangle(0, 0, width / 7, height), settings.ThresholdScoreAffixLocation);
            Find(PresetTestIconType.Aspect, new Rectangle(0, 0, width / 7, height), settings.ThresholdScoreAspectLocation);
            Find(PresetTestIconType.Splitter, new Rectangle((width / 2) - (splitterWidth / 2), 0, splitterWidth, height), settings.ThresholdScoreSplitterLocation);

            // Sockets are below the aspect, or below the last affix when there is no aspect.
            var aspect = detection.Icons.FirstOrDefault(i => i.Type == PresetTestIconType.Aspect);
            var lastAffix = detection.Icons.LastOrDefault(i => i.Type == PresetTestIconType.Affix);
            int socketY = aspect?.Y ?? lastAffix?.Y ?? 0;
            Find(PresetTestIconType.Socket, new Rectangle(0, socketY, width / 5, height - socketY), settings.ThresholdScoreSocketLocation, templates.Masks);

            detection.TemplateScores.AddRange(screen.TooltipScores);

            return detection;
        }

        /// <summary>
        /// False when the preset name starts with another resolution, like 1440p, than the screenshot has.
        /// </summary>
        public bool IsResolutionMatch(string systemPreset, int screenshotHeight)
        {
            var match = Regex.Match(systemPreset, @"^(\d+)p");
            return !match.Success || int.Parse(match.Groups[1].Value) == screenshotHeight;
        }

        #endregion

        private sealed class PresetTestTemplates : IDisposable
        {
            public List<(string Name, Mat Image)> Tooltips { get; } = new();
            public List<(PresetTestIconType Type, string Name, Mat Image)> Icons { get; } = new();
            public Dictionary<string, Mat> Masks { get; } = new();

            public void Dispose()
            {
                Tooltips.ForEach(t => t.Image.Dispose());
                Icons.ForEach(i => i.Image.Dispose());
                foreach (var mask in Masks.Values) mask.Dispose();
            }
        }

        private sealed class PresetTestScreen : IDisposable
        {
            public PresetTestScreen(Rectangle tooltip, Mat? image, List<PresetTestTemplateScore> tooltipScores)
            {
                TooltipScores = tooltipScores;
                Tooltip = tooltip;
                Image = image;
            }

            public Rectangle Tooltip { get; }
            public List<PresetTestTemplateScore> TooltipScores { get; }
            /// <summary>
            /// Grayscale tooltip, null when no tooltip was found.
            /// </summary>
            public Mat? Image { get; }

            public void Dispose() => Image?.Dispose();
        }
    }
}
