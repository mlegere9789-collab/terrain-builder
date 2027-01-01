<!-- Fragment of fix round AK for docs/RENDER.md: insert as a section before "## Limits (honest)". -->

## Panorama, cube map, batch of views and walkthrough (`terra render`)

All four are command line only, mono only, and use the same scene, sun, sky and quality options as `terra render image`. The equirectangular panorama picture itself already existed (`terra render image --view panorama --aspect 2:1`).

* `panorama (--out p.png | --cube folder [--face PX]) [--azimuth DEG] [--eye x,y,z] [--width PX]`: the equirectangular picture, always 2:1 (the middle column looks forward, both edges straight back), and/or the six 90 degree faces `cube_front|right|back|left|up|down.png` (default face: a quarter of the width). The up face has the back of the scene at its top edge, the down face the front. Forward is the bearing opposite to `--azimuth`. Without `--eye` the eye stands 1.7 m above the ground in the middle of the scene (inside a building if one stands there). Known, not changed here: the older `image --view panorama` and `street` views measure their height from the lowest point of the scene, so on hilly ground (the demo scene) the panorama view is under the ground and black.
* `batch --views views.json --out folder`: one PNG per named view. `{"views":[{"name":"north","view":"street","azimuth":0},{"name":"corner","eye":[-40,-40,20],"target":[0,0,2],"fov":50}]}`. A name may hold letters, digits, spaces, `-` and `_`. The whole file is checked before the first picture.
* `walkthrough --path path.json --out folder [--frames N] [--fps N]`: `{"waypoints":[{"eye":[x,y,z],"target":[x,y,z],"fov":60}, ...]}`. The camera follows a centripetal Catmull-Rom curve through the waypoints; each waypoint is exactly one frame. Writes `frame_0001.png` ... and `walkthrough.gif`.

Coordinates are scene metres, Z up; `batch` and `walkthrough` print the extent of the scene. Nothing checks that a path does not go through a building or below the ground. The sun and the season are those of one moment.

**GIF**: written by `Terra.Render/Gif.cs`. One palette of 256 colours for the whole animation, no dithering (smooth skies can show bands), frame times in hundredths of a second, at least 2 (24 fps plays at 25). **MP4 and other video files are not written**: there is no video encoder in the program. Use the numbered frames in a video editor.

Each picture simplifies the scene for its own camera and builds its own acceleration structure, so a long walkthrough costs that setup once per frame. The denoiser and any effect applied per picture do not know about the neighbouring cube face, so a faint seam is possible.
