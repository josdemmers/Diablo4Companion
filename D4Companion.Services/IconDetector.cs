using Emgu.CV;
using Emgu.CV.CvEnum;
using Emgu.CV.Structure;
using System.Collections.Concurrent;
using System.Drawing;

namespace D4Companion.Services
{
    /// <summary>
    /// An icon found by <see cref="IconDetector"/>.
    /// </summary>
    /// <param name="Name">Name of the template that matches best.</param>
    /// <param name="Location">Position of the icon within the searched image.</param>
    /// <param name="Score">Correlation with the template, 1 is a perfect match.</param>
    public record IconMatch(string Name, Rectangle Location, double Score);

    /// <summary>
    /// Finds icons by correlating grayscale images. Unlike matching thresholded images this does not
    /// depend on the brightness threshold, and it copes with the softer icons of lower graphics settings.
    /// </summary>
    public static class IconDetector
    {
        // Ends the search when an extreme minimum score lets (almost) everything match.
        private const int MaxMatches = 20;

        /// <summary>
        /// Searches a grayscale image for all templates.
        /// Where templates overlap only the best match is kept.
        /// </summary>
        /// <param name="masks">Per template name the pixels to compare, templates without one are compared completely.</param>
        /// <returns>At most 20 matches, sorted from top to bottom.</returns>
        public static List<IconMatch> Find(Mat image, IEnumerable<KeyValuePair<string, Mat>> templates, double minScore,
            IReadOnlyDictionary<string, Mat>? masks = null)
        {
            var matches = new ConcurrentBag<IconMatch>();
            Parallel.ForEach(templates, template =>
            {
                var mask = masks?.GetValueOrDefault(template.Key);
                foreach (var match in FindTemplate(image, template.Key, template.Value, mask, minScore))
                {
                    matches.Add(match);
                }
            });

            var result = new List<IconMatch>();
            // The name makes the outcome independent of the order in which the templates finished.
            foreach (var match in matches.OrderByDescending(m => m.Score).ThenBy(m => m.Name, StringComparer.Ordinal))
            {
                if (result.Count >= MaxMatches) break;
                if (!result.Any(kept => IsOverlapping(kept.Location, match.Location))) result.Add(match);
            }

            return result.OrderBy(m => m.Location.Y).ThenBy(m => m.Location.X).ToList();
        }

        /// <summary>
        /// Best position of one template in the image, also when it is not good enough to be a match.
        /// Null when it can not be determined.
        /// </summary>
        public static (double Score, Point Location)? FindBest(Mat image, Mat template, Mat? mask = null)
        {
            if (!CanMatch(image, template, mask)) return null;

            using var scores = MatchScores(image, template, mask);
            return FindMaximum(scores);
        }

        private static List<IconMatch> FindTemplate(Mat image, string name, Mat template, Mat? mask, double minScore)
        {
            var matches = new List<IconMatch>();
            if (!CanMatch(image, template, mask)) return matches;

            using var scores = MatchScores(image, template, mask);

            while (matches.Count < MaxMatches)
            {
                var (score, location) = FindMaximum(scores);
                if (!(score > minScore)) break;

                matches.Add(new IconMatch(name, new Rectangle(location, template.Size), score));

                // Remove the scores around this location, so that it's only detected once.
                var area = new Rectangle(location.X - template.Width / 2, location.Y - template.Height / 2, template.Width, template.Height);
                CvInvoke.Rectangle(scores, area, new MCvScalar(-1), -1);
            }

            return matches;
        }

        private static Mat MatchScores(Mat image, Mat template, Mat? mask)
        {
            var scores = new Mat();
            CvInvoke.MatchTemplate(image, template, scores, TemplateMatchingType.CcoeffNormed, mask);

            // Flat areas can produce values that are not a number or far outside the valid range,
            // these would hide the real maximum.
            CvInvoke.PatchNaNs(scores, -1);
            CvInvoke.Threshold(scores, scores, 1.001, 0, ThresholdType.ToZeroInv);

            return scores;
        }

        private static bool CanMatch(Mat image, Mat template, Mat? mask)
        {
            if (image.Width < template.Width || image.Height < template.Height) return false;

            // A template without contrast correlates with everything.
            var minVal = 0.0;
            var maxVal = 0.0;
            var minLoc = new Point();
            var maxLoc = new Point();
            CvInvoke.MinMaxLoc(template, ref minVal, ref maxVal, ref minLoc, ref maxLoc, mask);

            return minVal != maxVal;
        }

        private static (double Value, Point Location) FindMaximum(Mat scores)
        {
            var minVal = 0.0;
            var maxVal = 0.0;
            var minLoc = new Point();
            var maxLoc = new Point();
            CvInvoke.MinMaxLoc(scores, ref minVal, ref maxVal, ref minLoc, ref maxLoc);

            return (maxVal, maxLoc);
        }

        private static bool IsOverlapping(Rectangle first, Rectangle second)
        {
            var overlap = Rectangle.Intersect(first, second);
            int smallest = Math.Min(first.Width * first.Height, second.Width * second.Height);
            return overlap.Width * overlap.Height * 2 > smallest;
        }
    }
}
