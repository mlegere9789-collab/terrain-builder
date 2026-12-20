# Third-party notices (software bill of materials, plan R-13 / SBOM)

Terrain Builder's own assemblies (Terra.*) reference only the .NET base class library (on the .NET Framework 4.8 build, additionally the Microsoft/.NET Foundation packages listed below that supply APIs .NET Framework lacks): image decoding (PNG, JPEG baseline/progressive, BMP, GIF, TIFF, JPEG 2000) is implemented in Terra.IO itself and no third-party image library is shipped.
RhinoCommon, Eto.Forms and Grasshopper are referenced at build time with `ExcludeAssets="runtime"`; they are provided by Rhino at run time.

| Component | Version | Licence | Use |
|---|---|---|---|
| RhinoCommon (McNeel) | 8.0.23304.9001 | MIT (McNeel SDK terms) | build-time reference |
| Eto.Forms (Picoe/McNeel) | 2.7.5 | BSD-3-Clause | build-time reference |
| Grasshopper SDK (McNeel) | 8.0.23304.9001 | McNeel SDK terms | build-time reference |
| System.Memory, System.Buffers, System.Numerics.Vectors, System.Runtime.CompilerServices.Unsafe, System.Threading.Tasks.Extensions, System.ValueTuple (Microsoft) | 4.5.5 / 4.5.5 / 4.5.0 / 6.0.0 / 4.5.4 / 4.5.x | MIT | net48 build only: shipped next to the plug-in (Span, ArrayPool, Vector, ...) |
| System.Text.Json, System.Text.Encodings.Web, Microsoft.Bcl.AsyncInterfaces (Microsoft) | 8.0.5 / 8.0.0 / 8.0.0 | MIT | net48 build only: shipped next to the plug-in (JSON job files and presets); the net7.0/net8.0 builds use the in-box System.Text.Json |
| Microsoft.Bcl.HashCode (Microsoft) | 1.1.1 | MIT | net48 build only: shipped (System.HashCode) |
| Microsoft.NETFramework.ReferenceAssemblies (Microsoft) | 1.0.3 | MIT | build-time only: .NET Framework 4.8 reference assemblies for building on any OS; not shipped |
| Polyfill (Simon Cropp) | 7.33.0 | MIT | net48 build only, source package: compiles internal copies of newer BCL APIs and C# attributes (Index/Range, init, required, nullable attributes, string/Stream/LINQ helpers ...) into each assembly; nothing shipped separately |
| xunit, Microsoft.NET.Test.Sdk | 2.9.2 / 17.11.1 | Apache-2.0 / MIT | tests only |
| pyproj, tifffile, numpy (Python) | pyproj 3.8.0 (PROJ 9.8.1) | MIT / BSD | independent reference in tools/RefPy and tools/CrsRef only (never shipped) |
| imagecodecs (Python) | as installed | BSD-3-Clause | writes LZW / deflate / PackBits / predictor TIFF fixtures (tools/RefPy/gen_tiff_fixtures.py); test generation only |
| laspy, lazrs, laszip (Python), copclib (Python) | 2.7.0 / as installed | BSD-2-Clause / Apache-2.0 or MIT / Apache-2.0 / MIT | independent LAS, LAZ (LASzip Rust and C++ encoders) and COPC writers for the fixtures in tests/Terra.Tests.Unit/fixtures/las; test generation only, not shipped |
| Pillow, OpenJPEG (via glymur), imagecodecs, OpenCV (Python) | as installed | HPND / BSD-2-Clause / BSD-3-Clause / Apache-2.0 | independent decoders that produced the expected pixels of the image fixtures (tools/photos/make_fixtures.py); tests only, nothing shipped |
| LERC2 decoder (Esri, https://github.com/Esri/lerc) | specification / reference source versions 1 to 6 | Apache-2.0 | ported to C# in `src/Terra.IO/Imaging/LercDecoder.cs` (TIFF compression 34887); shipped inside Terra.IO |
| Integer inverse DCT of libjpeg ("islow", Independent JPEG Group; Thomas G. Lane) | libjpeg 6b / 9 algorithm | IJG licence (permissive; credit "based in part on the work of the Independent JPEG Group") | the algorithm is reimplemented in `src/Terra.IO/Imaging/ElevationJpeg.cs` so that elevation JPEG in TIFF decodes bit for bit like libjpeg; no libjpeg source or binary is shipped |
| rasterio / GDAL, tifffile, lerc, zstandard, imagecodecs, laspy, lazrs, copclib, pye57 (libE57Format), plyfile, pyshp, shapely, fiona, geopandas, ezdxf, scikit-image, scipy, matplotlib, numpy, pyproj (Python) | as installed | open-source licences of each project (not reviewed here) | independent writers and oracles for the fixtures in `tests/Terra.Tests.Unit/fixtures/lidar` (`tools/LidarPy/make_fixtures.py`, `tools/FormatOracles/oracles.py`) and for the tests that skip visibly when a module is missing; test generation only, nothing shipped |

**LAZ decoding (own code, ported from public sources).** `src/Terra.IO/Laz/*` is a C# port of the DECODING side of LASzip (point10/gpstime/rgb/wavepacket/extra-bytes versions 1 and 2, and the layered LAS 1.4 point14/rgb14/rgbnir14/wavepacket14/extra-bytes14 version 3, arithmetic range coder, adaptive models, integer decompressor and chunk table). It was written from the LASzip source by Martin Isenburg and rapidlasso GmbH (https://github.com/LASzip/LASzip, Apache License 2.0, (c) 2007-2022 rapidlasso GmbH) and the Rust translation `laz` 0.9.2 by Thomas Montaigu (https://github.com/laspy/laz-rs, Apache License 2.0), which itself carries the code of Uday Verma / Hobu Inc. (2014). The range coder is based on the arithmetic-coding examples of Amir Said and William A. Pearlman (BSD-2-Clause, (c) 2019): *Redistributions of source code must retain the above copyright notice, this list of conditions and the following disclaimer.* Both Apache-2.0 licences permit this use; their text is in the upstream repositories. No NuGet package and no native library is used; the plan's candidate Altemiq.IO.Las.Compression (S15) was NOT adopted, so there is no hidden dependency (R-13).

The COPC reader follows the public specification at https://copc.io (S14). The tile-download client uses only System.Net.Http.

Data credit written into every report and export: **IGN - Programme LiDAR HD**, Licence Ouverte / Etalab 2.0.
This SBOM was written by the builder; licence review by a person is plan item R-13 and has NOT been done. The licence texts of the rows above are named from the projects' public pages as the builder knew them, not verified here.

## Code ported into the .NET Framework 4.8 build (own polyfills)

`src/Terra.Surface/Polyfills/PriorityQueue.cs` is a port of `System.Collections.Generic.PriorityQueue<TElement,TPriority>` (dotnet/runtime, MIT, (c) .NET Foundation and Contributors): the same array-backed 4-ary heap with the same sift-up/sift-down comparisons, so that elements of equal priority leave in the order the .NET (Core) build produces. `Compat.Cbrt` is the FreeBSD msun / Sun fdlibm `cbrt` algorithm (Sun Microsystems, permissive licence: "Permission to use, copy, modify, and distribute this software is freely granted, provided that this notice is preserved") and `Compat.Asinh` / `Compat.Atanh` follow the fdlibm formulas; they are used only on .NET Framework, where `Math.Cbrt/Asinh/Atanh` do not exist. `Int128.cs`, `ZLibStream.cs`, `RandomAccess.cs` and the rest of `Terra.Core/Polyfills` are original code.

## Data shipped inside Terra.Geodesy (G-01, G-03)

| Data | Source | Licence | Use |
|---|---|---|---|
| `Data/epsg_registry.json.gz` (coordinate system definitions: names, ellipsoids, projection parameters, units, axes, areas of use, Helmert shifts) | EPSG Geodetic Parameter Dataset, IOGP, read from the `proj.db` shipped with PROJ 9.8.1 (pyproj 3.8.0) by `tools/CrsRef/gen_registry.py`; no PROJ code is used | EPSG terms of use (free use and redistribution of the data with the EPSG copyright and disclaimer: "(c) IOGP, EPSG Geodetic Parameter Dataset, https://epsg.org"); PROJ is MIT | Built-in CRS library |
| `Data/fr_ign_RAF20.tif`, `Data/fr_ign_RAC23.tif`, `Data/fr_ign_gr3df97a.tif` (SHA-256 in `docs/HEIGHT_GRIDS.md`) | IGN France conversion grids RAF20 (quasi-geoid, mainland), RAC23 (Corsica), gr3df97a (NTF to RGF93), converted to GeoTIFF by the PROJ-data project (https://github.com/OSGeo/PROJ-data, folder fr_ign, commit cdab44864a36a9f3c3e90a36637c5d8a86e624c6) | **Licence Ouverte / Open Licence Etalab 2.0** (reuse and redistribution allowed with attribution). Credit: "IGN France, grilles de conversion altimetrique RAF20 / RAC23 and gr3df97a, Licence Ouverte Etalab 2.0; GeoTIFF conversion by PROJ-data" (also stored in each file's copyright tag and copied into provenance) | Optional height conversion G-03, optional NTF grid shift |
| Place search (optional, off by default) | Nominatim / OpenStreetMap when the user switches the online search on | ODbL 1.0; usage policy: identify the application, at most 1 request per second; credit "(c) OpenStreetMap contributors" shown with results | G-09 |

> Superseded for packaging: the complete, current notices are `docs/THIRD-PARTY-NOTICES.md`; this recovered file is the 1.0.0 subset and is kept for history only.
