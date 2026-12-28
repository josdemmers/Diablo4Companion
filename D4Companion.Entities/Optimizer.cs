using System.Drawing;

namespace D4Companion.Entities
{
    public enum OptimizerIconType
    {
        Affix,
        Aspect,
        Splitter
    }

    /// <summary>
    /// An icon on a screenshot. Coordinates are in screenshot pixels.
    /// </summary>
    public class OptimizerIcon
    {
        public OptimizerIconType Type { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        /// <summary>
        /// Difference with the template, lower is better. Zero for icons added by hand.
        /// </summary>
        public double Similarity { get; set; }
    }

    /// <summary>
    /// The correct answers for one screenshot.
    /// </summary>
    public class OptimizerAnnotation
    {
        public bool IsVerified { get; set; }
        public List<OptimizerIcon> Icons { get; set; } = new();
    }

    public class OptimizerDetection
    {
        /// <summary>
        /// The tooltip area of the screenshot. Empty when no tooltip was found.
        /// </summary>
        public Rectangle Tooltip { get; set; } = Rectangle.Empty;
        public List<OptimizerIcon> Icons { get; set; } = new();
        /// <summary>
        /// Template size per icon type, used for icons that are added by hand.
        /// </summary>
        public Dictionary<OptimizerIconType, Size> IconSizes { get; set; } = new();
        /// <summary>
        /// Best similarity of each template at the position of each expected icon,
        /// also when it is above the similarity threshold.
        /// </summary>
        public List<OptimizerTemplateSimilarity> Measurements { get; set; } = new();
    }

    public record OptimizerTemplateSimilarity(string Template, OptimizerIconType Type, double Similarity);

    public class OptimizerScore
    {
        public int Found { get; set; }
        public int Missed { get; set; }
        public int False { get; set; }
        /// <summary>
        /// Sum of the similarity values of the found icons.
        /// </summary>
        public double SimilaritySum { get; set; }

        public double Value => Found + Missed + False == 0 ? 1.0 : (double)Found / (Found + Missed + False);
        public double MeanSimilarity => Found == 0 ? 1.0 : SimilaritySum / Found;

        public void Add(OptimizerScore other)
        {
            Found += other.Found;
            Missed += other.Missed;
            False += other.False;
            SimilaritySum += other.SimilaritySum;
        }
    }

    public class OptimizerSweepResult
    {
        public int Threshold { get; set; }
        public Dictionary<OptimizerIconType, OptimizerScore> Scores { get; set; } = new();
        /// <summary>
        /// Per template the similarity of its best matching expected icon, lower is better.
        /// </summary>
        public List<OptimizerTemplateSimilarity> Similarities { get; set; } = new();

        public OptimizerScore Total
        {
            get
            {
                var total = new OptimizerScore();
                foreach (var score in Scores.Values) total.Add(score);
                return total;
            }
        }
    }

    public class OptimizerRecommendation
    {
        public int Threshold { get; set; }
        public int RangeStart { get; set; }
        public int RangeEnd { get; set; }
        public double Score { get; set; }
    }
}
