<!-- Fragment of fix round AH for docs/RHINO_VERIFICATION.md: add after CO-105 and widen the list of blocks at the top to CO-106. -->

### CO-106. Text point files and ASCII grids: which coordinate system the list says, and from where

Why this step: the wizard window never ran in Rhino here. The decisions are tested without Rhino; only you can see the window and the chooser.

**Do and expect:** Take one small text point file (`.csv`, `.xyz` or `.txt`) and one ASCII grid (`.asc`), with their `.prj`. (a) Add them on the first page. Each line must end with "(from the .prj beside the file)" and name the system. (b) Rename the `.prj` files away, take the files out of the list and add them again. Each line must say "Coordinate system not known: choose one" and offer *Set the coordinate system...*. Choose a system: the line must say "(chosen by you)". (c) Put a `.prj` that holds any other text, for example the word "test". The line must say that the `.prj` beside the file cannot be read as a coordinate system, with no technical text. (d) With the good `.prj` back, use a job that already names another system for the file (in the job file or with `Place.Crs`), or add the files after using *Use the same for all files* with another system. If a note "you chose ..." appears, it must appear once on the line and say what to do.

**Send back:** a screenshot after (a), (b) and (c), and the exact text of the line in (d) if a note appeared.
