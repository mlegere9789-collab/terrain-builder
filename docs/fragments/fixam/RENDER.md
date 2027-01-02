<!-- Fragment of fix round AM for docs/RENDER.md: insert as a section before "## Limits (honest)". Also: in "Picture effects", after "Bloom is not lens flare (no streaks or ghosts)." add "`--flare` draws one, see below."; in the panorama section, "All four are command line only, mono only" becomes "All four are command line only (stereo: see below)". -->

## Stereo pictures and lens flare (`terra render`)

Command line only; no Rhino command or dialog has these options.

**Stereo** (`--stereo [--ipd METRES]`, for a headset or a stereo viewer). `terra render image` writes the two eyes side by side (left eye left), twice as wide as `--width`; `terra render panorama` writes two equirectangles over and under (left eye on top), so the picture is as high as it is wide; `image --view panorama` does the same. The eyes are the camera moved half the eye distance to each side along its right vector. The default distance is 0.064 m; 0 to 1 m is accepted (the number is in metres, so a value typed in millimetres is refused). In a perspective view both eyes look at the same target, so what stands at the distance of the target appears at the depth of the screen. Each half is a full picture: the command takes twice as long. With `--hdr` the HDR file has the same layout.

Limits of the stereo pictures:
* **The panorama is not an omni-directional stereo panorama.** It is two ordinary panoramas from two fixed points with parallel forward directions. Depth is right looking forward, fades towards the sides, disappears at 90 degrees and is reversed straight behind.
* Views from far away (for example the aerial view) show almost no difference at 64 mm, as for real eyes. A larger `--ipd` makes the model look like a miniature.
* Nothing limits how near an object may be; something very close to the camera is uncomfortable to look at.
* No cube faces, no stereo for `batch`, `walkthrough` or `animate`. No headset metadata is written into the file: tell the viewer program that it is side by side or over and under.
* Not viewed in a headset. No headset, Rhino or graphics card was used; the tests compare pixels.

**Lens flare** (`--flare`, off by default): when the sun is inside a perspective picture and nothing in the scene stands between it and the camera, a glow, six streaks and three round ghosts are added. It works with `image`, `batch`, `walkthrough` and `animate`; `panorama` and `export` refuse it. It only adds light. It is a drawing, not a simulation of a lens: the strength is fixed, the visibility is decided by one ray to the middle of the sun (so it is on or off, with no fading at an edge; a window pane counts as open or closed the way the renderer treats shadow rays), drawn clouds dim it, fog does not, and there is none for the moon. The HDR file does not contain it. Not in the progressive window.
