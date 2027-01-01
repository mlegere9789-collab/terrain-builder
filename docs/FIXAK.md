# Fix round AK: panorama, cube map, batch views, walkthrough with GIF

Branch `fixak`, from commit `326353a`. Rhino and Windows were never run. Command line only: no Rhino command and no dialog. Owner step: CO-108 (fragment). No new message code.

Already present before the round: the equirectangular camera and `--view panorama` of `terra render image`, and `terra render animate` (turntable, year, day; APNG). Added: `terra render panorama` (2:1, cube map), `batch`, `walkthrough`, an animated GIF writer.

Fragments in `docs/fragments/fixak/`: the section for `docs/RENDER.md` (includes the limits; MP4 is out of scope), CO-108, the traceability rows, the strings (also added as one trailing block to both string files, because the program reads them from there). The tests were written after the code; they were not run against the base commit, where the new types and commands do not exist.
