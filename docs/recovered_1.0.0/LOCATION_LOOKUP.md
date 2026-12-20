# Location lookup (G-09)

`LocationParser.Parse(text)` (offline, always available) turns a position text into a `LocationFix` (latitude/longitude, Lambert-93 X/Y, a description, notes and `ToAoi(width, height)` to centre the AOI). Wrong text raises `TerraException` with message **E343** and examples.

| Family | Accepted spellings (examples) |
|---|---|
| Decimal degrees | `43.759875, 7.463186` · `43.759875 7.463186` · `43,759875 ; 7,463186` · `43,759875 7,463186` · `-33.86, 151.21` · `lat 43.76 lon 7.46` · `lon=7.46 lat=43.76` |
| Hemisphere letters | `43.759875N 7.463186E` · `N43.759875 E7.463186` · `7.463186E, 43.759875N` (longitude first is recognised) · `48.85N 2.35O` (French O = West) · words `North/Nord/South/Sud/East/Est/West/Ouest` |
| Degrees-minutes-seconds | `43°45'35.55"N 7°27'47.5"E` · `43° 45′ 35.55″ N, 7° 27′ 47.5″ E` · `43d45m35.55sN` · `43:45:35.55N` · `N 43 45 35.55 E 7 27 47.5` · `43 45 35.55, 7 27 47.5` · `43º45'35.55''N` |
| Degrees-decimal-minutes | `43°45.5925'N 7°27.7917'E` · `43 45.5925 N 7 27.7917 E` |
| Compact / ISO 6709 | `434535.55N 0072747.5E` · `4345.5925N 00727.7917E` · `+43.759875+007.463186/` |
| UTM | `32T 345678 4812345` · `UTM 32N 345678 4812345` · `UTM zone 32, south, 345678 5812345` · `32 T E 345678 N 4812345`. A latitude-band letter without the word UTM is a band (northern for N/S too, and the result says so); `UTM 32S` / `zone 32 south` is the southern hemisphere |
| Lambert-93 | `L93 1059291.97 6305807.22` · `Lambert-93 ...` · `EPSG:2154 x y` · `1059291.97, 6305807.22` (recognised by range) · `X=... Y=...` · `E ... N ...` · French `1 059 291,97 ; 6 305 807,22` · swapped order is detected |
| Any registered CRS | `EPSG:32631 500000 4800000` · `EPSG:3857 830000 5400000` · `EPSG:4326 43.76 7.46` (authority axis order) |

Rules: latitude first unless letters, keywords or a first value above 90 say otherwise; minutes and seconds must be below 60; a minus sign and a hemisphere letter together are refused; two latitudes or two longitudes are refused.

## Online place search (optional)

`NominatimGeocoder(IHttpGet http, GeocoderOptions options)` implements a Nominatim `search` call. It is **never implicit**: `OnlineLookupEnabled` is false by default and `SearchAsync` throws until the user enabled it; it is rate limited (1 request per second, injectable clock and delay), sends a User-Agent, caches identical queries, drops malformed answers, explains HTTP errors (429, 5xx) and returns the attribution *Geocoding by Nominatim, data (c) OpenStreetMap contributors, ODbL 1.0* with every place (which the UI must show). The HTTP layer is the `IHttpGet` interface (`HttpClientGet` is the default). `GeoPlace.ToFix()` converts a place to Lambert-93 offline.

CLI: `terra lookup "43°45'35.55\"N 7°27'47.5\"E" [--size 100] [--job file.terrajob]` writes a centred AOI; `terra lookup --place "Roquebrune-Cap-Martin" --online [--pick N] [--geocoder-url http://...]` runs the optional search.
