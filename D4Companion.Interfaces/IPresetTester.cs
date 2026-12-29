using D4Companion.Entities;

namespace D4Companion.Interfaces
{
    public interface IPresetTester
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
        /// Detects the icons on one screenshot and scores every icon template.
        /// </summary>
        PresetTestDetection Analyze(string screenshot);
    }
}
