<!-- Fragment of fix round AJ for docs/RENDER.md: add this section after "Pipeline" and correct the "Sky" line of "Limits" (drawn clouds and fog now exist). -->

## Picture effects

All are off (0) by default. Render settings: `LensRadiusM`, `FocusDistanceM`, `WhiteBalanceK`, `Bloom`, `Vignette`, `FogVisibilityM`, `Clouds`. Command line: `--aperture`, `--focus`, `--white-balance`, `--bloom`, `--vignette`, `--fog`, `--clouds`, and `--tonemap filmic|linear`. Exposure (`--exposure`, stops), the filmic curve and thin-lens depth of field existed before.

* **White balance** (2000 to 15000 K): the colour of light at that temperature is shown as neutral grey (6500 changes nothing); the luminance of grey is kept.
* **Bloom**: what is above white after exposure (capped at 60 times white) is blurred with a tight and a wide kernel and added back.
* **Vignette**: light times `1 - strength x r^2`, `r` = 1 at the corners.
* **Fog**: visibility V (2 percent contrast, extinction 3.912 / V) at the lowest point of the scene, thinning with height (scale 300 m). It acts between the camera and the first thing seen and takes the colour of the clear sky near the horizon.
* **Clouds**: value noise on a flat layer seen through the dome, lit by sun and sky; the seed is the picture seed.

White balance, bloom and vignette are applied when light becomes pixels, so the HDR file does not carry them and the live picture only redraws.

### Limits

Clouds do not shade the ground or dim the sunlight, do not move in an animation and are drawn as one flat layer. Fog does not dim sunlight or reflections, and there is no light shaft. Bloom is not lens flare (no streaks or ghosts). The glTF and USD exports carry none of these effects. Nothing here was run in Rhino or on Windows.
