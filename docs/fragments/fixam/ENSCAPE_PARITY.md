<!-- Fragment of fix round AM for docs/ENSCAPE_PARITY.md: replace the three rows of the same feature, and add the new row. -->

| Feature | Status | Where | Proof |
|---|---|---|---|
| Bloom | have | `PictureEffects.cs` | `BloomSpreadsLightAroundABrightPixelAndLeavesADarkPictureAlone` |
| Lens flare | have (command line only; drawn glow, streaks and ghosts, not a lens simulation) | `PictureEffects.cs` (`LensFlare`), `--flare` | `WithTheSunInThePictureTheFlareBrightensItsSurroundingsAndDarkensNothing`, `AWallInFrontOfTheSunHidesTheFlare` |
| 360 degree panorama | have (mono; stereo over and under from two fixed points, not omni-directional) | `terra render panorama` | `CommandLinePanoramaWritesTheEquirectangleAndSixFaces`, `PanoramaIsOverAndUnder_TheEyesDiffer_AndNoEyeDistanceMakesThemTheSame` |
| VR | partial: stereo still pictures (side by side, over and under) for a viewer; no live headset view; never viewed in a headset | `StereoRig.cs`, `--stereo`, `--ipd` | `ImageIsSideBySide_TheEyesDiffer_AndNoEyeDistanceMakesThemTheSame` |
