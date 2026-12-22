# Tutorial guide PDF

Builds the Windows 11 tutorial guide (cover, table of contents with page numbers, part A = docs/START_HERE.md, part B = docs/RHINO_VERIFICATION.md).
Needs pandoc, Node with Playwright (Chromium) and poppler-utils (pdftotext, pdfinfo). Run in an empty scratch folder:

    python3 <repo>/tools/guide/build.py            # pass 1: guide.html with placeholder page numbers
    node <repo>/tools/guide/render.js $PWD/guide.html $PWD/pass1.pdf
    python3 <repo>/tools/guide/pages.py            # reads pass1.pdf, writes pages.json
    python3 <repo>/tools/guide/build.py use        # pass 2: real page numbers
    node <repo>/tools/guide/render.js $PWD/guide.html $PWD/Terrain_Builder_Tutorial_Guide_Windows11.pdf

The generated PDF is not kept in the repository.
