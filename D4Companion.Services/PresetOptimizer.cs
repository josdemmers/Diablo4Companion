using D4Companion.Entities;
using D4Companion.Helpers;
using D4Companion.Interfaces;
using Emgu.CV;
using Emgu.CV.CvEnum;
using Emgu.CV.Structure;
using Microsoft.Extensions.Logging;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace D4Companion.Services
{
    /// <summary>
    /// Finds the best brightness threshold for icon detection.
    /// The detection is a deliberate copy of ScreenProcessHandler, limited to the tooltip and icon locations.
    /// </summary>
    public class PresetOptimizer : IPresetOptimizer
    {
        private const double Epsilon = 1e-9;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        private readonly ILogger _logger;
        private readonly ISettingsManager _settingsManager;
        private readonly ISystemPresetManager _systemPresetManager;

        // Start of Constructors region

        #region Constructors

        public PresetOptimizer(ILogger<PresetOptimizer> logger, ISettingsManager settingsManager, ISystemPresetManager systemPresetManager)
        {
            // Init services
            _logger = logger;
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

        public OptimizerAnnotation? LoadAnnotation(string screenshot)
        {
            string fileName = GetAnnotationFileName(screenshot);
            if (!File.Exists(fileName)) return null;

            try
            {
                return JsonSerializer.Deserialize<OptimizerAnnotation>(File.ReadAllText(fileName), JsonOptions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Invalid annotation file: {fileName}");
                return null;
            }
        }

        public void SaveAnnotation(string screenshot, OptimizerAnnotation annotation)
        {
            File.WriteAllText(GetAnnotationFileName(screenshot), JsonSerializer.Serialize(annotation, JsonOptions));
        }

        public OptimizerDetection Analyze(string screenshot, int threshold)
        {
            using var templates = LoadTemplates();
            using var screen = LoadScreen(screenshot, templates);
            return Detect(screen, templates, threshold);
        }

        public Task<List<OptimizerSweepResult>> RunSweepAsync(IReadOnlyList<string> screenshots, int minimum, int maximum, int step,
            IProgress<double>? progress, CancellationToken cancellationToken)
        {
            return Task.Run(() => RunSweep(screenshots, minimum, maximum, Math.Max(1, step), progress, cancellationToken), cancellationToken);
        }

        private static string GetAnnotationFileName(string screenshot) => $"{screenshot}.icons.json";

        private List<OptimizerSweepResult> RunSweep(IReadOnlyList<string> screenshots, int minimum, int maximum, int step,
            IProgress<double>? progress, CancellationToken cancellationToken)
        {
            var verified = screenshots
                .Select(file => (File: file, Annotation: LoadAnnotation(file)))
                .Where(s => s.Annotation?.IsVerified == true)
                .ToList();
            if (verified.Count == 0 || minimum > maximum) return new List<OptimizerSweepResult>();

            using var templates = LoadTemplates();
            var screens = new List<OptimizerScreen>();
            var results = new SortedDictionary<int, OptimizerSweepResult>();

            try
            {
                // Finding the tooltip does not depend on the threshold, so it is done once.
                foreach (var screenshot in verified)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    screens.Add(LoadScreen(screenshot.File, templates));
                }

                void Test(List<int> thresholds, double progressStart, double progressSize)
                {
                    var tested = new OptimizerSweepResult[thresholds.Count];
                    int done = 0;

                    Parallel.For(0, thresholds.Count, new ParallelOptions { CancellationToken = cancellationToken }, i =>
                    {
                        var result = new OptimizerSweepResult
                        {
                            Threshold = thresholds[i],
                            Scores = Enum.GetValues<OptimizerIconType>().ToDictionary(type => type, type => new OptimizerScore())
                        };

                        var measurements = new List<OptimizerTemplateSimilarity>();
                        for (int s = 0; s < screens.Count; s++)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            var detection = Detect(screens[s], templates, thresholds[i], verified[s].Annotation!.Icons);
                            measurements.AddRange(detection.Measurements);
                            foreach (var score in Score(verified[s].Annotation!.Icons, detection.Icons))
                            {
                                result.Scores[score.Key].Add(score.Value);
                            }
                        }

                        // The best icon, as a template only has to match its own kind of icon.
                        result.Similarities = measurements
                            .GroupBy(m => (m.Template, m.Type))
                            .Select(g => new OptimizerTemplateSimilarity(g.Key.Template, g.Key.Type, g.Min(m => m.Similarity)))
                            .OrderBy(m => m.Template)
                            .ToList();

                        tested[i] = result;
                        progress?.Report(progressStart + progressSize * Interlocked.Increment(ref done) / thresholds.Count);
                    });

                    foreach (var result in tested) results[result.Threshold] = result;
                }

                var coarse = new List<int>();
                for (int threshold = minimum; threshold < maximum; threshold += step) coarse.Add(threshold);
                coarse.Add(maximum);
                // With a step of one everything is tested at once, there is no second pass.
                double coarseShare = step == 1 ? 1 : 0.5;
                Test(coarse, 0, coarseShare);

                var fine = FindBestRanges(results.Values.ToList())
                    .SelectMany(range =>
                    {
                        int start = Math.Max(minimum, range[0].Threshold - step + 1);
                        int end = Math.Min(maximum, range[^1].Threshold + step - 1);
                        return Enumerable.Range(start, end - start + 1);
                    })
                    .Distinct()
                    .Where(threshold => !results.ContainsKey(threshold))
                    .ToList();
                Test(fine, coarseShare, 1 - coarseShare);
                progress?.Report(1);
            }
            finally
            {
                screens.ForEach(s => s.Dispose());
            }

            return results.Values.ToList();
        }

        private OptimizerTemplates LoadTemplates()
        {
            string preset = _settingsManager.Settings.SelectedSystemPreset;
            string directory = Path.Combine("Images", preset);
            if (!Directory.Exists(directory))
            {
                throw new DirectoryNotFoundException($"System preset not found at \"{directory}\". Go to settings to select one.");
            }

            var templates = new OptimizerTemplates();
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
                        templates.Tooltips.Add(EmguHelper.LoadGray(fileName));
                    }
                }
            }

            foreach (string fileName in Directory.EnumerateFiles(directory, "*.png"))
            {
                string name = Path.GetFileName(fileName).ToLower();
                OptimizerIconType? type =
                    name.Contains("dot-affixes_") ? OptimizerIconType.Affix :
                    name.Contains("dot-aspects_") ? OptimizerIconType.Aspect :
                    name.Contains("dot-splitter") ? OptimizerIconType.Splitter : null;

                if (type != null) templates.Icons.Add((type.Value, name, EmguHelper.LoadGray(fileName)));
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
        private OptimizerScreen LoadScreen(string screenshot, OptimizerTemplates templates)
        {
            using var gray = EmguHelper.LoadGray(screenshot);

            bool isControllerMode = _settingsManager.Settings.ControllerMode;
            int scanHeight = isControllerMode ? gray.Height : (int)(gray.Height * (_settingsManager.Settings.ScanHeight / 100.0));
            int offsetY = gray.Height - scanHeight;

            using var scanArea = EmguHelper.Crop(gray, new Rectangle(0, offsetY, gray.Width, scanHeight));

            double bestSimilarity = _settingsManager.Settings.ThresholdSimilarityTooltip;
            Point? bestLocation = null;
            foreach (var template in templates.Tooltips)
            {
                if (scanArea.Width < template.Width || scanArea.Height < template.Height) continue;

                var (similarity, location) = FindMatchTemplate(scanArea, template);
                if (similarity < bestSimilarity)
                {
                    bestSimilarity = similarity;
                    bestLocation = location;
                }
            }

            if (bestLocation is not { } match) return new OptimizerScreen(Rectangle.Empty, null);

            int width = Math.Min(_settingsManager.Settings.TooltipWidth, gray.Width - match.X);
            var tooltip = new Rectangle(match.X, 0, width, match.Y + offsetY);
            if (tooltip.Width <= 0 || tooltip.Height <= 0) return new OptimizerScreen(Rectangle.Empty, null);

            return new OptimizerScreen(tooltip, EmguHelper.Crop(gray, tooltip));
        }

        private OptimizerDetection Detect(OptimizerScreen screen, OptimizerTemplates templates, int threshold,
            IReadOnlyList<OptimizerIcon>? expected = null)
        {
            var detection = new OptimizerDetection { Tooltip = screen.Tooltip };
            foreach (var group in templates.Icons.GroupBy(t => t.Type))
            {
                detection.IconSizes[group.Key] = group.First().Image.Size;
            }

            if (screen.Image == null) return detection;

            double maxValue = _settingsManager.Settings.ThresholdMax;
            var thresholded = templates.Icons.ToDictionary(t => t.Name, t => (t.Type, Image: EmguHelper.ThresholdInv(t.Image, threshold, maxValue)));
            using var tooltip = EmguHelper.ThresholdInv(screen.Image, threshold, maxValue);

            try
            {
                int width = tooltip.Width;
                int height = tooltip.Height;

                List<OptimizerIcon> Find(OptimizerIconType type, Rectangle area, double maxSimilarity, int maxMatches)
                {
                    var icons = new List<OptimizerIcon>();
                    if (area.Width <= 0 || area.Height <= 0) return icons;

                    using var searchArea = EmguHelper.Crop(tooltip, area);
                    foreach (var template in thresholded.Values.Where(t => t.Type == type).Select(t => t.Image))
                    {
                        icons.AddRange(FindAll(searchArea, template, maxSimilarity, maxMatches).Select(m => new OptimizerIcon
                        {
                            Type = type,
                            X = area.X + m.Location.X,
                            Y = area.Y + m.Location.Y,
                            Width = template.Width,
                            Height = template.Height,
                            Similarity = m.Similarity
                        }));
                    }

                    return icons.OrderBy(i => i.Y).ToList();
                }

                var affixes = Find(OptimizerIconType.Affix, new Rectangle(0, 0, width / 7, height),
                    _settingsManager.Settings.ThresholdSimilarityAffixLocation, 20);
                var aspects = Find(OptimizerIconType.Aspect, new Rectangle(0, 0, width / 7, height),
                    _settingsManager.Settings.ThresholdSimilarityAspectLocation, 20);

                int splitterWidth = width / 7;
                var splitterArea = new Rectangle((width / 2) - (splitterWidth / 2), 0, splitterWidth, height);
                var splitters = Find(OptimizerIconType.Splitter, splitterArea,
                    _settingsManager.Settings.ThresholdSimilaritySplitterLocation, 20);

                // All matches are kept, unlike the live code which drops locations it considers invalid.
                var icons = affixes.Concat(aspects).Concat(splitters);

                detection.Icons = RemoveDuplicates(icons);
                foreach (var icon in detection.Icons) icon.X += screen.Tooltip.X;

                foreach (var icon in expected ?? Array.Empty<OptimizerIcon>())
                {
                    // Search a small area around the icon.
                    int margin = Math.Max(icon.Width, icon.Height) / 2;
                    var area = new Rectangle(icon.X - screen.Tooltip.X, icon.Y, icon.Width, icon.Height);
                    area.Inflate(margin, margin);
                    area.Intersect(new Rectangle(0, 0, width, height));
                    if (area.Width <= 0 || area.Height <= 0) continue;

                    using var searchArea = EmguHelper.Crop(tooltip, area);
                    foreach (var (name, type, template) in thresholded.Select(t => (t.Key, t.Value.Type, t.Value.Image)))
                    {
                        if (type != icon.Type || searchArea.Width < template.Width || searchArea.Height < template.Height) continue;
                        // A template without contrast matches every empty area perfectly.
                        if (IsBlank(template)) continue;

                        var similarity = FindMatchTemplate(searchArea, template).Similarity;
                        if (double.IsFinite(similarity)) detection.Measurements.Add(new OptimizerTemplateSimilarity(name, type, similarity));
                    }
                }
            }
            finally
            {
                foreach (var template in thresholded.Values) template.Image.Dispose();
            }

            return detection;
        }

        private static List<(double Similarity, Point Location)> FindAll(Mat source, Mat template, double maxSimilarity, int maxMatches)
        {
            var matches = new List<(double Similarity, Point Location)>();
            if (source.Width < template.Width || source.Height < template.Height) return matches;

            using var searchArea = source.Clone();
            for (int i = 0; i < maxMatches; i++)
            {
                var match = FindMatchTemplate(searchArea, template);
                if (!(match.Similarity < maxSimilarity)) break;

                matches.Add(match);
                // Mark location so that it's only detected once.
                CvInvoke.Rectangle(searchArea, new Rectangle(match.Location, template.Size), new MCvScalar(255, 255, 255), -1);
            }

            return matches;
        }

        private static bool IsBlank(Mat image)
        {
            var minVal = 0.0;
            var maxVal = 0.0;
            var minLoc = new Point();
            var maxLoc = new Point();
            CvInvoke.MinMaxLoc(image, ref minVal, ref maxVal, ref minLoc, ref maxLoc);

            return minVal == maxVal;
        }

        private static (double Similarity, Point Location) FindMatchTemplate(Mat image, Mat template)
        {
            var minVal = 0.0;
            var maxVal = 0.0;
            var minLoc = new Point();
            var maxLoc = new Point();
            using var result = new Mat();

            CvInvoke.MatchTemplate(image, template, result, TemplateMatchingType.SqdiffNormed);
            CvInvoke.MinMaxLoc(result, ref minVal, ref maxVal, ref minLoc, ref maxLoc);

            return (minVal, minLoc);
        }

        /// <summary>
        /// False when the preset name starts with another resolution, like 1440p, than the screenshot has.
        /// </summary>
        public bool IsResolutionMatch(string systemPreset, int screenshotHeight)
        {
            var match = Regex.Match(systemPreset, @"^(\d+)p");
            return !match.Success || int.Parse(match.Groups[1].Value) == screenshotHeight;
        }

        /// <summary>
        /// True when both icons are of the same type and the detected center lies close to the expected one.
        /// </summary>
        private static bool IsSameIcon(OptimizerIcon expected, OptimizerIcon detected)
        {
            if (expected.Type != detected.Type) return false;

            double tolerance = Math.Max(expected.Width, expected.Height) / 2.0;
            return Distance(expected, detected) <= tolerance;
        }

        /// <summary>
        /// Different templates can match the same icon. Keeps the best match of each.
        /// </summary>
        private static List<OptimizerIcon> RemoveDuplicates(IEnumerable<OptimizerIcon> icons)
        {
            var result = new List<OptimizerIcon>();
            foreach (var icon in icons.OrderBy(i => i.Similarity))
            {
                if (!result.Any(kept => IsSameIcon(kept, icon))) result.Add(icon);
            }

            return result.OrderBy(i => i.Y).ThenBy(i => i.X).ToList();
        }

        private static Dictionary<OptimizerIconType, OptimizerScore> Score(IReadOnlyList<OptimizerIcon> expected, IReadOnlyList<OptimizerIcon> detected)
        {
            var scores = Enum.GetValues<OptimizerIconType>().ToDictionary(type => type, type => new OptimizerScore());
            var unmatched = detected.ToList();

            foreach (var icon in expected)
            {
                var match = unmatched.Where(d => IsSameIcon(icon, d)).OrderBy(d => Distance(icon, d)).FirstOrDefault();
                if (match == null)
                {
                    scores[icon.Type].Missed++;
                    continue;
                }

                unmatched.Remove(match);
                scores[icon.Type].Found++;
                scores[icon.Type].SimilaritySum += match.Similarity;
            }

            foreach (var icon in unmatched)
            {
                scores[icon.Type].False++;
            }

            return scores;
        }

        /// <summary>
        /// Picks the middle of the widest range of thresholds that share the best score.
        /// Match quality decides between ranges of equal width.
        /// </summary>
        public OptimizerRecommendation? Recommend(IReadOnlyList<OptimizerSweepResult> results)
        {
            var ranges = FindBestRanges(results);
            if (ranges.Count == 0) return null;

            var range = ranges
                .OrderByDescending(r => r[^1].Threshold - r[0].Threshold)
                .ThenBy(r => r.Average(s => s.Total.MeanSimilarity))
                .First();

            double middle = (range[0].Threshold + range[^1].Threshold) / 2.0;
            var pick = range
                .OrderBy(r => Math.Abs(r.Threshold - middle))
                .ThenBy(r => r.Total.MeanSimilarity)
                .First();

            return new OptimizerRecommendation
            {
                Threshold = pick.Threshold,
                RangeStart = range[0].Threshold,
                RangeEnd = range[^1].Threshold,
                Score = pick.Total.Value
            };
        }

        /// <summary>
        /// Groups of consecutive tested thresholds that have the best score.
        /// </summary>
        private static List<List<OptimizerSweepResult>> FindBestRanges(IReadOnlyList<OptimizerSweepResult> results)
        {
            var ranges = new List<List<OptimizerSweepResult>>();
            // A sweep where nothing is found has no best threshold.
            if (results.Count == 0 || results.All(r => r.Total.Found == 0)) return ranges;

            double best = results.Max(r => r.Total.Value);
            List<OptimizerSweepResult>? current = null;

            foreach (var result in results.OrderBy(r => r.Threshold))
            {
                if (result.Total.Value < best - Epsilon)
                {
                    current = null;
                    continue;
                }

                if (current == null)
                {
                    current = new List<OptimizerSweepResult>();
                    ranges.Add(current);
                }

                current.Add(result);
            }

            return ranges;
        }

        private static double Distance(OptimizerIcon first, OptimizerIcon second)
        {
            var a = Center(first);
            var b = Center(second);
            return Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
        }

        private static PointF Center(OptimizerIcon icon) => new(icon.X + icon.Width / 2f, icon.Y + icon.Height / 2f);

        #endregion

        private sealed class OptimizerTemplates : IDisposable
        {
            public List<Mat> Tooltips { get; } = new();
            public List<(OptimizerIconType Type, string Name, Mat Image)> Icons { get; } = new();

            public void Dispose()
            {
                Tooltips.ForEach(t => t.Dispose());
                Icons.ForEach(i => i.Image.Dispose());
            }
        }

        private sealed class OptimizerScreen : IDisposable
        {
            public OptimizerScreen(Rectangle tooltip, Mat? image)
            {
                Tooltip = tooltip;
                Image = image;
            }

            public Rectangle Tooltip { get; }
            /// <summary>
            /// Grayscale tooltip, null when no tooltip was found.
            /// </summary>
            public Mat? Image { get; }

            public void Dispose() => Image?.Dispose();
        }
    }
}
