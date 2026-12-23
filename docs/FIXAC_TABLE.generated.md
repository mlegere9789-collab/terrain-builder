| Shape | Code-blocks | File | First window of 600 x 600 cells (half way through the file) | A window elsewhere | The far end of the file | The first window again | A window inside it | Same window by a second reader of the same file in the same process | Header state peak | Process memory peak | Machine load average |
|---|---|---|---|---|---|---|---|---|---|---|---|
| R1: one tile, no precincts, 64 x 64 code-blocks | 53,469,352 | 27 MB | 22.3 s | 1.42 s | 14.0 s | 1.07 s | 0.03 s | 0.03 s | 4 MB | 237 MB | 3.10 to 2.72 |
| R2: one tile, no precincts, 32 x 32 code-blocks | 213,798,430 | 111 MB | 81.0 s | 3.31 s | 50.2 s | 3.39 s | 0.03 s | 0.02 s | 20 MB | 225 MB | 2.10 to 2.18 |
| R3: one tile, precincts of 256 x 256, 64 x 64 code-blocks | 53,469,352 | 151 MB | 30.2 s | 0.07 s | 18.4 s | 0.05 s | 0.03 s | 0.03 s | 0 MB | 203 MB | 2.26 to 2.16 |
| R4: 1,024 tiles of 16,384 x 16,384 (524,288 x 524,288), no precincts, 64 x 64 code-blocks | 67,127,296 | 33 MB | 0.71 s | 0.05 s | 0.31 s | 0.06 s | 0.02 s | 0.85 s | 0 MB | 163 MB | 2.44 to 2.44 |
