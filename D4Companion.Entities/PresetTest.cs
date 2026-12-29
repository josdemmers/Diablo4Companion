using System.Drawing;

namespace D4Companion.Entities
{
    public enum PresetTestIconType
    {
        Affix,
        Aspect,
        Splitter,
        Socket,
        /// <summary>
        /// The button prompts that mark the bottom of the tooltip. They are scored, not boxed.
        /// </summary>
        Tooltip
    }

    /// <summary>
    /// An icon found on a screenshot. Coordinates are in screenshot pixels.
    /// </summary>
    public class PresetTestIcon
    {
        public PresetTestIconType Type { get; set; }
        public string Template { get; set; } = string.Empty;
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        /// <summary>
        /// Correlation with the template, higher is better.
        /// </summary>
        public double Score { get; set; }
    }

    public class PresetTestDetection
    {
        /// <summary>
        /// The tooltip area of the screenshot. Empty when no tooltip was found.
        /// </summary>
        public Rectangle Tooltip { get; set; } = Rectangle.Empty;
        public List<PresetTestIcon> Icons { get; set; } = new();
        /// <summary>
        /// Best score of each template, also when it is below the minimum score.
        /// </summary>
        public List<PresetTestTemplateScore> TemplateScores { get; set; } = new();
    }

    public record PresetTestTemplateScore(string Template, PresetTestIconType Type, double Score, double MinimumScore);
}
