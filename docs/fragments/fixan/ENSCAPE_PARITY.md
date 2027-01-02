<!-- Fragment of lane AN for docs/ENSCAPE_PARITY.md: replace the three rows with the same first cell. -->

| Feature | Status | Where | Proof |
|---|---|---|---|
| Clouds | partial: one flat layer that shades the direct sunlight on the ground; no motion | `SkyModel.cs`, `--clouds` | `CloudsBreakUpTheSkyTheSameWayEveryTimeAndOnlyWhenAsked`, `GroundUnderACloudIsDarkerThanGroundInAGap` |
| Moon (direction and phase) | have (with a decorative star field) | `--moon`, `Terra.Sun/Lunar.cs`, `SkyModel.cs` | `TheLightComesFromTheDirectionOfTheMoonNotOfTheSun`, `ThePhaseDecidesHowMuchLightTheMoonGives`, `WithTheMoonTheStarsFollowTheRealSunAndDimWithAFullMoon` |
| Light through glass | partial: thin panes and smooth solid glass pass sunlight in a straight line; rough solid glass blocks it; no bending of the shadow ray | `Bsdf.cs`, `PathTracer.cs`, `RENDER.md` | `SunlightCrossesAThinWindowAndIsDimmedByIt`, `ARoomBehindAGlassBoxIsBrighterThanBehindABlackBoxAndDarkerThanOpenAir` |
