<!-- Fragment of lane AN for docs/RHINO_VERIFICATION.md: add after the last CO step and widen the list of blocks at the top to CO-110. -->

### CO-110. Cloud shadows on the ground and stars at night

Why this step: these were checked only on pictures made without Rhino. The Rhino window and dialogs never ran here.

**Do and expect:** Open a model with a large terrain (several hundred metres or more) and a few buildings, set a perspective view that shows the ground and some sky, and run `TerrainRenderImage` with Draft quality. (a) Choose a summer *Day of the study* and a *Time of day* of 12:00. Make one picture with *Drawn clouds* at 0 and one at 0.5 (under *More settings*). With clouds, parts of the ground can be in shadow. The patches are hundreds of metres wide: if the whole model looks the same, try other values of *Random seed*. (b) Choose a *Time of day* of 23:00, with *Drawn clouds* at 0 and *Clouds* at 0: small points of light show in the dark sky. (c) Set *Clouds* to 1: no points of light.

**Send back:** the pictures of (a), (b) and (c), and say if the points of light look like noise or if a shadow has a hard or odd edge.
