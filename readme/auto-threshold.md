# Automatic brightness threshold

## Problem

Affix bullets, splitters, aspects and sockets are matched after binarizing the tooltip and the template images with `ThresholdMin`. A single global value does not work for every feature or every PC (HDR, gamma, capture scaling, GPU/driver differences):

- Reproduced on a 2560x1440 capture with the `1440p_SMF` preset: affix bullets only match at roughly 70-90, while splitters only match at roughly 40-60. Above ~80 the splitter templates binarize to a flat color and "match" everywhere.
- Users saw only some affixes detected, and changing the slider only changed *which* ones.
- A wrong splitter position made `FindItemTypesPower` build an invalid rectangle, so `Image.GetSubRect` threw `CvException` on every scan.

## Fix

- Affix-bullet and splitter detection now sweep thresholds 40-110 (step 5) per tooltip, using the raw (unbinarized) templates, and keep the threshold that finds the most distinct rows. The configured `ThresholdMin` is evaluated first and wins ties.
- Templates that binarize to a single flat color are skipped, and results with 20 or more matches are treated as degenerate.
- Changing the threshold in the debug view sets `IsAutoThresholdEnabled = false`, restoring the old fixed-threshold behavior.
- `FindItemTypesPower` clamps its area to the tooltip bounds so it can no longer throw.

## Related note

If the game window and the captured screen differ in size (for example 125% Windows scaling with a DPI-unaware process), template matching fails regardless of the threshold. Running the app DPI-aware avoids this.
