> Historical branch note; statuses and test counts are those of that branch. Current status: docs/FEATURE_STATUS.md.

# INTEGRATION - branch `photos` (C-08 Texture draping)

Everything below is Rhino-independent and tested here. Nothing in Terra.Rhino / Terra.UI / Terra.Plugin / Terra.Gh was touched.

## 1. What changed in shared files (small, surgical)
| File | Change |
|---|---|
| `src/Terra.Core/Options.cs` | `JobImage` and `TextureOptions` became `partial` (two words). All new members live in `src/Terra.Core/PhotoOptions.cs`. |
| `src/Terra.Pipeline/Pipeline.cs` | `ModelPart.Atlas` (`TextureSet?`) and `ModelPart.PhotoReport` (`PhotoReport?`); `LoadPhotos` uses the new loader (area window, GCPs, CRS, nodata colour) and skips `Role=="Camera"`; new `LoadCameraPhotos`; the photo block calls `PhotoTexture.Apply(..., cameras)` and logs the report lines; new messages through `PhotoMessages.Check`. |
| `src/Terra.Pipeline/Export.cs` | OBJ/PLY use the atlas when `part.Atlas != null` (texture images written next to the model); provenance JSON gets `photos` and `texture_files`. |
| `src/Terra.IO/Ingest.cs` | JPEG 2000 / WebP / TIFF photos are classified `Photo`; `.prj`, `.aux.xml`, `.bmpw .gfw .j2w .jp2w` are sidecars (no "will not be used" warning). |
| `src/Terra.IO/Terra.IO.csproj` | **StbImageSharp removed** (all decoding is now in Terra.IO). `THIRD-PARTY-NOTICES.md` updated. |
| `src/Terra.Cli/Program.cs` | `PhotoCli.Apply(job, args)` in `terra build`; photo lines printed. Options in `src/Terra.Cli/PhotoCli.cs`. |
| tests | `UploadAndPhotoTests.cs`: the old "rotated world file is refused" cases now test singular transforms only (rotation is supported); "several photos -> no UV" now expects an atlas; `.jp2` is a `Photo`. |

## 2. Public API the orchestrator needs
```csharp
// Job / options (all serialised in the .terrajob JSON; defaults keep the old behaviour)
job.Images.Add(new JobImage { Path = "ortho.jp2", Role = "Ortho",            // "Ortho" (default) or "Camera"
    Crs = "EPSG:4326",                  // only when no sidecar/tag says (null = from file, else stated assumption)
    Bounds = new[]{xmin,ymin,xmax,ymax}, FitToArea = true,                      // manual placement (Lambert-93)
    Gcps = {new GcpSpec{Col,Row,X,Y}, ...}, GcpModel = "Auto|Affine|Projective", // >= 3 control points (RMS reported)
    NoDataColor = new[]{0,0,0}, NoDataTolerance = 0 });
job.Images.Add(new JobImage { Path = "oblique.jpg", Role = "Camera", Camera = new CameraSpec {
    FocalPx = 1800 /* or FocalMm + SensorWidthMm */, Position = new[]{x,y,z}, YawDeg, PitchDeg, RollDeg, /* or Rotation (3x3) */
    K1, K2, P1, P2, Cx?, Cy?,           // optional distortion / principal point
    Gcps = { new GcpSpec{Col,Row,X,Y,Z}, ... } /* >= 6 non-coplanar -> DLT; with focal given >= 4 -> PnP */ }});
job.Texture = new TextureOptions {
    Mode = PhotoMode.Replace|Blend|Off, Opacity, ModulateHillshade,             // existing
    Output = TextureOutput.Auto,        // Auto: one north-up viewer-format photo in Lambert-93 = the photo itself (old behaviour), otherwise a cropped atlas
    TexturePixelSize = 0,               // metres per texel, 0 = finest photo pixel; raised automatically beyond MaxTotalPixels (64 M)
    MaxTextureSize = 4096,              // larger areas become several texture images
    TextureFormat = "png"|"jpeg", JpegQuality = 90, Padding = 2,
    Overlap = OverlapPolicy.FirstWins|LastWins|Feather|Average, FeatherPixels = 16,
    Uncovered = UncoveredPolicy.ElevationColors|Grey|Transparent,
    MinViewCosine = 0.12, CameraBlend = "Blend"|"Best", CameraBlendPower = 4 };
```
Pipeline output per `ModelPart`:
* `part.Colors` - per-vertex ARGB with photo colours baked (Rhino vertex colours; hillshade modulation / blend as before).
* `part.Atlas` (`Terra.Style.TextureSet`, null for the "photo itself" case):
  * `Tiles[i].Rgba/Width/Height/X0/Y1/PixelSize`, `TileBytes(i)` (PNG or JPEG bytes), `TriangleTile[t]` (tile of top-surface triangle t, -1 none), `CornerUv(t, x, y, VOrigin.Bottom|Top)`.
  * UV is the **planar projection of the SOURCE (Lambert-93) x,y**: `u=(x-X0)/(W*pixel)`, `v_top=(Y1-y)/(H*pixel)`; OBJ/PLY/3MF/Rhino use `v=1-v_top` (`VOrigin.Bottom`), glTF/DirectX use `v_top` (`VOrigin.Top`). The model transform (origin/rotation/scale/exaggeration) never changes UV (Z is not used).
  * **3MF**: use `TileBytes(i)` as the texture parts and `CornerUv(t, x, y)` for the three `tex2coord` of every top triangle t (triangles `0..part.TopTriangleCount-1`, vertices `part.Surface.Vertices` in source coordinates); walls/base have no texture.
  * **Stored with the model (.3dm)**: `byte[] payload = part.Atlas.Encode();` (or `EncodeBase64()` for a user string). It is a deterministic ZIP: `meta.json` (CRS, pixel size, tiles with origin/size/triangle counts, uv convention, per-photo sources with georeference/RMS/coverage, mode, uncovered policy, triangle->tile table) + the tile images. `TextureSet.Decode(payload)` restores tiles (RGBA) and metadata; `Decode(...).Encode()` returns the same bytes. Rhino: create one bitmap texture per tile, map with the per-corner UV (or planar mapping from the metadata).
* `part.Uv` (per-vertex, only when there is one texture) and `part.TextureImage` (the photo path, only for the "photo itself" case) - unchanged semantics.
* `part.PhotoReport` (`Terra.Style.PhotoReport`): `Photos[]` (name, role, format, size, georeference source, CRS, RMS in metres or camera reprojection RMS in px, ground pixel size, footprint, % of terrain covered, sha256, notes), `VertexCoveragePercent`, `AreaCoveragePercent`, `TexelCoveragePercent`, `Uncovered`/`UncoveredPolicyText`, texture kind/tiles/texel size, `ToLines()`. The same lines are in `res.Log` (stage `photo`), hence in every HTML report, and `photos` in `*.provenance.json`.
* Export: `ExportService.Export(res, part, path, "obj"|"ply")` writes `<stem>_texture.png` (or `_texture_{n}.png` / `.jpg`), `<stem>.mtl`, per-corner `vt`, one material per tile + `terra_base` for walls (PLY: `comment TextureFile`, per-face `texcoord` + `texnumber`).

Messages (catalogue style): `E210` no position, `E211` photo does not overlap the area, `E212` CRS not supported (set `PhotoCrs.External`), `E214` coplanar control points for a DLT, `W311` partial coverage, `W313` GCP residual > 2 pixels, `W314` camera RMS > 3 px, `W315` photo decimated. All photo notes (world file overrides tags, CRS assumed, nodata treated as transparent, EXIF orientation applied, ...) are `res.Log` lines.

## 3. Low-level APIs (useful for the Rhino side / UI)
* `Terra.IO.Imaging.Raster.Open(path|stream)` -> `IRasterSource { Width, Height, Format, HasAlpha, Tags (GeoTIFF/GeoJP2/GMLJP2), Orientation, ReadRgba(x0,y0,w,h,dst) }` - windowed 8-bit RGBA from PNG/JPEG/BMP/GIF/TIFF/BigTIFF/JP2/J2K. 16-bit samples map to 8 bit by `round(v*255/65535)`.
* `ImageLoader.Load(path, new ImageLoadOptions{...})` -> `GeoImage` (pixel->ground `PixelMap` affine/projective, `Crs`, `GroundToPixel`, `PixelToGround`, `Footprint()`, `TrySample`, `GeorefRmsMetres`, `Notes`). `ImageLoadOptions.Area` (Lambert-93 box) decodes only the needed window; `MaxPixels` decimates beyond the budget.
* `GeoRefSources` (world-file names/parse, .prj/.aux.xml, GeoTIFF tags), `GcpFit.Fit(gcps, GcpModel)`, `PhotoCrs.TryGet("EPSG:n")` (2154, 4326/4258/4171, 3857, UTM 326xx/327xx/25828-25838, 3942-3950). **CRS library hook**: set `PhotoCrs.External = id => IPhotoCrs?` when the CRS agent's library is merged (supply `ToLambert93/FromLambert93`); photos in any other EPSG then work unchanged.
* `CameraModel` (`FromSpec`, `EstimateDlt`, `EstimatePnP`, `Project`), `CameraPainter`, `AtlasBuilder.Build(AtlasRequest)`, `PngEncoder.Encode`, `JpegEncoder.Encode`.
* Pixel convention everywhere: **the centre of the first pixel is (0,0)**; world-file C,F is that centre; GeoTIFF PixelIsArea/PixelIsPoint are converted.

## 4. Determinism and limits
* Same inputs -> same bytes for atlas, payload, PNG tiles and OBJ/PLY, for any thread count (`AtlasBuilder.MaxDegreeOfParallelism` test hook). PNG/ZIP compression uses .NET's zlib; bytes are stable for one runtime version.
* Memory: windowed decoding - JPEG (sequential, restart markers used to skip rows; progressive keeps 8 bytes per block for sync), TIFF strips/tiles, JPEG 2000 tiles + code-blocks + wavelet support. A 20000x20000 image costs <30 MB for a 300x300 window (tests). Atlas budget `MaxTotalPixels` (64 M texels) and `MaxTextureSize`.
* Datum: WGS84, ETRS89 and RGF93 are treated as one datum (stated in the log line `PhotoCrs.DatumNote`); other datums need the CRS library through `PhotoCrs.External`.
* Not decoded: WebP, arithmetic-coded / lossless / 12-bit JPEG, CCITT TIFF, TIFF with FillOrder 2 or predictor 3 (float), uncompressed YCbCr TIFF. They produce `E110` with advice.

## 5. Tests and how the independent oracles are produced
`tools/photos/make_fixtures.py` (images; Pillow/libjpeg-turbo, OpenJPEG via glymur, tifffile, OpenCV, imagecodecs), `make_georef_fixtures.py` (GDAL via rasterio, PROJ via pyproj), `make_real_ortho.py` (real IGN DEM crop + hillshade orthophotos, scipy samples), `make_camera_reference.py` (OpenCV), `verify_drape.py` (independent re-reading of an exported textured OBJ). Fixtures are committed under `tests/Terra.Tests.Unit/Fixtures/{photos,georef,real,camera}`. New test files: `ImageFormatTests`, `PhotoGeorefTests`, `PhotoDrapeTests`, `CameraTests`, `LargeImageTests`, `PhotoPipelineTests`.
CLI: `terra build job.terrajob --out dir --export obj,ply --photo f.jp2 --photo-mode replace|blend|off [--photo-opacity x] [--photo-overlap first|last|feather|average] [--photo-crs EPSG:n] [--photo-bounds a,b,c,d | --photo-gcp col,row,x,y ... | --photo-fit] [--photo-nodata r,g,b] [--camera-photo f --camera-focal-px n --camera-pos x,y,z --camera-ypr y,p,r | --camera-gcp col,row,x,y,z ...] [--texture-pixel m] [--texture-max n] [--texture-format png|jpeg] [--texture-output auto|source|atlas] [--photo-uncovered elevation|grey|transparent] [--no-photo-hillshade]`.
