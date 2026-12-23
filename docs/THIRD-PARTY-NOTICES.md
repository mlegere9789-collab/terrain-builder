# Third-party notices (one file for everything Terrain Builder ships)

This is the single notices file of the package. It is shipped at the root of the package, inside the Yak/Rhino package as its notices, and in `docs/`. It lists, in four parts, **(A)** what is inside the plug-in's assemblies (code and embedded data) with where it came from and under what licence, **(B)** what the plug-in can fetch from the internet on request, **(C)** what was used only to build or to test and is not shipped, and **(D)** the licence texts that must travel with the binaries (BSD-3-Clause, BSD-2-Clause, Apache-2.0, MIT). The licence of the plug-in's own code is not a third-party matter and is not repeated here.

Terrain Builder's own assemblies (Terra.*) reference only the .NET base class library (on the .NET Framework 4.8 build, additionally the Microsoft / .NET Foundation packages listed in part A that supply APIs .NET Framework lacks). Image decoding (PNG, JPEG baseline/progressive, BMP, GIF, TIFF, JPEG 2000) is implemented in Terra.IO itself and no third-party image library is shipped. RhinoCommon, Eto.Forms and Grasshopper are referenced at build time with `ExcludeAssets="runtime"`; Rhino provides them at run time. **A guard test (`EveryEmbeddedResourceOfEveryProjectIsNamedInTheOneNoticesFile`) fails when an embedded resource of any assembly is not named in part A.**

## A. Inside the shipped assemblies

### A1. Code and algorithms

The data providers and online services (licence and credit of each, generated from the registries) are in `PROVIDER-NOTICES.md`; the libraries, algorithms and data tables below are the other third-party material.

| Component | Version | Licence | Use |
|---|---|---|---|
| System.Memory, System.Buffers, System.Numerics.Vectors, System.Runtime.CompilerServices.Unsafe, System.Threading.Tasks.Extensions, System.ValueTuple (Microsoft) | 4.5.5 / 4.5.1 / 4.5.0 / 6.0.0 / 4.5.4 / 4.5.0 | MIT | net48 build only: shipped next to the plug-in (Span, ArrayPool, Vector, ...) |
| System.Text.Json, System.Text.Encodings.Web, Microsoft.Bcl.AsyncInterfaces (Microsoft) | 8.0.5 / 8.0.0 / 8.0.0 | MIT | net48 build only: shipped next to the plug-in (JSON job files and presets); the net7.0/net8.0 builds use the in-box System.Text.Json |
| Microsoft.Bcl.HashCode (Microsoft) | 1.1.1 | MIT | net48 build only: shipped (System.HashCode) |
| Polyfill (Simon Cropp) | 7.33.0 | MIT | net48 build only, source package: compiles internal copies of newer BCL APIs and C# attributes (Index/Range, init, required, nullable attributes, string/Stream/LINQ helpers ...) into each assembly; nothing shipped separately |
| .NET 8 runtime and base class libraries (Microsoft; `Microsoft.NETCore.App.Runtime.win-x64`: every `System.*` and `Microsoft.*` assembly, `mscorlib`, `netstandard` and `WindowsBase` that `terra.exe` holds) | 8.0.34 | MIT (the runtime itself; the components it contains are the next rows) | bundled inside `terra.exe` only (8.0.34 is the version this table was reviewed against; the version of each build is in `sbom.cdx.json`) (the self-contained Windows build of the command-line tool); `terra.cmd` and `terra` use the .NET 8 runtime installed on your computer instead. The runtime's own notice file and licence are shipped as `DOTNET-RUNTIME-NOTICES.txt` and `DOTNET-RUNTIME-LICENSE.txt` at the root of the package |
| ASP.NET | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "ASP.NET" of that file |
| Slicing-by-8 | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Slicing-by-8" of that file |
| Unicode data | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Unicode data" of that file |
| Zlib | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Zlib" of that file |
| Mono | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Mono" of that file |
| International Organization for Standardization | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "International Organization for Standardization" of that file |
| Intel | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Intel" of that file |
| Xamarin and Novell | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Xamarin and Novell" of that file |
| W3C | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "W3C" of that file |
| Bit Twiddling Hacks | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Bit Twiddling Hacks" of that file |
| Brotli | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Brotli" of that file |
| Json.NET | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Json.NET" of that file |
| vectorized base64 encoding / decoding | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "vectorized base64 encoding / decoding" of that file |
| vectorized hex parsing | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "vectorized hex parsing" of that file |
| RFC 3492 | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "RFC 3492" of that file |
| A Universally Unique IDentifier (UUID) URN Namespace | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "A Universally Unique IDentifier (UUID) URN Namespace" of that file |
| The LLVM Compiler Infrastructure (Legacy License) | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "The LLVM Compiler Infrastructure (Legacy License)" of that file |
| Bob Jenkins | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Bob Jenkins" of that file |
| Greg Parker | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Greg Parker" of that file |
| libunwind based code | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "libunwind based code" of that file |
| Printing Floating-Point Numbers (Dragon4) | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Printing Floating-Point Numbers (Dragon4)" of that file |
| Printing Floating-point Numbers (Grisu3) | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Printing Floating-point Numbers (Grisu3)" of that file |
| xxHash | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "xxHash" of that file |
| Berkeley SoftFloat Release 3e | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Berkeley SoftFloat Release 3e" of that file |
| xoshiro RNGs | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "xoshiro RNGs" of that file |
| fastmod | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "fastmod" of that file |
| sse4-strstr | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "sse4-strstr" of that file |
| The C++ REST SDK | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "The C++ REST SDK" of that file |
| MessagePack-CSharp | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "MessagePack-CSharp" of that file |
| lz4net | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "lz4net" of that file |
| Nerdbank.Streams | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Nerdbank.Streams" of that file |
| RapidJSON | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "RapidJSON" of that file |
| DirectX Math Library | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "DirectX Math Library" of that file |
| ldap4net | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "ldap4net" of that file |
| vectorized sorting code | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "vectorized sorting code" of that file |
| musl | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "musl" of that file |
| 'Faster Unsigned Division by Constants' | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "'Faster Unsigned Division by Constants'" of that file |
| mimalloc | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "mimalloc" of that file |
| The LLVM Project | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "The LLVM Project" of that file |
| Apple header files | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Apple header files" of that file |
| JavaScript queues | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "JavaScript queues" of that file |
| FastFloat algorithm | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "FastFloat algorithm" of that file |
| MsQuic | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "MsQuic" of that file |
| m-ou-se/floatconv | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "m-ou-se/floatconv" of that file |
| code from The Practice of Programming | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "code from The Practice of Programming" of that file |
| Algorithms | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Algorithms" of that file |
| amd/aocl-libm-ose | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "amd/aocl-libm-ose" of that file |
| fmtlib/fmt | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "fmtlib/fmt" of that file |
| Jb Evain | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Jb Evain" of that file |
| MurmurHash3 | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "MurmurHash3" of that file |
| Fast CRC Computation | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "Fast CRC Computation" of that file |
| C# Implementation of Fast CRC Computation | as in the .NET runtime package used for the build | the licence stated in the runtime's own notice, reproduced in full in `DOTNET-RUNTIME-NOTICES.txt` | inside the .NET runtime bundled in terra.exe: its notice is section "C# Implementation of Fast CRC Computation" of that file |
| LERC2 decoder (Esri, https://github.com/Esri/lerc) | specification / reference source versions 1 to 6 | Apache-2.0 | ported to C# in `src/Terra.IO/Terra.IO/LercDecoder.cs` (TIFF compression 34887); shipped inside Terra.IO |
| Integer inverse DCT of libjpeg ("islow", Independent JPEG Group; Thomas G. Lane) | libjpeg 6b / 9 algorithm | IJG licence (permissive; credit "based in part on the work of the Independent JPEG Group") | the algorithm is reimplemented in `src/Terra.IO/Terra.IO/ElevationJpeg.cs` so that elevation JPEG in TIFF decodes bit for bit like libjpeg; no libjpeg source or binary is shipped |
| IANA Time Zone Database (https://www.iana.org/time-zones), packaged by the Python `tzdata` project | 2026f / tzdata 2026.6 | public domain (database); Apache-2.0 (the PyPI packaging) | compiled zone rules and the table of representative places are embedded in `Terra.Sun` (`Terra.Sun.tzdata.bin`) |
| NREL Solar Position Algorithm: Reda, I. and Andreas, A., "Solar position algorithm for solar radiation applications", Solar Energy 76 (2004) 577-589, NREL/TP-560-34302; periodic terms read from pvlib-python 0.16.2 (BSD-3-Clause, Copyright (c) 2013-2024 pvlib python Development Team) | 2003 / 2007 corrigendum | NREL report (free to use with attribution); BSD-3-Clause for pvlib | the periodic terms are compiled into `Terra.Sun` (`SpaTables.cs`); the implementation is original C# |
| Delta T polynomial expressions, Fred Espenak and Jean Meeus (NASA Eclipse Web Site) | 2006 | public | `DeltaT.cs` |
| Kim, Kim, Kim, Kim, Kim, "Design of advanced color temperature control system for HDTV applications", J. Korean Phys. Soc. 41 (2002) | 2002 | published formula | Planckian locus approximation in `LightModel.cs` |
| Kasten and Young (1989) air mass; Meinel and Meinel (1976) clear-sky direct irradiance | 1989 / 1976 | published formulae | `LightModel.cs` |
| WHO Child Growth Standards (2006) and WHO Growth Reference 5-19 years (2007); CDC 2000 growth charts (United States, public domain) | 2006 / 2007 / 2000 | published statistics (no data file is redistributed) | the shape of the rounded height and body-mass-index medians in `Anthropometry.cs` (Terra.Figures); the numbers in the source are authored, rounded and described as an engineering approximation, not clinical data |
| Dempster (1955) and Winter (2009) segment mass fractions; Drillis and Contini (1966) body segment length ratios | 1955 / 1966 / 2009 | published tables | proportions of the figure skeleton and the centre-of-mass check in the tests |
| Terra.Plants (plants and gardens) | 1.0.1 | none | no third-party data, mesh, texture or code; the plant, companion and settings tables are authored; the calendar file follows the iCalendar format (RFC 5545), a published specification |
| USDA plant hardiness zones (10 degrees Fahrenheit bands, 5 degree halves), USDA soil texture triangle and soil reaction classes, NRCS hydrologic soil group by texture | published classes | public (U.S. Government work) | class boundaries in `Terra.Env` (`EnvClimate.cs`, `EnvSoil.cs`) |
| Peel, Finlayson and McMahon (2007), Koppen-Geiger classification | 2007 | published method | climate zone, through `Terra.Flora` |
| Hosek-Wilkie analytic sky model: Lukas Hosek and Alexander Wilkie, "An Analytic Model for Full Spectral Sky-Dome Radiance", ACM Transactions on Graphics 31(4), SIGGRAPH 2012, and "Adding a Solar-Radiance Function to the Hosek-Wilkie Skylight Model", IEEE Computer Graphics and Applications 33(3), 2013. Copyright (c) 2012-2013 Lukas Hosek and Alexander Wilkie. Redistribution and use in source and binary forms, with or without modification, are permitted provided that the following conditions are met: redistributions of source code must retain the copyright notice, this list of conditions and the disclaimer; redistributions in binary form must reproduce them in the documentation; none of the names of the contributors may be used to endorse or promote products derived from this software without specific prior written permission. THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDERS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE. | 1.4a (2013) | BSD-3-Clause | the coefficient tables are embedded in `Terra.Render` (`Terra.Render.hosek_rgb.txt`); the evaluation is an original C# port of the published algorithm |
| Microfacet and sheen formulae: Walter, Marschner, Li, Torrance (2007) "Microfacet models for refraction through rough surfaces"; Heitz (2018) "Sampling the GGX distribution of visible normals"; Estevez and Kulla (2017) "Production friendly microfacet sheen BRDF"; Narkowicz (2016) ACES filmic curve fit | 2007 / 2018 / 2017 / 2016 | published formulae | `Bsdf.cs`, `PathTracer.cs` (Tone) |
| Haurwitz (1945) clear-sky global irradiance; Meinel and Meinel (1976) direct irradiance; CIE standard overcast sky (Moon and Spencer 1942) | 1945 / 1976 / 1942 | published formulae | `SkyModel.cs` |
| glTF 2.0 (Khronos Group) with the extensions KHR_lights_punctual, KHR_materials_ior, KHR_materials_transmission, KHR_materials_sheen, KHR_materials_emissive_strength; USD / UsdPreviewSurface (Pixar, Apache-2.0 / Modified Apache) and the USDZ package rules; APNG (Mozilla) | 2.0 / 2023 / 1.0 | open specifications (no code copied) | `GltfWriter.cs`, `UsdWriter.cs`, `Animation.cs` (Apng) |

**LAZ decoding (own code, ported from public sources).** `src/Terra.IO/Terra.IO.Laz/*` is a C# port of the DECODING side of LASzip (point10/gpstime/rgb/wavepacket/extra-bytes versions 1 and 2, and the layered LAS 1.4 point14/rgb14/rgbnir14/wavepacket14/extra-bytes14 version 3, arithmetic range coder, adaptive models, integer decompressor and chunk table). It was written from the LASzip source by Martin Isenburg and rapidlasso GmbH (https://github.com/LASzip/LASzip, Apache License 2.0, Copyright (c) 2007-2022 rapidlasso GmbH) and the Rust translation `laz` 0.9.2 by Thomas Montaigu (https://github.com/laspy/laz-rs, Apache License 2.0), which itself carries the code of Uday Verma / Hobu Inc. (2014). The range coder is based on the arithmetic-coding examples of Amir Said and William A. Pearlman (BSD-2-Clause, 2019, as carried by the LASzip sources). The Apache-2.0 text is reproduced in part D; this paragraph is the notice of the modifications (a port to C#, decoding side only). No NuGet package and no native library is used.

**LERC decoding.** `src/Terra.IO/Terra.IO/LercDecoder.cs` is a C# port of the LERC2 decoder of Esri (https://github.com/Esri/lerc, Apache License 2.0, Copyright 2015 Esri), versions 1 to 6; the Apache-2.0 text is in part D.

**JPEG inverse DCT.** The integer "islow" inverse DCT of libjpeg is reimplemented in `src/Terra.IO/Terra.IO/ElevationJpeg.cs`. *This software is based in part on the work of the Independent JPEG Group.* (libjpeg 6b / 9 algorithm, IJG licence; no libjpeg source or binary is shipped.)

**Code ported into the .NET Framework 4.8 build (own polyfills).** `src/Terra.Surface/Polyfills/PriorityQueue.cs` is a port of `System.Collections.Generic.PriorityQueue<TElement,TPriority>` (dotnet/runtime, MIT, Copyright (c) .NET Foundation and Contributors; MIT text in part D). `Compat.Cbrt` is the FreeBSD msun / Sun fdlibm `cbrt` algorithm (Copyright (C) 1993 by Sun Microsystems, Inc.: "Permission to use, copy, modify, and distribute this software is freely granted, provided that this notice is preserved") and `Compat.Asinh` / `Compat.Atanh` follow the fdlibm formulas; they are used only on .NET Framework. `Int128.cs`, `ZLibStream.cs`, `RandomAccess.cs` and the rest of `Terra.Core/Polyfills` are original code.

**Map projections ported from PROJ.** `ModifiedKrovak.cs` (the polynomial correction of the S-JTSK/05 realisation, the constants C1 to C10), `NewZealandMapGrid.cs` (the complex polynomials), `LabordeObliqueMercator.cs`, `HyperbolicCassini.cs`, `LocalOrthographic.cs` and the Guam formulas of `AzimuthalEquidistant.cs` in `src/Terra.Geodesy/Terra.Geodesy` follow the algorithms and take the coefficients of the projections `mod_krovak`, `nzmg`, `labrd`, `cass +hyperbolic`, `ortho` and `aeqd +guam` of PROJ (https://github.com/OSGeo/PROJ, MIT licence, Copyright (c) 2000 Frank Warmerdam and the PROJ contributors; the NZMG and Laborde series are those of Gerald Evenden's PROJ.4), written in C# from the published formulas of the EPSG Guidance Note 7-2 (IOGP, 373-07-02) as PROJ implements them. Its licence is the MIT text of part D5. `GeodesicSolver.cs` is written from the integrals of C. F. F. Karney, "Algorithms for geodesics", Journal of Geodesy 87 (2013) 43-55, and uses no code of GeographicLib; Karney's algorithm as built into PROJ is the reference of its tests (`Geodesy/Data/geodesic_reference_karney.csv`, written by `tools/CrsRef/gen_geodesic_reference.py`; the numbers are not copyrightable).

**Open Location Code (plus codes), MGRS, UTM zones, Ordnance Survey grid references, slippy-map tile numbering, glTF/USD/APNG, the Yak package layout.** `PlusCode.cs` re-implements the Open Location Code specification (https://github.com/google/open-location-code, Apache License 2.0; the algorithm is re-implemented, no code is copied, the official test values are used in the tests); the other items are implemented from public specifications and documentation, with no third-party code.

### A2. Data embedded in the assemblies

| File (assembly) | Source and how it was made | Licence | Use |
|---|---|---|---|
| `epsg_registry.json.gz` (Terra.Geodesy) | EPSG Geodetic Parameter Dataset, IOGP (https://epsg.org), read from the `proj.db` shipped with PROJ 9.8.1 (pyproj 3.8.0) by `tools/CrsRef/gen_registry.py`; no PROJ code is used | EPSG terms of use: free use and redistribution of the data with the EPSG copyright and disclaimer ("(c) IOGP, EPSG Geodetic Parameter Dataset, https://epsg.org"); PROJ is MIT | built-in coordinate-system library |
| `fr_ign_RAF20.tif`, `fr_ign_RAC23.tif`, `fr_ign_gr3df97a.tif` (Terra.Geodesy; SHA-256 in `docs/HEIGHT_GRIDS.md`) | IGN France conversion grids RAF20 (quasi-geoid, mainland), RAC23 (Corsica), gr3df97a (NTF to RGF93), converted to GeoTIFF by the PROJ-data project (https://github.com/OSGeo/PROJ-data, folder fr_ign, commit cdab44864a36a9f3c3e90a36637c5d8a86e624c6) | **Licence Ouverte / Open Licence Etalab 2.0**, attribution required. Credit: "IGN France, grilles de conversion altimetrique RAF20 / RAC23 and gr3df97a, Licence Ouverte Etalab 2.0; GeoTIFF conversion by PROJ-data" | height conversion for France; NTF grid shift (used only for data in those systems) |
| `world_nga_EGM96_15.tif` (Terra.Geodesy; SHA-256 `db493027562c9b004d7220fa881f5603adada4e1c5029b933fa7de4547b0e78d`) | The EGM96 geoid (WGS 84 ellipsoid to EGM96 height, EPSG:5773) of the US National Geospatial-Intelligence Agency on its 15 arc-minute grid, as converted to GeoTIFF by the PROJ-data project (https://github.com/OSGeo/PROJ-data, file `us_nga/us_nga_egm96_15.tif`, fetched 2026-12-21; metadata: "Converted from egm96_15.gtx ... Derived from work by NGA. Public Domain") | **Public Domain** (work of the US Government, NGA). Credit (courtesy): "EGM96 geoid, NGA; GeoTIFF conversion by PROJ-data" | height conversion for every place on Earth (accuracy about 0.5 to 1 m); chosen by the place only where no national grid ships |
| `esri_names.json.gz` (Terra.Geodesy; made by `tools/CrsRef/gen_fixs_esri_names.py`; SHA-256 `f34a0444dd33959d1416d2c69dbc0b35144b76dbd447f9757b61bf1c51e407e2`) | A table (names only, no coordinates) of the ESRI aliases of the coordinate systems of the registry: for each EPSG projected and geographic system and datum the name ArcGIS writes in ESRI-dialect WKT (for example `NZGD_2000_New_Zealand_Transverse_Mercator`, `GCS_NZGD_2000`, `D_NZGD_2000`), so that a LAS file or a sidecar in that dialect, which carries no identifier, is recognised; read from the ESRI alias table of `proj.db` of PROJ 9.8.1 (pyproj 3.8.0) | PROJ is MIT; the EPSG names and codes carry the EPSG terms of use (free use and redistribution with the EPSG copyright and disclaimer, as `epsg_registry.json.gz`); the ESRI alias names are facts about names of public coordinate systems | built-in recognition of coordinate systems by name |
| `geoid_catalog.tsv.gz` (Terra.Geodesy; made by `tools/geoid/gen_geoid_catalog.py`) | A table (no grid data) of the 163 PROJ-data grids that give national or regional height systems: file name, address on cdn.proj.org, size, SHA-256, area, accuracy and licence flag of PROJ's database; taken from `files.geojson` of https://github.com/OSGeo/PROJ-data (fetched 2026-12-21, SHA-256 of that file `79f1ed5ba35e193b8f0ef9cba6b6ddb1521102f3be4bf67a09094e8fc8bb873d`) and `proj.db` of PROJ 9.8.1 | PROJ-data index: public information about files; the grids themselves keep their owners' licences (listed per grid in the table; each is downloaded only on the user's request from cdn.proj.org, never bundled). Credit: "PROJ-data, https://github.com/OSGeo/PROJ-data" | choosing and downloading the national grid of a place (`terra grids`) |
| `koppen_geiger_0p5deg.bin.gz` (Terra.Flora; SHA-256 `0e51aef0d075a956637d920396df8f654f6a53c8a753c2810ac952569cf330ed`; made by `tools/koppen/gen_koppen_map.py`) | The Koppen-Geiger climate class of every 0.5 degree cell of the Earth (720 x 360 cells, 13.6 KB), each cell taking the most frequent land class of the 18 x 18 pixels of the 100 arc-second map of F. Rubel, K. Brugger, K. Haslinger and I. Auer (2016), doi:10.1127/metz/2016/0816, as distributed in the PyPI package kgcpy 1.1.8 (https://github.com/cwru-sdle/kgcpy; Rubel is an author of the package) | **BSD 3-Clause** (licence of the kgcpy package that distributes the map; copyright (c) 2022 CWRU SDLE LAB; the licence text is in the package, https://github.com/cwru-sdle/kgcpy/blob/main/LICENSE.txt). Credit: "Koppen-Geiger map: Rubel et al. 2016 (via kgcpy, CWRU SDLE LAB)" | the climate zone of a site when no climate data was loaded (site report); the map is coarse and published maps disagree near class boundaries |
| `Terra.Tutorial.Synthetic_UTM35S_metres.tif`, `Terra.Tutorial.Synthetic_Albers_metres.tif` (Terra.Plugin) | Two SYNTHETIC tutorial tiles (120 x 120 pixels of 1 m in WGS 84 / UTM zone 35S, EPSG:32735; 110 x 110 pixels of 1 m in GDA94 / Australian Albers, EPSG:3577 (an Albers equal-area conic grid)), an invented terrain with three invented flat-roofed buildings, written by `tools/tutorial/gen_synthetic_tiles.py` with plain arithmetic (byte for byte reproducible); SHA-256 `3fd39b36b09bc5ba4d297a58e095923a83be4551d2e77dbb952c0aee41277be5` and `5ea7779b7390ba829094a634f31a58317c5c1045a76778e33a056fb55da682dd`. They show no real place and carry no third-party data | CC0 1.0 (made for Terrain Builder); no credit required | the first two examples of `TerrainTutorial`, which work anywhere |
| `Terra.Probe.copc_small.copc.laz` (Terra.Plugin) | A 73 KB LAS 1.4 / COPC probe file (4,600 points in 21 octree nodes, extent 128 m by 128 m, written with the lazperf COPC writer) embedded by the 1.0.0 build for the reader self test (`TerrainSelfTest`, R-07); its point checksum is `ReaderProbe.CopcPointsSha256`. The 1.0.0 sources that generated it were lost with the build machine, so the exact origin is not recorded; it is **credited as IGN LiDAR HD derived data**, as a precaution. SHA-256 `31e225cc754366605f69a0f0f3eea43de4299aea92f02706ee6d3b57d30c3d90` | Licence Ouverte / Open Licence Etalab 2.0 (credit "IGN - Programme LiDAR HD") | the point-cloud reader self test only; not used in any build |
| `Terra.Panel.ico` (Terra.Plugin) | The icon of the Terrain Builder panel, drawn for the plug-in (5 KB; the drawing is the work of the plug-in's author; no third-party icon set is used). SHA-256 `d3d12c75f719e41dac4b349093bef208ad7c7673aa76ed55934d132ae74b4bc9` | the plug-in's own terms (`LICENSE`: all rights reserved; the licence is to be chosen by the owner) | the panel and tool-bar icon |
| `country_outlines.json.gz` (Terra.AnyPlace) | **Natural Earth**, 1:50m Admin 0 - Countries, https://www.naturalearthdata.com/ (via https://github.com/nvkelso/natural-earth-vector), simplified and quantised to 0.01 degree by `tools/anyplace/make_country_outlines.py` | Public domain (Natural Earth terms of use). *Made with Natural Earth.* | finds the country of a point |
| `region_outlines.json.gz` (Terra.AnyPlace) | **Natural Earth**, 1:50m Admin 1 - States and Provinces (the 50 states and the District of Columbia), https://www.naturalearthdata.com/ (via https://github.com/nvkelso/natural-earth-vector), simplified and quantised to 0.01 degree by `tools/anyplace/make_region_outlines.py` | Public domain (Natural Earth terms of use). *Made with Natural Earth.* | finds the country of a point |
| `providers.json` (Terra.AnyPlace) | The list of data providers (addresses, coverage rectangles, licence names and addresses, credit lines), compiled for this plug-in from each provider's public documentation; the `checked` field of each record says whether its address was called | facts about public services; not copyrightable. Each provider keeps its own licence and credit (part B) | the data finder; the lists of network statements |
| `countries.txt`, `regions.txt` (Terra.AnyPlace) | ISO 3166-1 codes and common country names; the states, provinces and nations of the US, Canada, Australia and the UK with their short forms (ISO 3166-2 codes), compiled from public knowledge | facts; not copyrightable | place names offline |
| `postal.txt.gz` (Terra.AnyPlace) | The postal codes of 128 countries (code, position of its centre, place name, region): the **GeoNames** postal-code data (https://www.geonames.org/postal-codes/), read as the per-country CSV files `data/<CC>.zip` of the GitHub repository zauberware/postal-codes-json-xml-csv (a conversion of the GeoNames files, which that repository also marks CC BY 4.0; the SHA-256 of every file read is in `tools/postal/SOURCES.txt`), selected and written by `tools/postal/build_postal.py`: one centre per code (the mean of the rows that share it), the codes of the countries with more than 21,000 distinct codes cut to their first characters, Malta and the United Arab Emirates left out of the GeoNames part; for Israel, Saudi Arabia, Egypt, Nigeria, Kuwait and Malta: their codes are read from the places of **Overture Maps** (https://docs.overturemaps.org/, theme places, release 2026-12-16.0; the records carry the licences CDLA-Permissive-2.0, Apache-2.0 and CC0-1.0, checked record by record by `tools/postal/read_overture_postcodes.py`; result `tools/postal/overture_postcodes.tsv`); credit \"Overture Maps Foundation\"; `docs/POSTAL_COVERAGE.md` lists every country and its precision | GeoNames data: **Creative Commons Attribution 4.0** (https://creativecommons.org/licenses/by/4.0/); credit: "GeoNames, https://www.geonames.org" | postal codes offline |
| `places.bin` (Terra.AnyPlace) | The named places of the whole Earth, about 7 million, from **Overture Maps Foundation** divisions release 2026-12-16.0 (https://docs.overturemaps.org/; OpenStreetMap contributors, ODbL 1.0; CC0 1.0; CC BY 4.0 geoBoundaries), **GeoNames** cities500 (https://www.geonames.org; PyPI wheel `geonamescache` 3.0.2, code MIT, SHA-256 `b830e8942f2d58c7e68782dcf4dff2ffe8c4104a35ee881ed1ad4023cefcdba4`), the GeoNames villages carried by **Who's On First** (the repositories `whosonfirst-data/whosonfirst-data-admin-<cc>` of GitHub, snapshot of 2024-03, fetched through codeload.github.com; only the records whose geometry source is GeoNames, which carry the GeoNames fields and are GeoNames data under CC BY 4.0; credit \"Data from Who's On First\" with a link to https://github.com/whosonfirst-data/whosonfirst-data/blob/master/LICENSE.md; the SHA-256 of each file read is in `tools/gazetteer/WOF_SOURCES.txt`; read by `tools/gazetteer/read_wof.py`), **USGS GNIS Domestic Names** (public domain, `DomesticNames_AllStates_Text.zip`, SHA-256 `070d15cd8cc658f7be74926cd93995a2532a8db8fa42fbc6e7ce12babbc3887c`) and 360 hand-made rows; selected, merged and written by `tools/gazetteer/build_places.py`; `docs/PLACES_COVERAGE.md` names the SHA-256 of each source file and the number of places of every country | Database offered under the **ODbL 1.0** (https://opendatacommons.org/licenses/odbl/1-0/) for the OpenStreetMap part; GeoNames part (cities500 and the Who's On First records) **CC BY 4.0** (https://creativecommons.org/licenses/by/4.0/); GNIS public domain; credit: "Places: (c) OpenStreetMap contributors, Overture Maps Foundation, GeoNames, Who's On First, US Geological Survey" | place names offline, the states and provinces of "City, ST" |
| `placegrid.bin` (Terra.AnyPlace) | The spatial index of the populated places of `places.bin` (for each 2 by 2 degree tile, the position of each city, town, village, hamlet and other locality to about 3 m and its row number in `places.bin`), made from `places.bin` and nothing else by `tools/gazetteer/build_placegrid.py`; it answers "which populated place is nearest to this point" offline | A database made from `places.bin`: the same terms as `places.bin` (**ODbL 1.0** for the OpenStreetMap part, **CC BY 4.0** for the GeoNames part, GNIS public domain); the same credit | the nearest place to a typed position |
| `Terra.Sun.tzgrid.bin` (Terra.Sun) | The legal time zone of every place on Earth, as a quadtree made by `tools/sun/gen_tzgrid.py` from the zone boundary polygons of **timezone-boundary-builder** 2026f (https://github.com/evansiroky/timezone-boundary-builder; Evan Siroky; based on OpenStreetMap data), read through the Python package `timezonefinder` (MIT) and its data package `timezonefinder-data` | **ODbL 1.0** (https://opendatacommons.org/licenses/odbl/1-0/). Credit: **"(c) OpenStreetMap contributors; zone boundaries from timezone-boundary-builder (ODbL)"**. This file is a *derived database* of that data and is therefore offered under the ODbL as well: it may be extracted, copied and used under the ODbL; the rest of the plug-in (a collective work that merely contains it) is not affected. A lawyer has not reviewed this reading | choosing the time zone of a place automatically (sun, render, site report, natural-language requests) |
| `Terra.Sun.tzdata.bin` (Terra.Sun) | IANA Time Zone Database 2026f packaged by the Python `tzdata` project 2026.6, compiled into zone rules and a table of representative places by `tools/sun/gen_tzbundle.py` | public domain (database); Apache-2.0 for the PyPI packaging (text in part D) | time zones, sunrise and sunset |
| `Terra.Render.hosek_rgb.txt` (Terra.Render) | The RGB coefficient tables of the Hosek-Wilkie sky model, published with the model by Lukas Hosek and Alexander Wilkie (SIGGRAPH 2012; solar function 2013), fetched from the authors' reference implementation; the SHA-256 of the header file is recorded in `docs/PROVENANCE.md` | **BSD-3-Clause**, Copyright (c) 2012-2013 Lukas Hosek and Alexander Wilkie: the licence text is in part D and applies to this binary distribution | the sky colours of the renderer; the evaluation is an original C# port of the published algorithm |
| `Terra.Flora.species.psv`, `Terra.Flora.grass.psv`, `Terra.Plants.species.psv`, `Terra.Plants.companions.psv` (Terra.Flora, Terra.Plants) | Tables of tree, grass and garden plants authored for this plug-in from the botanical literature and common horticultural knowledge (sizes, climate ranges, seasons); described in the manual as approximate | no third-party data or licence; the tables are the plug-in's own | trees, lawns, gardens |
| `Terra.*.SettingsCatalog.json`, `Strings.*.json`, `Manual.*.md`, `RELEASE_NOTES.md` | the plug-in's own settings, texts and manuals | the plug-in's own terms (`LICENSE`: all rights reserved; the licence is to be chosen by the owner) | user interface |

## B. Data fetched from the internet on request (never shipped, never fetched while online access is off)

Each service keeps its own licence and credit; the plug-in writes the credit of the data you fetched into the file's `.provenance.json` beside it (flagged "credit not verified" when the provider record was not fetched from the provider) and into your reports. The list of addresses and the providers come from the provider registry (`providers.json`, part A2); the network statement in the manual, the About box and the consent texts is generated from it.

| Component | Version | Licence | Use |
|---|---|---|---|
| Open-Meteo.com weather, historical weather and elevation services (https://open-meteo.com) | online, at run time | CC BY 4.0 (data); free API for non-commercial use | forecast, ERA5-based history and 90 m elevation in the site report (`Terra.Env`); credit printed in every report that used them; ERA5: contains modified Copernicus Climate Change Service information; elevation: Copernicus DEM GLO-90 |
| ISRIC SoilGrids 2.0 (https://www.isric.org/explore/soilgrids), Poggio et al. 2021 | online, at run time | CC BY 4.0 | soil figures of the site report (`Terra.Env`); credit printed in the report |
| USGS earthquake catalogue (ComCat, FDSN event service) | online, at run time | public domain (U.S. Government work) | earthquake history in the site report (`Terra.Env`); credit printed in the report |
| OpenStreetMap Nominatim place search | online, at run time | ODbL 1.0 | place names not in the built-in list (through the place module); credit printed in the report |
| Place search (optional, off by default) | Nominatim / OpenStreetMap when the user switches the online search on | ODbL 1.0; usage policy: identify the application, at most 1 request per second; credit "(c) OpenStreetMap contributors" shown with results | G-09 |

Data sources named in `providers.json` include (one line per family; the record of each provider has the exact licence and credit):

- **Copernicus DEM** (GLO-30, GLO-90): "Contains modified Copernicus DEM data (c) DLR e.V. 2010-2014 and (c) Airbus Defence and Space GmbH 2014-2018, provided under COPERNICUS by the European Union and ESA; all rights reserved."
- **swisstopo** (swissALTI3D, swissSURFACE3D, swissBUILDINGS3D, SWISSIMAGE): open government data, "Source: Federal Office of Topography swisstopo".
- **Geobasis NRW** (DGM1, DOM1, laser scan point clouds, LoD2): Datenlizenz Deutschland - Zero 2.0.
- **PDOK / Rijkswaterstaat** (AHN terrain and surface models): CC0 1.0.
- **Scottish Government** remote sensing data (Scottish Public Sector LiDAR Dataset) and other UK sources under the Open Government Licence v3.0.
- **USGS** 3D Elevation Program (point clouds on AWS Open Data, 1 m and 1/3 arc-second models, National Map products): US Government work, public domain.
- **Natural Resources Canada** (HRDEM, CDEM): Open Government Licence - Canada.
- **LINZ** New Zealand elevation, imagery and building outlines: CC BY 4.0, "Sourced from LINZ".
- **OpenStreetMap** (Overpass buildings, Nominatim place search): data (c) OpenStreetMap contributors, ODbL 1.0; the place search shows "Geocoding by Nominatim, data (c) OpenStreetMap contributors, ODbL 1.0".
- **Microsoft** and **Google** building footprints, **Overture Maps**, **Sentinel-2** (Copernicus Sentinel data), **AWS Terrain Tiles / SRTM** (NASA): as named in their records.

IGN (France): the tile index and tile download of the IGN LiDAR HD data (`data.geopf.fr`), and the orthophotograph service, run only after Online data is switched on; data credit "IGN - Programme LiDAR HD" / "IGN - BD ORTHO (Geoplateforme)", Licence Ouverte / Etalab 2.0.

## C. Build, test and reference tools (not shipped)

| Component | Version | Licence | Use |
|---|---|---|---|
| RhinoCommon (McNeel) | 8.0.23304.9001 | MIT (McNeel SDK terms) | build-time reference |
| Eto.Forms (Picoe/McNeel) | 2.7.5 | BSD-3-Clause | build-time reference |
| Grasshopper SDK (McNeel) | 8.0.23304.9001 | McNeel SDK terms | build-time reference |
| Microsoft.NETFramework.ReferenceAssemblies (Microsoft) | 1.0.3 | MIT | build-time only: .NET Framework 4.8 reference assemblies for building on any OS; not shipped |
| xunit, Microsoft.NET.Test.Sdk | 2.9.2 / 17.11.1 | Apache-2.0 / MIT | tests only |
| pyproj, tifffile, numpy (Python) | pyproj 3.8.0 (PROJ 9.8.1) | MIT / BSD | independent reference for the coordinate-system tables (`tools/CrsRef`; the 1.0.0 reference scripts are not part of this tree) and never shipped |
| imagecodecs (Python) | as installed | BSD-3-Clause | wrote the LZW / deflate / PackBits / predictor TIFF fixtures of the 1.0.0 tests (the generator script is not part of this tree); test generation only |
| laspy, lazrs, laszip (Python), copclib (Python) | 2.7.0 / as installed | BSD-2-Clause / Apache-2.0 or MIT / Apache-2.0 / MIT | independent LAS, LAZ (LASzip Rust and C++ encoders) and COPC writers for the LAS / LAZ / COPC fixtures of the 1.0.0 tests (the fixtures and their generators are not part of this tree); test generation only, not shipped |
| Pillow, OpenJPEG (via glymur), imagecodecs, OpenCV (Python) | as installed | HPND / BSD-2-Clause / BSD-3-Clause / Apache-2.0 | independent decoders that produced the expected pixels of the image fixtures of the 1.0.0 tests (the generator script is not part of this tree); tests only, nothing shipped |
| rasterio / GDAL, tifffile, lerc, zstandard, imagecodecs, laspy, lazrs, copclib, pye57 (libE57Format), plyfile, pyshp, shapely, fiona, geopandas, ezdxf, scikit-image, scipy, matplotlib, numpy, pyproj (Python) | as installed | open-source licences of each project (not reviewed here) | independent writers and oracles for the point-cloud fixtures of the 1.0.0 tests (the fixtures and their generator scripts are not part of this tree) and for the tests that skip visibly when a module is missing; test generation only, nothing shipped |
| pvlib-python (fixtures only) | 0.16.2 | BSD-3-Clause | reference values in tests; not shipped |
| PDAL test data `autzen_trim.las` (https://github.com/PDAL/PDAL), a trim of the Autzen Stadium LiDAR survey | retrieved 2026-12-20 | BSD-3-Clause (PDAL project) | test fixture of `Terra.City` (real data, feet, WKT); not shipped in the package |
| ezdxf, trimesh, IfcOpenShell, cjio (Python) | 1.4.5 / 5.2.5 / 0.9.0 / 0.9 | MIT / MIT / LGPL-3.0 / MIT | used once by `scripts/validate_city_exports.py` to open the city exports with independent readers; not shipped, not linked |
| xunit and the test fixtures `tests/Terra.Tests.Unit/AnyPlace/Fixtures/` | short recorded answers of public services (swisstopo STAC, Natural Resources Canada STAC, the USGS National Map API, the NRW open-data directory, the Scottish bucket listing, the LINZ catalogue, the USGS 3DEP project outlines), kept only to test the parsers | the licences of part B | tests only |

## D. Licence texts

### D1. BSD-3-Clause (Hosek-Wilkie coefficient tables; pvlib periodic terms; Eto.Forms is referenced at build time only)

Hosek-Wilkie: Copyright (c) 2012-2013 Lukas Hosek and Alexander Wilkie. All rights reserved.
pvlib-python: Copyright (c) 2013-2024 pvlib python Development Team. All rights reserved.

Redistribution and use in source and binary forms, with or without modification, are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this list of conditions and the following disclaimer.
2. Redistributions in binary form must reproduce the above copyright notice, this list of conditions and the following disclaimer in the documentation and/or other materials provided with the distribution.
3. Neither the name of the copyright holders nor the names of its contributors may be used to endorse or promote products derived from this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

### D2. BSD-2-Clause (arithmetic range coder of Amir Said and William A. Pearlman, as carried by the LASzip sources)

Copyright (c) 2019 Amir Said and William A. Pearlman. All rights reserved.

Redistribution and use in source and binary forms, with or without modification, are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this list of conditions and the following disclaimer.
2. Redistributions in binary form must reproduce the above copyright notice, this list of conditions and the following disclaimer in the documentation and/or other materials provided with the distribution.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

### D3. MIT (.NET Foundation and Contributors: the PriorityQueue port and the net48 System.* support packages; Microsoft packages of part A1)

Copyright (c) .NET Foundation and Contributors. Copyright (c) Microsoft Corporation.

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

### D4. Apache License 2.0 (LASzip and laz-rs ports, LERC port, Open Location Code specification, tzdata packaging)

Apache License
                           Version 2.0, January 2004
                        http://www.apache.org/licenses/

   TERMS AND CONDITIONS FOR USE, REPRODUCTION, AND DISTRIBUTION

   1. Definitions.

      "License" shall mean the terms and conditions for use, reproduction,
      and distribution as defined by Sections 1 through 9 of this document.

      "Licensor" shall mean the copyright owner or entity authorized by
      the copyright owner that is granting the License.

      "Legal Entity" shall mean the union of the acting entity and all
      other entities that control, are controlled by, or are under common
      control with that entity. For the purposes of this definition,
      "control" means (i) the power, direct or indirect, to cause the
      direction or management of such entity, whether by contract or
      otherwise, or (ii) ownership of fifty percent (50%) or more of the
      outstanding shares, or (iii) beneficial ownership of such entity.

      "You" (or "Your") shall mean an individual or Legal Entity
      exercising permissions granted by this License.

      "Source" form shall mean the preferred form for making modifications,
      including but not limited to software source code, documentation
      source, and configuration files.

      "Object" form shall mean any form resulting from mechanical
      transformation or translation of a Source form, including but
      not limited to compiled object code, generated documentation,
      and conversions to other media types.

      "Work" shall mean the work of authorship, whether in Source or
      Object form, made available under the License, as indicated by a
      copyright notice that is included in or attached to the work
      (an example is provided in the Appendix below).

      "Derivative Works" shall mean any work, whether in Source or Object
      form, that is based on (or derived from) the Work and for which the
      editorial revisions, annotations, elaborations, or other modifications
      represent, as a whole, an original work of authorship. For the purposes
      of this License, Derivative Works shall not include works that remain
      separable from, or merely link (or bind by name) to the interfaces of,
      the Work and Derivative Works thereof.

      "Contribution" shall mean any work of authorship, including
      the original version of the Work and any modifications or additions
      to that Work or Derivative Works thereof, that is intentionally
      submitted to Licensor for inclusion in the Work by the copyright owner
      or by an individual or Legal Entity authorized to submit on behalf of
      the copyright owner. For the purposes of this definition, "submitted"
      means any form of electronic, verbal, or written communication sent
      to the Licensor or its representatives, including but not limited to
      communication on electronic mailing lists, source code control systems,
      and issue tracking systems that are managed by, or on behalf of, the
      Licensor for the purpose of discussing and improving the Work, but
      excluding communication that is conspicuously marked or otherwise
      designated in writing by the copyright owner as "Not a Contribution."

      "Contributor" shall mean Licensor and any individual or Legal Entity
      on behalf of whom a Contribution has been received by Licensor and
      subsequently incorporated within the Work.

   2. Grant of Copyright License. Subject to the terms and conditions of
      this License, each Contributor hereby grants to You a perpetual,
      worldwide, non-exclusive, no-charge, royalty-free, irrevocable
      copyright license to reproduce, prepare Derivative Works of,
      publicly display, publicly perform, sublicense, and distribute the
      Work and such Derivative Works in Source or Object form.

   3. Grant of Patent License. Subject to the terms and conditions of
      this License, each Contributor hereby grants to You a perpetual,
      worldwide, non-exclusive, no-charge, royalty-free, irrevocable
      (except as stated in this section) patent license to make, have made,
      use, offer to sell, sell, import, and otherwise transfer the Work,
      where such license applies only to those patent claims licensable
      by such Contributor that are necessarily infringed by their
      Contribution(s) alone or by combination of their Contribution(s)
      with the Work to which such Contribution(s) was submitted. If You
      institute patent litigation against any entity (including a
      cross-claim or counterclaim in a lawsuit) alleging that the Work
      or a Contribution incorporated within the Work constitutes direct
      or contributory patent infringement, then any patent licenses
      granted to You under this License for that Work shall terminate
      as of the date such litigation is filed.

   4. Redistribution. You may reproduce and distribute copies of the
      Work or Derivative Works thereof in any medium, with or without
      modifications, and in Source or Object form, provided that You
      meet the following conditions:

      (a) You must give any other recipients of the Work or
          Derivative Works a copy of this License; and

      (b) You must cause any modified files to carry prominent notices
          stating that You changed the files; and

      (c) You must retain, in the Source form of any Derivative Works
          that You distribute, all copyright, patent, trademark, and
          attribution notices from the Source form of the Work,
          excluding those notices that do not pertain to any part of
          the Derivative Works; and

      (d) If the Work includes a "NOTICE" text file as part of its
          distribution, then any Derivative Works that You distribute must
          include a readable copy of the attribution notices contained
          within such NOTICE file, excluding those notices that do not
          pertain to any part of the Derivative Works, in at least one
          of the following places: within a NOTICE text file distributed
          as part of the Derivative Works; within the Source form or
          documentation, if provided along with the Derivative Works; or,
          within a display generated by the Derivative Works, if and
          wherever such third-party notices normally appear. The contents
          of the NOTICE file are for informational purposes only and
          do not modify the License. You may add Your own attribution
          notices within Derivative Works that You distribute, alongside
          or as an addendum to the NOTICE text from the Work, provided
          that such additional attribution notices cannot be construed
          as modifying the License.

      You may add Your own copyright statement to Your modifications and
      may provide additional or different license terms and conditions
      for use, reproduction, or distribution of Your modifications, or
      for any such Derivative Works as a whole, provided Your use,
      reproduction, and distribution of the Work otherwise complies with
      the conditions stated in this License.

   5. Submission of Contributions. Unless You explicitly state otherwise,
      any Contribution intentionally submitted for inclusion in the Work
      by You to the Licensor shall be under the terms and conditions of
      this License, without any additional terms or conditions.
      Notwithstanding the above, nothing herein shall supersede or modify
      the terms of any separate license agreement you may have executed
      with Licensor regarding such Contributions.

   6. Trademarks. This License does not grant permission to use the trade
      names, trademarks, service marks, or product names of the Licensor,
      except as required for reasonable and customary use in describing the
      origin of the Work and reproducing the content of the NOTICE file.

   7. Disclaimer of Warranty. Unless required by applicable law or
      agreed to in writing, Licensor provides the Work (and each
      Contributor provides its Contributions) on an "AS IS" BASIS,
      WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or
      implied, including, without limitation, any warranties or conditions
      of TITLE, NON-INFRINGEMENT, MERCHANTABILITY, or FITNESS FOR A
      PARTICULAR PURPOSE. You are solely responsible for determining the
      appropriateness of using or redistributing the Work and assume any
      risks associated with Your exercise of permissions under this License.

   8. Limitation of Liability. In no event and under no legal theory,
      whether in tort (including negligence), contract, or otherwise,
      unless required by applicable law (such as deliberate and grossly
      negligent acts) or agreed to in writing, shall any Contributor be
      liable to You for damages, including any direct, indirect, special,
      incidental, or consequential damages of any character arising as a
      result of this License or out of the use or inability to use the
      Work (including but not limited to damages for loss of goodwill,
      work stoppage, computer failure or malfunction, or any and all
      other commercial damages or losses), even if such Contributor
      has been advised of the possibility of such damages.

   9. Accepting Warranty or Additional Liability. While redistributing
      the Work or Derivative Works thereof, You may choose to offer,
      and charge a fee for, acceptance of support, warranty, indemnity,
      or other liability obligations and/or rights consistent with this
      License. However, in accepting such obligations, You may act only
      on Your own behalf and on Your sole responsibility, not on behalf
      of any other Contributor, and only if You agree to indemnify,
      defend, and hold each Contributor harmless for any liability
      incurred by, or claims asserted against, such Contributor by reason
      of your accepting any such warranty or additional liability.

   END OF TERMS AND CONDITIONS

   APPENDIX: How to apply the Apache License to your work.

      To apply the Apache License to your work, attach the following
      boilerplate notice, with the fields enclosed by brackets "[]"
      replaced with your own identifying information. (Don't include
      the brackets!)  The text should be enclosed in the appropriate
      comment syntax for the file format. We also recommend that a
      file or class name and description of purpose be included on the
      same "printed page" as the copyright notice for easier
      identification within third-party archives.

   Copyright [yyyy] [name of copyright owner]

   Licensed under the Apache License, Version 2.0 (the "License");
   you may not use this file except in compliance with the License.
   You may obtain a copy of the License at

       http://www.apache.org/licenses/LICENSE-2.0

   Unless required by applicable law or agreed to in writing, software
   distributed under the License is distributed on an "AS IS" BASIS,
   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
   See the License for the specific language governing permissions and
   limitations under the License.

---
This notices file was assembled by the builder; a licence review by a person has not been done. Licence names are those of the projects' public pages as known when the file was written; where a statement could not be checked it says so.

### D5. MIT (PROJ: the projection algorithms of `Terra.Geodesy` listed in part A1, "Map projections ported from PROJ")

Copyright (c) 2000-2026 Frank Warmerdam and the PROJ contributors, and (for the `aeqd`, `labrd` and `nzmg` projections) Copyright (c) 1995 Gerald Evenden.

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
