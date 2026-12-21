# Location lookup (G-09)

`LocationParser.Parse(text)` (offline, always available) turns a position text into a `LocationFix` (latitude/longitude, the map X/Y of the system the text names, a description, notes and `ToAoi(width, height)` to centre the AOI). Wrong text raises `TerraException` with message **E343** and examples.

| Family | Accepted spellings (examples) |
|---|---|
| Decimal degrees | `35.0116, 135.7681` · `35.0116 135.7681` · `35,0116 ; 135,7681` · `35,0116 135,7681` · `-33.86, 151.21` · `lat 35.01 lon 135.77` · `lon=135.77 lat=35.01` |
| Hemisphere letters | `35.0116N 135.7681E` · `N35.0116 E135.7681` · `135.7681E, 35.0116N` (longitude first is recognised) · `48.85N 2.35O` (French O = West) · words `North/Nord/South/Sud/East/Est/West/Ouest` |
| Degrees-minutes-seconds | `35°0'41.76"N 135°46'5.16"E` · `35° 0′ 41.76″ N, 135° 46′ 5.16″ E` · `35d0m41.76sN 135d46m5.16sE` · `35:0:41.76N 135:46:5.16E` · `N 35 0 41.76 E 135 46 5.16` · `35 0 41.76, 135 46 5.16` · `35º0'41.76''N 135º46'5.16''E` |
| Degrees-decimal-minutes | `35°0.696'N 135°46.086'E` · `35 0.696 N 135 46.086 E` |
| Compact / ISO 6709 | `350041.76N 1354605.16E` · `3500.696N 13546.086E` · `+35.0116+135.7681/` |
| UTM | `32T 345678 4812345` · `UTM 32N 345678 4812345` · `UTM zone 32, south, 345678 5812345` · `32 T E 345678 N 4812345`. A latitude-band letter without the word UTM is a band (northern for N/S too, and the result says so); `UTM 32S` / `zone 32 south` is the southern hemisphere |
| A named grid in metres | `EPSG:28992 136500 456200` (the Netherlands) · `EPSG:2056 2600500 1199800` (Switzerland) · `EPSG:2154 1059291.97 6305807.22` (France) · `L93 1059291.97 6305807.22` (a shortcut for Lambert-93) · thousands spaces and decimal commas as in French: `EPSG:28992 136 500,5 ; 456 200,25`. A bare pair of large numbers is refused: a typed position names its system (`EPSG:code x y`) |
| Any registered CRS | `EPSG:32631 500000 4800000` · `EPSG:3857 830000 5400000` · `EPSG:4326 35.01 135.77` (authority axis order) |

Rules: latitude first unless letters, keywords or a first value above 90 say otherwise; minutes and seconds must be below 60; a minus sign and a hemisphere letter together are refused; two latitudes or two longitudes are refused.

## Online place search (optional)

`NominatimGeocoder(IHttpGet http, GeocoderOptions options)` implements a Nominatim `search` call. It is **never implicit**: `OnlineLookupEnabled` is false by default and `SearchAsync` throws until the user enabled it; it is rate limited (1 request per second, injectable clock and delay), sends a User-Agent, caches identical queries, drops malformed answers, explains HTTP errors (429, 5xx) and returns the attribution *Geocoding by Nominatim, data (c) OpenStreetMap contributors, ODbL 1.0* with every place (which the UI must show). The HTTP layer is the `IHttpGet` interface (`HttpClientGet` is the default). `GeoPlace.ToFix()` converts a place to a position offline.

CLI: `terra lookup "35°0'41.76\"N 135°46'5.16\"E" [--size 100] [--job file.terrajob]` writes a centred AOI; `terra lookup --place "Valparaiso, Chile" --online [--pick N] [--geocoder-url http://...]` runs the optional search.
