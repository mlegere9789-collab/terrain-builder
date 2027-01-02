<!-- Fragment of fix round AM for docs/RHINO_VERIFICATION.md (owner step). -->

### CO-109 Stereo pictures and the lens flare seen by a person

Why this step: the pictures are made by the command line, and they were only compared pixel by pixel. Nobody has looked at them in a headset.

**Do and expect:** (a) Make a side-by-side picture with `terra render image --view street --stereo` (with your place) and open it in a stereo picture viewer of a headset, set to side by side: near things stand in front of far things, no double vision on the main subject, left and right not swapped. (b) Make `terra render panorama --stereo` and open it as a 360 degree over and under picture: depth is good looking forward; note how it looks to the sides and behind (it is expected to be weak at the sides and reversed behind). (c) Turn the view towards a low sun and add `--flare`: streaks and round ghosts appear around the sun; turn away: none.

**Send back:** what you saw for (a), (b) and (c), the headset or viewer used, and one screenshot of (c).
