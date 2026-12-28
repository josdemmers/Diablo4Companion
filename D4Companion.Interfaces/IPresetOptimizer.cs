using D4Companion.Entities;

namespace D4Companion.Interfaces
{
    public interface IPresetOptimizer
    {
        /// <summary>
        /// Lists the png and jpg files in a folder.
        /// </summary>
        List<string> GetScreenshots(string folder);

        /// <summary>
        /// False when the preset name starts with another resolution, like 1440p, than the screenshot has.
        /// </summary>
        bool IsResolutionMatch(string systemPreset, int screenshotHeight);

        /// <summary>
        /// Picks the middle of the widest range of thresholds that share the best score.
        /// </summary>
        OptimizerRecommendation? Recommend(IReadOnlyList<OptimizerSweepResult> results);

        OptimizerAnnotation? LoadAnnotation(string screenshot);
        void SaveAnnotation(string screenshot, OptimizerAnnotation annotation);

        /// <summary>
        /// Detects the icons on one screenshot with the given brightness threshold.
        /// </summary>
        OptimizerDetection Analyze(string screenshot, int threshold);

        /// <summary>
        /// Scores all verified screenshots for a range of brightness thresholds,
        /// followed by steps of one around the best ranges.
        /// </summary>
        Task<List<OptimizerSweepResult>> RunSweepAsync(IReadOnlyList<string> screenshots, int minimum, int maximum, int step,
            IProgress<double>? progress, CancellationToken cancellationToken);
    }
}
