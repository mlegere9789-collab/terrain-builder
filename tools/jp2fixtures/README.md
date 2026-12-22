# JPEG 2000 test files (FixAA)

The decoder of `src/Terra.IO/Terra.IO.Jp2` is checked against **OpenJPEG** (the reference implementation of ISO/IEC 15444-1). The small files in `tests/data/jp2` were made with it:

1. Build the two test drivers against any libopenjp2 2.5.x (needs `openjpeg.h`, for example from the `libopenjp2-7-dev` package, or the header of the same release from github.com/uclouvain/openjpeg):

       gcc -O2 -o opjenc opjenc.c -lopenjp2 -lm
       gcc -O2 -o opjdec opjdec.c -lopenjp2 -lm

   `opjenc` writes a JPEG 2000 file from planar 32-bit integers with every coding option (`-n` resolutions, `-prog` progression, `-M` code-block style flags 1 bypass, 2 reset, 4 termall, 8 vertically causal, 16 predictable termination, 32 segmentation symbols, `-tw -th` tiles, `-TP R|L|C` tile-parts, `-prec_sizes` precincts, `-layers`, `-SOP -EPH -PLT -TLM`, `-I` 9/7, `-mct`, `-roic`, `-poc`, `-x0 -y0 -tx0 -ty0` offsets, `-dx -dy` sub-sampling). `opjdec` writes what OpenJPEG decodes (all components, optional reduction and window).

2. `OPJ_BIN=/path/to/the/two/drivers python3 make_fixtures.py ../../tests/data/jp2` writes the files, the expected samples (`expected.bin.gz`, decoded by OpenJPEG) and `manifest.json`. Needs numpy.

Nothing of OpenJPEG is shipped with the plug-in: only these test drivers and their output are in the repository.
