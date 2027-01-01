<!-- Fragment of fix round AJ for docs/RHINO_VERIFICATION.md: add after CO-106 and widen the list of blocks at the top to CO-107. -->

### CO-107. Picture effects: lens blur, white balance, glow, corners, fog and clouds

Why this step: these were checked only on pictures made without Rhino. The Rhino window and dialogs never ran here.

**Do and expect:** Open a model with terrain, a few buildings and trees, set a perspective view that shows some sky, and run *TerrainRenderImage* with Draft quality. Under *More settings* look for *Focus distance*, *White balance*, *Glow around bright light*, *Darkened corners*, *Fog visibility* and *Drawn clouds*. (a) All at 0: the picture is as before. (b) *Drawn clouds* 0.5: separate clouds in the sky. (c) *Fog visibility* about three times the size of the model: far things fade, near things stay clear. (d) *White balance* 3000, then 10000: bluer, then warmer. (e) *Darkened corners* 0.4 and *Glow* 0.4 with *Brightness* +1. (f) A *Lens size for blur* above 0 with a *Focus distance* equal to the distance of one building: that building is sharp, others are not. (g) Run `TerrainRenderLive` and change one of these settings: the picture follows.

**Send back:** the pictures of (a) to (f), and any setting that is missing from the dialog or does nothing.
