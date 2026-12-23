# Places: what is bundled

Terrain Builder finds a place by its name offline, anywhere on Earth: the file `places.bin` of the plug-in holds **7,357,048 named places** of 274 countries and territories: the localities (cities, towns, villages, hamlets), local administrative areas, neighbourhoods, counties, regions and countries of every country. The file is made by `tools/gazetteer/build_places.py` from five sources (below); each row is a name, a country, a region (a US state, a Canadian province, an Australian state or a UK nation where the place box knows it), a position (good to about 100 m), a population when a source has one and a kind (city, town, village, hamlet, ...).

| Source | Licence | What was read |
|---|---|---|
| Overture Maps Foundation, divisions theme, release 2026-12-16.0 (https://docs.overturemaps.org/), file SHA-256 `76aa551488ef9e04b932d1c749ea2096dc47a280baab727be394a168a5314b4b` | per record: OpenStreetMap contributors, ODbL 1.0 (about 99 %); CC0 1.0; CC BY 4.0 (geoBoundaries) | 4,714,452 places of the world (the names, countries and positions of the places, the population where the record has one) |
| GeoNames cities500 (https://www.geonames.org/), from the PyPI wheel geonamescache 3.0.2 (SHA-256 `b830e8942f2d58c7e68782dcf4dff2ffe8c4104a35ee881ed1ad4023cefcdba4`) | Creative Commons Attribution 4.0 | 234,899 populated places of 500 inhabitants and over, with their population |
| USGS Geographic Names Information System, Domestic Names, `DomesticNames_AllStates_Text.zip` of https://prd-tnm.s3.amazonaws.com/StagedProducts/GeographicNames/DomesticNames/ (SHA-256 `070d15cd8cc658f7be74926cd93995a2532a8db8fa42fbc6e7ce12babbc3887c`) | public domain (US Government work) | 267,257 populated places, census designated places, civil divisions and military sites of the United States and its territories |
| Who's On First, the repositories `whosonfirst-data/whosonfirst-data-admin-<cc>` of GitHub (snapshot of 2024-03; the SHA-256 of each of the 250 files read is in `tools/gazetteer/WOF_SOURCES.txt`), only the records of placetype locality whose geometry source is GeoNames (`src:geom` = `geonames`: the populated places of GeoNames below 500 inhabitants that cities500 does not hold; feature codes PPL, PPLA..PPLA5, PPLC, PPLG, PPLL, PPLS, PPLF; not ceased, not deprecated, not superseded), read by `tools/gazetteer/read_wof.py` for every country but the United States, Canada, Australia and the United Kingdom | GeoNames data: Creative Commons Attribution 4.0 (credit: GeoNames, https://www.geonames.org); the repositories ask for the credit "Data from Who's On First" with a link to https://github.com/whosonfirst-data/whosonfirst-data/blob/master/LICENSE.md | 3,490,497 populated places read, 2,011,320 kept (below) |
| the 360 hand-made rows (`tools/gazetteer/base_gazetteer.txt`) | facts | cities and landmarks with their alternative names |

A place of one source that another source also has (the same name in the same country within 15 km) is bundled once: the GeoNames and hand-made rows win (they carry the population), the GNIS rows stand when no other source has the place, the Overture row stands otherwise. A name that has an English form in Overture is also bundled under it; the same name in the same country is kept once for one place (within 15 km; a county, region or country named like a populated place of the same country within 200 km is that place). The columns below are exact: *bundled = Overture rows - repeats + English forms + GeoNames + GNIS rows kept + Who's On First rows kept + hand-made - one place* (*one place*: rows of one country with the same name that name the same place, a city and its municipality, the English and the local spelling, a county named like its main town, are kept once); `PlacesCoverageTests` checks them against the file.

Credit: "Places: (c) OpenStreetMap contributors (ODbL 1.0, https://www.openstreetmap.org/copyright), Overture Maps Foundation, GeoNames (CC BY 4.0, https://www.geonames.org), Who's On First, US Geological Survey GNIS". The file `places.bin` is a database made from these sources and is offered under the ODbL 1.0 for its OpenStreetMap part (the share-alike rule is about the database, not about the program that reads it).

| Country | Overture rows | repeats | English forms | GeoNames | GNIS kept | Who's On First kept | hand-made | one place | bundled |
|---|---|---|---|---|---|---|---|---|---|
| Andorra (AD) | 92 | 25 | 0 | 20 | 0 | 2 | 1 | 3 | 87 |
| United Arab Emirates (AE) | 1795 | 2 | 1389 | 107 | 0 | 115 | 2 | 561 | 2845 |
| Afghanistan (AF) | 4040 | 2 | 2010 | 319 | 0 | 26786 | 1 | 466 | 32688 |
| Antigua and Barbuda (AG) | 84 | 26 | 0 | 41 | 0 | 54 | 0 | 0 | 153 |
| Anguilla (AI) | 20 | 7 | 0 | 14 | 0 | 9 | 0 | 0 | 36 |
| Albania (AL) | 4850 | 382 | 44 | 419 | 0 | 1184 | 0 | 69 | 6046 |
| Armenia (AM) | 1481 | 0 | 1446 | 625 | 0 | 1904 | 2 | 699 | 4759 |
| Angola (AO) | 4103 | 410 | 31 | 565 | 0 | 11313 | 1 | 155 | 15448 |
| Antarctica (AQ) | 48 | 0 | 28 | 0 | 0 | 0 | 0 | 0 | 76 |
| Argentina (AR) | 31154 | 1823 | 341 | 1200 | 0 | 2485 | 5 | 1558 | 31804 |
| American Samoa (AS) | 111 | 23 | 1 | 28 | 94 | 2 | 0 | 10 | 203 |
| Austria (AT) | 29685 | 2842 | 17 | 3045 | 0 | 2952 | 6 | 1122 | 31741 |
| Australia (AU) | 21699 | 6381 | 5 | 4899 | 0 | 0 | 11 | 558 | 19675 |
| Aruba (AW) | 137 | 13 | 0 | 14 | 0 | 30 | 0 | 9 | 159 |
| Åland Islands (AX) | 206 | 25 | 4 | 21 | 0 | 196 | 0 | 14 | 388 |
| Azerbaijan (AZ) | 4910 | 112 | 404 | 245 | 0 | 1358 | 2 | 137 | 6670 |
| Bosnia and Herzegovina (BA) | 14893 | 459 | 2511 | 312 | 0 | 9144 | 1 | 3341 | 23061 |
| Barbados (BB) | 975 | 17 | 0 | 16 | 0 | 72 | 0 | 175 | 871 |
| Bangladesh (BD) | 6943 | 6 | 5328 | 161 | 0 | 40512 | 2 | 546 | 52394 |
| Belgium (BE) | 8431 | 2286 | 49 | 2256 | 0 | 5779 | 11 | 158 | 14082 |
| Burkina Faso (BF) | 11335 | 168 | 224 | 118 | 0 | 3985 | 0 | 1257 | 14237 |
| Bulgaria (BG) | 9285 | 0 | 6458 | 333 | 0 | 966 | 1 | 1070 | 15973 |
| Bahrain (BH) | 123 | 0 | 92 | 11 | 0 | 40 | 0 | 7 | 259 |
| Burundi (BI) | 1843 | 67 | 2 | 33 | 0 | 4855 | 0 | 147 | 6519 |
| Benin (BJ) | 13540 | 118 | 12 | 87 | 0 | 2465 | 0 | 810 | 15176 |
| Saint Barthélemy (BL) | 47 | 2 | 0 | 1 | 0 | 0 | 0 | 6 | 40 |
| Bermuda (BM) | 24 | 3 | 0 | 12 | 0 | 9 | 0 | 1 | 41 |
| Brunei (BN) | 432 | 50 | 55 | 63 | 0 | 98 | 0 | 80 | 518 |
| Bolivia (BO) | 21939 | 165 | 113 | 183 | 0 | 10776 | 3 | 496 | 32353 |
| Caribbean Netherlands (BQ) | 29 | 3 | 0 | 10 | 0 | 22 | 0 | 0 | 58 |
| Brazil (BR) | 153456 | 5776 | 51 | 5889 | 0 | 29933 | 11 | 9542 | 174022 |
| Bahamas (BS) | 683 | 25 | 1 | 28 | 0 | 174 | 0 | 7 | 854 |
| Bhutan (BT) | 1972 | 7 | 62 | 34 | 0 | 162 | 1 | 44 | 2180 |
| Bouvet Island (BV) | 1 | 0 | 1 | 0 | 0 | 0 | 0 | 0 | 2 |
| Botswana (BW) | 648 | 104 | 1 | 139 | 0 | 1420 | 1 | 14 | 2091 |
| Belarus (BY) | 26004 | 0 | 2635 | 314 | 0 | 6962 | 1 | 748 | 35168 |
| Belize (BZ) | 751 | 165 | 1 | 138 | 0 | 225 | 0 | 69 | 881 |
| Canada (CA) | 22920 | 3183 | 422 | 3246 | 0 | 0 | 14 | 1060 | 22359 |
| Cocos (Keeling) Islands (CC) | 6 | 1 | 2 | 1 | 0 | 0 | 0 | 1 | 7 |
| Democratic Republic of the Congo (CD) | 18596 | 142 | 21 | 118 | 0 | 28756 | 1 | 979 | 46371 |
| Central African Republic (CF) | 4471 | 68 | 1 | 51 | 0 | 3828 | 0 | 125 | 8158 |
| Republic of the Congo (CG) | 1596 | 52 | 10 | 60 | 0 | 4376 | 0 | 67 | 5923 |
| Switzerland (CH) | 17472 | 2627 | 15 | 1897 | 0 | 0 | 21 | 1458 | 15320 |
| Côte d'Ivoire (CI) | 10004 | 3767 | 48 | 5136 | 0 | 3557 | 1 | 114 | 14865 |
| Cook Islands (CK) | 67 | 2 | 1 | 2 | 0 | 2 | 0 | 0 | 70 |
| Chile (CL) | 25344 | 306 | 76 | 315 | 0 | 1653 | 6 | 588 | 26500 |
| Cameroon (CM) | 12428 | 127 | 20 | 145 | 0 | 7928 | 0 | 368 | 20026 |
| China (CN) | 575029 | 1 | 297558 | 16047 | 0 | 455364 | 9 | 56892 | 1287114 |
| Colombia (CO) | 29070 | 1981 | 34 | 1179 | 0 | 23618 | 3 | 1708 | 50215 |
| CP (CP) | 2 | 0 | 2 | 0 | 0 | 0 | 0 | 2 | 2 |
| Costa Rica (CR) | 9038 | 213 | 62 | 137 | 0 | 481 | 2 | 661 | 8846 |
| Cuba (CU) | 8535 | 340 | 13 | 212 | 0 | 6292 | 3 | 193 | 14522 |
| Cape Verde (CV) | 764 | 142 | 2 | 228 | 0 | 101 | 0 | 36 | 917 |
| Curaçao (CW) | 391 | 8 | 0 | 14 | 0 | 11 | 0 | 19 | 389 |
| Christmas Island (CX) | 8 | 1 | 0 | 1 | 0 | 2 | 0 | 1 | 9 |
| Cyprus (CY) | 1244 | 76 | 632 | 132 | 0 | 34 | 3 | 138 | 1831 |
| Czechia (CZ) | 26253 | 5381 | 35 | 2754 | 0 | 1576 | 3 | 4122 | 21118 |
| Germany (DE) | 118141 | 12942 | 62 | 11870 | 0 | 13 | 27 | 9562 | 107609 |
| Djibouti (DJ) | 209 | 2 | 77 | 32 | 0 | 4 | 0 | 32 | 288 |
| Denmark (DK) | 11376 | 492 | 117 | 505 | 0 | 1207 | 5 | 155 | 12563 |
| Dominica (DM) | 123 | 21 | 0 | 20 | 0 | 22 | 0 | 0 | 144 |
| Dominican Republic (DO) | 4813 | 317 | 24 | 213 | 0 | 5429 | 1 | 167 | 9996 |
| Algeria (DZ) | 13538 | 69 | 3949 | 351 | 0 | 5301 | 2 | 564 | 22508 |
| Ecuador (EC) | 20032 | 650 | 147 | 542 | 0 | 2909 | 2 | 901 | 22081 |
| Estonia (EE) | 5223 | 33 | 63 | 218 | 0 | 4859 | 1 | 146 | 10185 |
| Egypt (EG) | 10862 | 80 | 9901 | 256 | 0 | 8373 | 5 | 4759 | 24558 |
| Western Sahara (EH) | 0 | 0 | 0 | 27 | 0 | 3 | 0 | 0 | 30 |
| Eritrea (ER) | 519 | 7 | 321 | 18 | 0 | 1100 | 0 | 61 | 1890 |
| Spain (ES) | 112464 | 7390 | 122 | 7399 | 0 | 3226 | 14 | 15780 | 100055 |
| Ethiopia (ET) | 3759 | 94 | 496 | 255 | 0 | 8529 | 2 | 109 | 12838 |
| Finland (FI) | 17855 | 1212 | 138 | 930 | 0 | 6880 | 4 | 1053 | 23542 |
| Fiji (FJ) | 600 | 13 | 1 | 16 | 0 | 1352 | 1 | 10 | 1947 |
| Falkland Islands (FK) | 150 | 2 | 0 | 1 | 0 | 31 | 0 | 17 | 163 |
| Micronesia (FM) | 129 | 33 | 1 | 61 | 0 | 219 | 0 | 2 | 375 |
| Faroe Islands (FO) | 406 | 34 | 7 | 35 | 0 | 24 | 1 | 10 | 429 |
| France (FR) | 324569 | 16571 | 77 | 15362 | 0 | 6012 | 22 | 24782 | 304689 |
| Gabon (GA) | 1227 | 46 | 11 | 50 | 0 | 3234 | 0 | 13 | 4463 |
| United Kingdom (GB) | 61793 | 6056 | 614 | 5912 | 0 | 0 | 15 | 1606 | 60672 |
| Grenada (GD) | 152 | 8 | 0 | 10 | 0 | 66 | 0 | 1 | 219 |
| Georgia (GE) | 5167 | 0 | 4944 | 218 | 0 | 1305 | 1 | 399 | 11236 |
| French Guiana (GF) | 880 | 22 | 1 | 18 | 0 | 261 | 1 | 34 | 1105 |
| Guernsey (GG) | 36 | 18 | 0 | 12 | 0 | 123 | 0 | 3 | 150 |
| Ghana (GH) | 9376 | 94 | 1 | 120 | 0 | 6198 | 1 | 107 | 15495 |
| Gibraltar (GI) | 11 | 3 | 0 | 7 | 0 | 0 | 1 | 1 | 15 |
| Greenland (GL) | 231 | 17 | 7 | 18 | 0 | 92 | 1 | 12 | 320 |
| Gambia (GM) | 1222 | 111 | 6 | 180 | 0 | 742 | 0 | 10 | 2029 |
| Guinea (GN) | 12203 | 74 | 11 | 83 | 0 | 3184 | 0 | 582 | 14825 |
| Guadeloupe (GP) | 644 | 26 | 1 | 25 | 0 | 817 | 1 | 27 | 1435 |
| Equatorial Guinea (GQ) | 209 | 32 | 6 | 27 | 0 | 1677 | 0 | 12 | 1875 |
| Greece (GR) | 15444 | 2 | 8432 | 1986 | 0 | 2142 | 5 | 1516 | 26491 |
| South Georgia and the South Sandwich Islands (GS) | 11 | 1 | 1 | 1 | 0 | 0 | 0 | 0 | 12 |
| Guatemala (GT) | 9959 | 601 | 28 | 340 | 0 | 4586 | 1 | 336 | 13977 |
| Guam (GU) | 54 | 5 | 0 | 28 | 223 | 0 | 0 | 3 | 297 |
| Guinea-Bissau (GW) | 1020 | 38 | 10 | 52 | 0 | 2518 | 0 | 6 | 3556 |
| Guyana (GY) | 1200 | 25 | 14 | 23 | 0 | 284 | 1 | 62 | 1435 |
| Hong Kong (HK) | 1818 | 0 | 1779 | 324 | 0 | 105 | 1 | 248 | 3779 |
| Heard Island and McDonald Islands (HM) | 2 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 2 |
| Honduras (HN) | 5851 | 630 | 13 | 544 | 0 | 6899 | 0 | 222 | 12455 |
| Croatia (HR) | 22966 | 1719 | 43 | 1215 | 0 | 1371 | 2 | 1815 | 22063 |
| Haiti (HT) | 4996 | 98 | 17 | 113 | 0 | 5245 | 0 | 146 | 10127 |
| Hungary (HU) | 8760 | 1197 | 57 | 1223 | 0 | 3341 | 1 | 155 | 12030 |
| Indonesia (ID) | 130397 | 5042 | 196 | 9300 | 0 | 132182 | 3 | 20864 | 246172 |
| Ireland (IE) | 54371 | 780 | 1724 | 566 | 0 | 2406 | 4 | 4111 | 54180 |
| Israel (IL) | 2741 | 0 | 2595 | 724 | 0 | 90 | 2 | 532 | 5620 |
| Isle of Man (IM) | 112 | 36 | 0 | 21 | 0 | 6 | 0 | 2 | 101 |
| India (IN) | 360776 | 4722 | 2078 | 7094 | 0 | 81472 | 12 | 34626 | 412084 |
| British Indian Ocean Territory (IO) | 5 | 2 | 0 | 2 | 0 | 0 | 0 | 0 | 5 |
| Iraq (IQ) | 16883 | 4 | 12915 | 169 | 0 | 10568 | 2 | 814 | 39719 |
| Iran (IR) | 59629 | 1 | 25590 | 2459 | 0 | 28898 | 2 | 2793 | 113784 |
| Iceland (IS) | 403 | 49 | 15 | 50 | 0 | 38 | 1 | 24 | 434 |
| Italy (IT) | 98178 | 10724 | 108 | 11854 | 0 | 16373 | 20 | 3897 | 111912 |
| Jersey (JE) | 125 | 10 | 0 | 6 | 0 | 44 | 0 | 11 | 154 |
| Jamaica (JM) | 2418 | 99 | 2 | 104 | 0 | 943 | 1 | 65 | 3304 |
| Jordan (JO) | 2563 | 1 | 751 | 148 | 0 | 632 | 1 | 971 | 3123 |
| Japan (JP) | 221440 | 1083 | 129103 | 2188 | 0 | 17385 | 10 | 13638 | 355405 |
| Kenya (KE) | 11863 | 334 | 26 | 336 | 0 | 1137 | 2 | 677 | 12353 |
| Kyrgyzstan (KG) | 2370 | 0 | 1163 | 111 | 0 | 1135 | 0 | 189 | 4590 |
| Cambodia (KH) | 2266 | 95 | 1510 | 337 | 0 | 9494 | 1 | 243 | 13270 |
| Kiribati (KI) | 162 | 2 | 5 | 37 | 0 | 0 | 0 | 0 | 202 |
| Comoros (KM) | 384 | 14 | 202 | 119 | 0 | 155 | 0 | 95 | 751 |
| Saint Kitts and Nevis (KN) | 113 | 14 | 0 | 18 | 0 | 43 | 0 | 0 | 160 |
| North Korea (KP) | 5414 | 0 | 4258 | 127 | 0 | 25042 | 0 | 244 | 34597 |
| South Korea (KR) | 23766 | 0 | 22483 | 311 | 0 | 38225 | 3 | 2475 | 82313 |
| Kuwait (KW) | 1132 | 4 | 939 | 28 | 0 | 31 | 0 | 396 | 1730 |
| Cayman Islands (KY) | 83 | 48 | 0 | 72 | 0 | 2 | 0 | 0 | 109 |
| Kazakhstan (KZ) | 12031 | 0 | 2300 | 351 | 0 | 6811 | 1 | 735 | 20759 |
| Laos (LA) | 6661 | 7 | 4794 | 107 | 0 | 8821 | 1 | 274 | 20103 |
| Lebanon (LB) | 2149 | 0 | 2004 | 52 | 0 | 1445 | 2 | 173 | 5479 |
| Saint Lucia (LC) | 477 | 43 | 0 | 38 | 0 | 34 | 0 | 18 | 488 |
| Liechtenstein (LI) | 51 | 25 | 0 | 14 | 0 | 25 | 1 | 1 | 65 |
| Sri Lanka (LK) | 6311 | 71 | 5 | 89 | 0 | 11926 | 1 | 107 | 18154 |
| Liberia (LR) | 13478 | 25 | 1 | 27 | 0 | 1213 | 0 | 270 | 14424 |
| Lesotho (LS) | 6554 | 41 | 0 | 47 | 0 | 142 | 0 | 137 | 6565 |
| Lithuania (LT) | 21525 | 197 | 62 | 164 | 0 | 552 | 1 | 870 | 21237 |
| Luxembourg (LU) | 1062 | 385 | 18 | 235 | 0 | 0 | 3 | 79 | 854 |
| Latvia (LV) | 9466 | 171 | 17 | 147 | 0 | 1072 | 1 | 469 | 10063 |
| Libya (LY) | 1471 | 0 | 1223 | 119 | 0 | 203 | 0 | 152 | 2864 |
| Morocco (MA) | 15162 | 3 | 3756 | 480 | 0 | 32618 | 4 | 483 | 51534 |
| Monaco (MC) | 23 | 10 | 1 | 10 | 0 | 0 | 1 | 1 | 24 |
| Moldova (MD) | 2365 | 121 | 212 | 94 | 0 | 143 | 0 | 95 | 2598 |
| Montenegro (ME) | 4194 | 63 | 39 | 66 | 0 | 1166 | 0 | 167 | 5235 |
| Saint Martin (French part) (MF) | 34 | 8 | 1 | 9 | 0 | 19 | 0 | 1 | 54 |
| Madagascar (MG) | 21706 | 159 | 11 | 152 | 0 | 17233 | 1 | 2540 | 36404 |
| Marshall Islands (MH) | 96 | 7 | 44 | 26 | 0 | 14 | 0 | 52 | 121 |
| North Macedonia (MK) | 2442 | 12 | 2161 | 302 | 0 | 667 | 0 | 291 | 5269 |
| Mali (ML) | 18256 | 77 | 62 | 94 | 0 | 4899 | 0 | 138 | 23096 |
| Myanmar (MM) | 59035 | 14 | 56931 | 575 | 0 | 19670 | 2 | 7981 | 128218 |
| Mongolia (MN) | 1085 | 0 | 979 | 332 | 0 | 1152 | 2 | 796 | 2754 |
| Macao (MO) | 74 | 0 | 30 | 8 | 0 | 0 | 2 | 16 | 98 |
| Northern Mariana Islands (MP) | 71 | 2 | 1 | 10 | 147 | 9 | 0 | 5 | 231 |
| Martinique (MQ) | 425 | 27 | 0 | 23 | 0 | 576 | 1 | 11 | 987 |
| Mauritania (MR) | 1747 | 22 | 300 | 88 | 0 | 64 | 0 | 105 | 2072 |
| Montserrat (MS) | 35 | 3 | 0 | 4 | 0 | 25 | 0 | 0 | 61 |
| Malta (MT) | 263 | 27 | 135 | 70 | 0 | 74 | 2 | 156 | 361 |
| Mauritius (MU) | 771 | 115 | 4 | 116 | 0 | 143 | 0 | 32 | 887 |
| Maldives (MV) | 65 | 0 | 57 | 34 | 0 | 4 | 0 | 24 | 136 |
| Malawi (MW) | 2598 | 52 | 3 | 39 | 0 | 3584 | 0 | 98 | 6074 |
| Mexico (MX) | 75951 | 14445 | 172 | 16875 | 0 | 148581 | 8 | 2109 | 225033 |
| Malaysia (MY) | 17945 | 544 | 626 | 740 | 0 | 12441 | 1 | 491 | 30718 |
| Mozambique (MZ) | 2385 | 98 | 20 | 94 | 0 | 20841 | 1 | 164 | 23079 |
| Namibia (NA) | 1213 | 93 | 12 | 93 | 0 | 0 | 1 | 47 | 1179 |
| New Caledonia (NC) | 418 | 76 | 5 | 63 | 0 | 392 | 1 | 13 | 790 |
| Niger (NE) | 20441 | 72 | 15 | 74 | 0 | 1545 | 0 | 333 | 21670 |
| Norfolk Island (NF) | 6 | 1 | 0 | 1 | 0 | 1 | 0 | 1 | 6 |
| Nigeria (NG) | 24818 | 953 | 36 | 927 | 0 | 33353 | 2 | 789 | 57394 |
| Nicaragua (NI) | 16091 | 436 | 62 | 168 | 0 | 1112 | 0 | 5749 | 11248 |
| Netherlands (NL) | 12018 | 2173 | 29 | 1966 | 0 | 671 | 11 | 287 | 12235 |
| Norway (NO) | 27886 | 714 | 9 | 624 | 0 | 2894 | 4 | 897 | 29806 |
| Nepal (NP) | 25103 | 19 | 6358 | 84 | 0 | 52266 | 6 | 1410 | 82388 |
| Nauru (NR) | 40 | 21 | 8 | 14 | 0 | 0 | 0 | 7 | 34 |
| Niue (NU) | 102 | 1 | 0 | 1 | 0 | 18 | 0 | 2 | 118 |
| New Zealand (NZ) | 3365 | 752 | 0 | 730 | 0 | 697 | 5 | 18 | 4027 |
| Oman (OM) | 2984 | 0 | 2172 | 37 | 0 | 903 | 0 | 174 | 5922 |
| Panama (PA) | 4626 | 736 | 43 | 801 | 0 | 3980 | 2 | 168 | 8548 |
| Peru (PE) | 57140 | 2237 | 167 | 2296 | 0 | 21130 | 4 | 1656 | 76844 |
| French Polynesia (PF) | 860 | 48 | 11 | 45 | 0 | 73 | 2 | 58 | 885 |
| Papua New Guinea (PG) | 14676 | 52 | 4 | 53 | 0 | 6175 | 1 | 127 | 20730 |
| Philippines (PH) | 64627 | 4249 | 33 | 4529 | 0 | 14392 | 2 | 7714 | 71620 |
| Pakistan (PK) | 31840 | 28 | 13957 | 572 | 0 | 98985 | 3 | 1329 | 144000 |
| Poland (PL) | 122026 | 4198 | 376 | 3866 | 0 | 2769 | 9 | 10817 | 114031 |
| Saint Pierre and Miquelon (PM) | 8 | 1 | 1 | 2 | 0 | 0 | 0 | 0 | 10 |
| Pitcairn Islands (PN) | 2 | 1 | 0 | 1 | 0 | 0 | 0 | 0 | 2 |
| Puerto Rico (PR) | 6254 | 270 | 0 | 227 | 3007 | 4 | 1 | 377 | 8846 |
| Palestine (PS) | 0 | 0 | 0 | 448 | 0 | 114 | 0 | 1 | 561 |
| Portugal (PT) | 28976 | 1331 | 40 | 1079 | 0 | 3333 | 7 | 1994 | 30110 |
| Palau (PW) | 60 | 10 | 1 | 29 | 0 | 22 | 0 | 5 | 97 |
| Paraguay (PY) | 2692 | 161 | 51 | 171 | 0 | 1657 | 1 | 159 | 4252 |
| Qatar (QA) | 227 | 0 | 126 | 43 | 0 | 113 | 1 | 43 | 467 |
| Réunion (RE) | 389 | 51 | 1 | 28 | 0 | 157 | 1 | 10 | 515 |
| Romania (RO) | 19593 | 10524 | 50 | 7149 | 0 | 1178 | 3 | 425 | 17024 |
| Serbia (RS) | 7514 | 0 | 5716 | 491 | 0 | 3576 | 2 | 686 | 16613 |
| Russia (RU) | 180662 | 3 | 33093 | 5309 | 0 | 83084 | 5 | 6740 | 295410 |
| Rwanda (RW) | 941 | 44 | 0 | 51 | 0 | 7835 | 1 | 37 | 8747 |
| Saudi Arabia (SA) | 10711 | 0 | 6926 | 160 | 0 | 678 | 4 | 546 | 17933 |
| Solomon Islands (SB) | 534 | 27 | 1 | 23 | 0 | 2007 | 0 | 5 | 2533 |
| Seychelles (SC) | 64 | 23 | 1 | 26 | 0 | 4 | 0 | 1 | 71 |
| Sudan (SD) | 13567 | 19 | 3971 | 112 | 0 | 329 | 0 | 810 | 17150 |
| Sweden (SE) | 49075 | 1308 | 33 | 1323 | 0 | 7384 | 5 | 1592 | 54920 |
| Singapore (SG) | 810 | 90 | 5 | 121 | 0 | 0 | 2 | 75 | 773 |
| Saint Helena (SH) | 29 | 6 | 1 | 6 | 0 | 2 | 0 | 1 | 31 |
| Slovenia (SI) | 7601 | 726 | 8 | 602 | 0 | 846 | 1 | 200 | 8132 |
| Svalbard and Jan Mayen (SJ) | 41 | 1 | 3 | 2 | 0 | 1 | 1 | 1 | 46 |
| Slovakia (SK) | 9625 | 1485 | 95 | 750 | 0 | 941 | 1 | 2294 | 7633 |
| Sierra Leone (SL) | 9167 | 90 | 4 | 88 | 0 | 5144 | 0 | 562 | 13751 |
| San Marino (SM) | 315 | 24 | 1 | 15 | 0 | 0 | 1 | 22 | 286 |
| Senegal (SN) | 9876 | 105 | 68 | 153 | 0 | 5971 | 1 | 96 | 15868 |
| Somalia (SO) | 7930 | 20 | 293 | 76 | 0 | 1671 | 0 | 180 | 9770 |
| Suriname (SR) | 501 | 48 | 3 | 35 | 0 | 314 | 1 | 39 | 767 |
| South Sudan (SS) | 1625 | 19 | 24 | 23 | 0 | 4736 | 0 | 75 | 6314 |
| São Tomé and Príncipe (ST) | 433 | 48 | 2 | 50 | 0 | 82 | 0 | 16 | 503 |
| El Salvador (SV) | 4963 | 201 | 8 | 102 | 0 | 1866 | 0 | 539 | 6199 |
| Sint Maarten (SX) | 29 | 5 | 0 | 7 | 0 | 24 | 0 | 0 | 55 |
| Syria (SY) | 9494 | 0 | 8476 | 308 | 0 | 3780 | 0 | 254 | 21804 |
| Eswatini (SZ) | 528 | 17 | 2 | 25 | 0 | 55 | 0 | 4 | 589 |
| Turks and Caicos Islands (TC) | 32 | 7 | 0 | 11 | 0 | 13 | 0 | 1 | 48 |
| Chad (TD) | 21313 | 9 | 483 | 74 | 0 | 1988 | 0 | 899 | 22950 |
| French Southern Territories (TF) | 49 | 1 | 17 | 1 | 0 | 0 | 0 | 0 | 66 |
| Togo (TG) | 1729 | 32 | 12 | 35 | 0 | 3018 | 0 | 55 | 4707 |
| Thailand (TH) | 27812 | 777 | 23432 | 1072 | 0 | 56114 | 2 | 3002 | 104653 |
| Tajikistan (TJ) | 2983 | 0 | 1646 | 103 | 0 | 1384 | 0 | 155 | 5961 |
| Tokelau (TK) | 6 | 1 | 0 | 3 | 0 | 0 | 0 | 0 | 8 |
| Timor-Leste (TL) | 2936 | 40 | 46 | 32 | 0 | 374 | 0 | 205 | 3143 |
| Turkmenistan (TM) | 1887 | 114 | 138 | 106 | 0 | 852 | 0 | 28 | 2841 |
| Tunisia (TN) | 3636 | 0 | 1320 | 286 | 0 | 1167 | 1 | 365 | 6045 |
| Tonga (TO) | 292 | 44 | 1 | 47 | 0 | 6 | 0 | 4 | 298 |
| Türkiye (TR) | 84316 | 4629 | 109 | 3968 | 0 | 8953 | 2 | 3104 | 89615 |
| Trinidad and Tobago (TT) | 366 | 34 | 0 | 27 | 0 | 231 | 0 | 1 | 589 |
| Tuvalu (TV) | 62 | 2 | 0 | 12 | 0 | 0 | 0 | 13 | 59 |
| Taiwan (TW) | 24574 | 0 | 22348 | 89 | 0 | 1058 | 1 | 4033 | 44037 |
| Tanzania (TZ) | 12866 | 283 | 51 | 320 | 0 | 4280 | 4 | 858 | 16380 |
| Ukraine (UA) | 40512 | 0 | 33127 | 5488 | 0 | 8661 | 2 | 5732 | 82058 |
| Uganda (UG) | 62926 | 283 | 1 | 212 | 0 | 2190 | 1 | 8677 | 56370 |
| United States Minor Outlying Islands (UM) | 11 | 0 | 0 | 0 | 0 | 1 | 0 | 0 | 12 |
| United States (US) | 208398 | 21803 | 256 | 21783 | 76430 | 0 | 41 | 2879 | 282226 |
| Uruguay (UY) | 1708 | 225 | 1 | 154 | 0 | 486 | 1 | 93 | 2032 |
| Uzbekistan (UZ) | 11806 | 123 | 6284 | 221 | 0 | 3417 | 2 | 951 | 20656 |
| Vatican City (VA) | 6 | 0 | 4 | 1 | 0 | 0 | 0 | 3 | 8 |
| Saint Vincent and the Grenadines (VC) | 83 | 16 | 0 | 25 | 0 | 29 | 0 | 0 | 121 |
| Venezuela (VE) | 19513 | 418 | 375 | 414 | 0 | 14478 | 1 | 426 | 33937 |
| British Virgin Islands (VG) | 42 | 2 | 0 | 2 | 0 | 10 | 0 | 0 | 52 |
| U.S. Virgin Islands (VI) | 343 | 6 | 0 | 8 | 0 | 29 | 0 | 9 | 365 |
| Vietnam (VN) | 24908 | 612 | 2221 | 893 | 0 | 29234 | 4 | 4607 | 52041 |
| Vanuatu (VU) | 1072 | 11 | 3 | 10 | 0 | 708 | 0 | 11 | 1771 |
| Wallis and Futuna (WF) | 56 | 7 | 2 | 8 | 0 | 9 | 0 | 1 | 67 |
| Samoa (WS) | 422 | 70 | 1 | 74 | 0 | 98 | 0 | 30 | 495 |
| XA (XA) | 1 | 0 | 1 | 0 | 0 | 0 | 0 | 0 | 2 |
| XB (XB) | 1 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 1 |
| XC (XC) | 6 | 0 | 4 | 0 | 0 | 0 | 0 | 1 | 9 |
| XD (XD) | 1 | 0 | 1 | 0 | 0 | 0 | 0 | 0 | 2 |
| XE (XE) | 11 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 11 |
| XG (XG) | 51 | 0 | 47 | 0 | 0 | 0 | 0 | 5 | 93 |
| XH (XH) | 48 | 0 | 47 | 0 | 0 | 0 | 0 | 2 | 93 |
| XI (XI) | 9 | 0 | 9 | 0 | 0 | 0 | 0 | 0 | 18 |
| XJ (XJ) | 4 | 0 | 1 | 0 | 0 | 0 | 0 | 0 | 5 |
| Kosovo (XK) | 2244 | 42 | 88 | 76 | 0 | 963 | 0 | 38 | 3291 |
| XL (XL) | 1 | 0 | 1 | 0 | 0 | 0 | 0 | 0 | 2 |
| XM (XM) | 1 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 1 |
| XN (XN) | 1 | 0 | 1 | 0 | 0 | 0 | 0 | 0 | 2 |
| XO (XO) | 3 | 0 | 3 | 0 | 0 | 0 | 0 | 0 | 6 |
| XP (XP) | 33 | 0 | 11 | 0 | 0 | 0 | 0 | 11 | 33 |
| XQ (XQ) | 7 | 0 | 1 | 0 | 0 | 0 | 0 | 0 | 8 |
| XR (XR) | 24 | 0 | 7 | 0 | 0 | 0 | 0 | 3 | 28 |
| XS (XS) | 6 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 6 |
| XT (XT) | 3 | 0 | 3 | 0 | 0 | 0 | 0 | 2 | 4 |
| XU (XU) | 13 | 0 | 8 | 0 | 0 | 0 | 0 | 0 | 21 |
| XW (XW) | 1225 | 0 | 1034 | 0 | 0 | 0 | 0 | 80 | 2179 |
| XX (XX) | 5 | 0 | 1 | 0 | 0 | 0 | 0 | 0 | 6 |
| XY (XY) | 49 | 0 | 29 | 0 | 0 | 0 | 0 | 3 | 75 |
| XZ (XZ) | 7 | 0 | 6 | 0 | 0 | 0 | 0 | 2 | 11 |
| Yemen (YE) | 67827 | 0 | 66448 | 316 | 0 | 7054 | 0 | 17368 | 124277 |
| Mayotte (YT) | 195 | 75 | 0 | 66 | 0 | 43 | 1 | 4 | 226 |
| South Africa (ZA) | 12302 | 723 | 17 | 989 | 0 | 8537 | 8 | 155 | 20975 |
| Zambia (ZM) | 1644 | 81 | 2 | 98 | 0 | 10392 | 1 | 18 | 12038 |
| Zimbabwe (ZW) | 984 | 65 | 10 | 69 | 0 | 1560 | 1 | 46 | 2513 |

## Who's On First: the villages of GeoNames, country by country

A row is kept when the list holds no place of the same name in the same country within 15 km (the rule of every source) and no populated place of any name within 300 m (the same place under another spelling). *outside its country*: none of the nine points around it (itself and eight 0.15 degree away) in its own country (Natural Earth 1:50m, the outlines the program uses, widened by 0.02 degree), a wrong position or a border that the outline cannot place. *unusable*: a name with no letter or digit, or the code of a disputed or special area (`XW` ...), which the place box cannot be told by a country word.

| Country | read | same name within 15 km | a place within 300 m | outside its country | unusable | kept |
|---|---|---|---|---|---|---|
| Andorra (AD) | 19 | 15 | 2 | 0 | 0 | 2 |
| United Arab Emirates (AE) | 248 | 90 | 43 | 0 | 0 | 115 |
| Afghanistan (AF) | 30752 | 2531 | 1434 | 1 | 0 | 26786 |
| Antigua and Barbuda (AG) | 97 | 36 | 6 | 1 | 0 | 54 |
| Anguilla (AI) | 25 | 13 | 3 | 0 | 0 | 9 |
| Albania (AL) | 4076 | 2325 | 567 | 0 | 0 | 1184 |
| Armenia (AM) | 2650 | 434 | 312 | 0 | 0 | 1904 |
| Angola (AO) | 14635 | 2694 | 627 | 1 | 0 | 11313 |
| Antarctica (AQ) | 2 | 1 | 1 | 0 | 0 | 0 |
| Argentina (AR) | 5388 | 2713 | 188 | 2 | 0 | 2485 |
| American Samoa (AS) | 49 | 37 | 3 | 7 | 0 | 2 |
| Austria (AT) | 14750 | 10002 | 1796 | 0 | 0 | 2952 |
| Aruba (AW) | 87 | 31 | 26 | 0 | 0 | 30 |
| Åland Islands (AX) | 327 | 60 | 31 | 40 | 0 | 196 |
| Azerbaijan (AZ) | 4747 | 1794 | 1594 | 1 | 0 | 1358 |
| Bosnia and Herzegovina (BA) | 21045 | 10351 | 1550 | 0 | 0 | 9144 |
| Barbados (BB) | 476 | 333 | 71 | 0 | 0 | 72 |
| Bangladesh (BD) | 48402 | 4929 | 2945 | 16 | 0 | 40512 |
| Belgium (BE) | 9630 | 2624 | 1227 | 0 | 0 | 5779 |
| Burkina Faso (BF) | 9064 | 4449 | 630 | 0 | 0 | 3985 |
| Bulgaria (BG) | 5010 | 3526 | 516 | 2 | 0 | 966 |
| Bahrain (BH) | 85 | 20 | 25 | 0 | 0 | 40 |
| Burundi (BI) | 6930 | 1979 | 96 | 0 | 0 | 4855 |
| Benin (BJ) | 3651 | 832 | 354 | 0 | 0 | 2465 |
| Saint Barthélemy (BL) | 12 | 8 | 4 | 0 | 0 | 0 |
| Bermuda (BM) | 14 | 3 | 2 | 0 | 0 | 9 |
| Brunei (BN) | 202 | 56 | 48 | 0 | 0 | 98 |
| Bolivia (BO) | 14827 | 2750 | 1301 | 0 | 0 | 10776 |
| Caribbean Netherlands (BQ) | 53 | 5 | 26 | 0 | 0 | 22 |
| Brazil (BR) | 39268 | 7412 | 1923 | 0 | 0 | 29933 |
| Bahamas (BS) | 315 | 86 | 36 | 19 | 0 | 174 |
| Bhutan (BT) | 213 | 35 | 14 | 2 | 0 | 162 |
| Botswana (BW) | 1653 | 210 | 23 | 0 | 0 | 1420 |
| Belarus (BY) | 24259 | 682 | 16614 | 1 | 0 | 6962 |
| Belize (BZ) | 425 | 183 | 15 | 2 | 0 | 225 |
| Democratic Republic of the Congo (CD) | 36484 | 5904 | 1823 | 1 | 0 | 28756 |
| Central African Republic (CF) | 5638 | 1330 | 478 | 2 | 0 | 3828 |
| Republic of the Congo (CG) | 5751 | 1221 | 154 | 0 | 0 | 4376 |
| Côte d'Ivoire (CI) | 10620 | 6108 | 955 | 0 | 0 | 3557 |
| Cook Islands (CK) | 34 | 6 | 0 | 26 | 0 | 2 |
| Chile (CL) | 3347 | 1396 | 288 | 10 | 0 | 1653 |
| Cameroon (CM) | 13307 | 4563 | 816 | 0 | 0 | 7928 |
| China (CN) | 674620 | 107887 | 111009 | 360 | 0 | 455364 |
| Colombia (CO) | 30463 | 5579 | 1233 | 33 | 0 | 23618 |
| Costa Rica (CR) | 1923 | 1211 | 231 | 0 | 0 | 481 |
| Cuba (CU) | 12050 | 4118 | 1631 | 9 | 0 | 6292 |
| Cape Verde (CV) | 275 | 126 | 39 | 9 | 0 | 101 |
| Curaçao (CW) | 47 | 24 | 12 | 0 | 0 | 11 |
| Christmas Island (CX) | 4 | 2 | 0 | 0 | 0 | 2 |
| Cyprus (CY) | 73 | 28 | 11 | 0 | 0 | 34 |
| Czechia (CZ) | 9674 | 7549 | 549 | 0 | 0 | 1576 |
| Germany (DE) | 165 | 142 | 10 | 0 | 0 | 13 |
| Djibouti (DJ) | 33 | 25 | 4 | 0 | 0 | 4 |
| Denmark (DK) | 5553 | 4188 | 157 | 1 | 0 | 1207 |
| Dominica (DM) | 90 | 51 | 17 | 0 | 0 | 22 |
| Dominican Republic (DO) | 7615 | 1594 | 591 | 1 | 0 | 5429 |
| Algeria (DZ) | 7822 | 1235 | 1286 | 0 | 0 | 5301 |
| Ecuador (EC) | 6965 | 2915 | 1140 | 1 | 0 | 2909 |
| Estonia (EE) | 5782 | 156 | 760 | 7 | 0 | 4859 |
| Egypt (EG) | 10324 | 777 | 1173 | 1 | 0 | 8373 |
| Western Sahara (EH) | 29 | 4 | 3 | 19 | 0 | 3 |
| Eritrea (ER) | 1336 | 124 | 107 | 5 | 0 | 1100 |
| Spain (ES) | 17565 | 11054 | 3283 | 2 | 0 | 3226 |
| Ethiopia (ET) | 10738 | 1604 | 604 | 1 | 0 | 8529 |
| Finland (FI) | 11689 | 3217 | 1563 | 29 | 0 | 6880 |
| Fiji (FJ) | 1975 | 305 | 245 | 73 | 0 | 1352 |
| Falkland Islands (FK) | 50 | 12 | 6 | 1 | 0 | 31 |
| Micronesia (FM) | 415 | 37 | 20 | 139 | 0 | 219 |
| Faroe Islands (FO) | 71 | 28 | 19 | 0 | 0 | 24 |
| France (FR) | 23312 | 13735 | 3520 | 45 | 0 | 6012 |
| Gabon (GA) | 3896 | 384 | 278 | 0 | 0 | 3234 |
| Grenada (GD) | 266 | 99 | 85 | 16 | 0 | 66 |
| Georgia (GE) | 4883 | 3107 | 471 | 0 | 0 | 1305 |
| French Guiana (GF) | 425 | 93 | 71 | 0 | 0 | 261 |
| Guernsey (GG) | 197 | 6 | 43 | 25 | 0 | 123 |
| Ghana (GH) | 9953 | 1926 | 1829 | 0 | 0 | 6198 |
| Gibraltar (GI) | 1 | 1 | 0 | 0 | 0 | 0 |
| Greenland (GL) | 116 | 12 | 2 | 10 | 0 | 92 |
| Gambia (GM) | 1606 | 347 | 517 | 0 | 0 | 742 |
| Guinea (GN) | 6749 | 3151 | 410 | 4 | 0 | 3184 |
| Guadeloupe (GP) | 1440 | 464 | 159 | 0 | 0 | 817 |
| Equatorial Guinea (GQ) | 2018 | 244 | 55 | 42 | 0 | 1677 |
| Greece (GR) | 9618 | 3418 | 3999 | 59 | 0 | 2142 |
| Guatemala (GT) | 9059 | 3705 | 765 | 3 | 0 | 4586 |
| Guam (GU) | 1 | 0 | 1 | 0 | 0 | 0 |
| Guinea-Bissau (GW) | 3851 | 595 | 715 | 23 | 0 | 2518 |
| Guyana (GY) | 470 | 159 | 27 | 0 | 0 | 284 |
| Hong Kong (HK) | 781 | 490 | 184 | 2 | 0 | 105 |
| Honduras (HN) | 11438 | 2282 | 2255 | 2 | 0 | 6899 |
| Croatia (HR) | 8624 | 6349 | 885 | 19 | 0 | 1371 |
| Haiti (HT) | 10714 | 3390 | 2079 | 0 | 0 | 5245 |
| Hungary (HU) | 8348 | 1777 | 3230 | 0 | 0 | 3341 |
| Indonesia (ID) | 246211 | 78396 | 34990 | 643 | 0 | 132182 |
| Ireland (IE) | 8326 | 5145 | 770 | 5 | 0 | 2406 |
| Israel (IL) | 641 | 377 | 169 | 5 | 0 | 90 |
| Isle of Man (IM) | 12 | 6 | 0 | 0 | 0 | 6 |
| India (IN) | 123963 | 27830 | 14653 | 8 | 0 | 81472 |
| British Indian Ocean Territory (IO) | 1 | 1 | 0 | 0 | 0 | 0 |
| Iraq (IQ) | 21346 | 5121 | 5657 | 0 | 0 | 10568 |
| Iran (IR) | 72378 | 14372 | 29099 | 9 | 0 | 28898 |
| Iceland (IS) | 45 | 5 | 2 | 0 | 0 | 38 |
| Italy (IT) | 48750 | 27192 | 5152 | 33 | 0 | 16373 |
| Jersey (JE) | 59 | 7 | 8 | 0 | 0 | 44 |
| Jamaica (JM) | 1960 | 799 | 217 | 1 | 0 | 943 |
| Jordan (JO) | 1047 | 156 | 259 | 0 | 0 | 632 |
| Japan (JP) | 41734 | 14612 | 9568 | 169 | 0 | 17385 |
| Kenya (KE) | 2735 | 1424 | 173 | 1 | 0 | 1137 |
| Kyrgyzstan (KG) | 2425 | 512 | 778 | 0 | 0 | 1135 |
| Cambodia (KH) | 10904 | 688 | 720 | 2 | 0 | 9494 |
| Kiribati (KI) | 1 | 1 | 0 | 0 | 0 | 0 |
| Comoros (KM) | 254 | 75 | 22 | 2 | 0 | 155 |
| Saint Kitts and Nevis (KN) | 95 | 34 | 18 | 0 | 0 | 43 |
| North Korea (KP) | 31189 | 2534 | 3611 | 2 | 0 | 25042 |
| South Korea (KR) | 50237 | 3998 | 7738 | 276 | 0 | 38225 |
| Kuwait (KW) | 38 | 3 | 3 | 1 | 0 | 31 |
| Cayman Islands (KY) | 60 | 56 | 1 | 1 | 0 | 2 |
| Kazakhstan (KZ) | 11558 | 492 | 4254 | 1 | 0 | 6811 |
| Laos (LA) | 13077 | 1245 | 3010 | 1 | 0 | 8821 |
| Lebanon (LB) | 3219 | 801 | 973 | 0 | 0 | 1445 |
| Saint Lucia (LC) | 168 | 114 | 20 | 0 | 0 | 34 |
| Liechtenstein (LI) | 53 | 11 | 17 | 0 | 0 | 25 |
| Sri Lanka (LK) | 17345 | 2666 | 2743 | 10 | 0 | 11926 |
| Liberia (LR) | 6227 | 3164 | 1849 | 1 | 0 | 1213 |
| Lesotho (LS) | 373 | 152 | 79 | 0 | 0 | 142 |
| Lithuania (LT) | 19380 | 18672 | 156 | 0 | 0 | 552 |
| Latvia (LV) | 3655 | 2358 | 225 | 0 | 0 | 1072 |
| Libya (LY) | 725 | 306 | 216 | 0 | 0 | 203 |
| Morocco (MA) | 43043 | 3760 | 6659 | 6 | 0 | 32618 |
| Moldova (MD) | 944 | 701 | 100 | 0 | 0 | 143 |
| Montenegro (ME) | 3584 | 2158 | 260 | 0 | 0 | 1166 |
| Saint Martin (French part) (MF) | 51 | 24 | 8 | 0 | 0 | 19 |
| Madagascar (MG) | 23976 | 5106 | 1619 | 18 | 0 | 17233 |
| Marshall Islands (MH) | 103 | 12 | 2 | 75 | 0 | 14 |
| North Macedonia (MK) | 1775 | 626 | 482 | 0 | 0 | 667 |
| Mali (ML) | 14849 | 6455 | 3485 | 10 | 0 | 4899 |
| Myanmar (MM) | 38350 | 4465 | 14212 | 3 | 0 | 19670 |
| Mongolia (MN) | 1483 | 297 | 34 | 0 | 0 | 1152 |
| Macao (MO) | 6 | 0 | 0 | 6 | 0 | 0 |
| Northern Mariana Islands (MP) | 26 | 3 | 14 | 0 | 0 | 9 |
| Martinique (MQ) | 878 | 221 | 81 | 0 | 0 | 576 |
| Mauritania (MR) | 1034 | 927 | 40 | 3 | 0 | 64 |
| Montserrat (MS) | 71 | 14 | 32 | 0 | 0 | 25 |
| Malta (MT) | 93 | 5 | 14 | 0 | 0 | 74 |
| Mauritius (MU) | 422 | 225 | 11 | 43 | 0 | 143 |
| Maldives (MV) | 78 | 2 | 1 | 71 | 0 | 4 |
| Malawi (MW) | 4876 | 674 | 618 | 0 | 0 | 3584 |
| Mexico (MX) | 214361 | 48102 | 17675 | 3 | 0 | 148581 |
| Malaysia (MY) | 18800 | 2489 | 3809 | 61 | 0 | 12441 |
| Mozambique (MZ) | 22537 | 1332 | 357 | 7 | 0 | 20841 |
| New Caledonia (NC) | 584 | 113 | 64 | 15 | 0 | 392 |
| Niger (NE) | 12817 | 10127 | 1139 | 6 | 0 | 1545 |
| Norfolk Island (NF) | 3 | 2 | 0 | 0 | 0 | 1 |
| Nigeria (NG) | 50734 | 13886 | 3488 | 7 | 0 | 33353 |
| Nicaragua (NI) | 2556 | 1209 | 234 | 1 | 0 | 1112 |
| Netherlands (NL) | 3281 | 2403 | 206 | 1 | 0 | 671 |
| Norway (NO) | 9530 | 5377 | 1197 | 62 | 0 | 2894 |
| Nepal (NP) | 80142 | 21845 | 6031 | 0 | 0 | 52266 |
| Nauru (NR) | 8 | 8 | 0 | 0 | 0 | 0 |
| Niue (NU) | 33 | 11 | 4 | 0 | 0 | 18 |
| New Zealand (NZ) | 725 | 25 | 3 | 0 | 0 | 697 |
| Oman (OM) | 2091 | 783 | 401 | 4 | 0 | 903 |
| Panama (PA) | 6489 | 1815 | 693 | 1 | 0 | 3980 |
| Peru (PE) | 39395 | 14927 | 3338 | 0 | 0 | 21130 |
| French Polynesia (PF) | 260 | 69 | 34 | 84 | 0 | 73 |
| Papua New Guinea (PG) | 11412 | 4103 | 949 | 185 | 0 | 6175 |
| Philippines (PH) | 38292 | 17637 | 5709 | 554 | 0 | 14392 |
| Pakistan (PK) | 129839 | 14079 | 16773 | 2 | 0 | 98985 |
| Poland (PL) | 35414 | 30473 | 2170 | 2 | 0 | 2769 |
| Saint Pierre and Miquelon (PM) | 3 | 2 | 1 | 0 | 0 | 0 |
| Pitcairn Islands (PN) | 1 | 0 | 0 | 1 | 0 | 0 |
| Puerto Rico (PR) | 2044 | 2033 | 7 | 0 | 0 | 4 |
| Palestine (PS) | 187 | 10 | 63 | 0 | 0 | 114 |
| Portugal (PT) | 14277 | 9281 | 1614 | 49 | 0 | 3333 |
| Palau (PW) | 67 | 18 | 21 | 6 | 0 | 22 |
| Paraguay (PY) | 1797 | 104 | 35 | 1 | 0 | 1657 |
| Qatar (QA) | 134 | 4 | 17 | 0 | 0 | 113 |
| Réunion (RE) | 310 | 131 | 22 | 0 | 0 | 157 |
| Romania (RO) | 1909 | 248 | 483 | 0 | 0 | 1178 |
| Serbia (RS) | 8712 | 4400 | 736 | 0 | 0 | 3576 |
| Russia (RU) | 178212 | 17934 | 77174 | 20 | 0 | 83084 |
| Rwanda (RW) | 10023 | 1965 | 223 | 0 | 0 | 7835 |
| Saudi Arabia (SA) | 2513 | 1593 | 241 | 1 | 0 | 678 |
| Solomon Islands (SB) | 2514 | 126 | 304 | 77 | 0 | 2007 |
| Seychelles (SC) | 25 | 14 | 2 | 5 | 0 | 4 |
| Sudan (SD) | 7312 | 6793 | 185 | 5 | 0 | 329 |
| Sweden (SE) | 24947 | 16270 | 1257 | 36 | 0 | 7384 |
| Saint Helena (SH) | 6 | 4 | 0 | 0 | 0 | 2 |
| Slovenia (SI) | 6033 | 5009 | 170 | 8 | 0 | 846 |
| Svalbard and Jan Mayen (SJ) | 5 | 4 | 0 | 0 | 0 | 1 |
| Slovakia (SK) | 3685 | 2453 | 291 | 0 | 0 | 941 |
| Sierra Leone (SL) | 13933 | 7094 | 1691 | 4 | 0 | 5144 |
| San Marino (SM) | 14 | 14 | 0 | 0 | 0 | 0 |
| Senegal (SN) | 9426 | 2338 | 1116 | 1 | 0 | 5971 |
| Somalia (SO) | 4434 | 2080 | 682 | 1 | 0 | 1671 |
| Suriname (SR) | 425 | 87 | 24 | 0 | 0 | 314 |
| South Sudan (SS) | 5191 | 329 | 111 | 15 | 0 | 4736 |
| São Tomé and Príncipe (ST) | 232 | 123 | 27 | 0 | 0 | 82 |
| El Salvador (SV) | 3237 | 1023 | 348 | 0 | 0 | 1866 |
| Sint Maarten (SX) | 52 | 19 | 9 | 0 | 0 | 24 |
| Syria (SY) | 10173 | 2234 | 4153 | 6 | 0 | 3780 |
| Eswatini (SZ) | 81 | 24 | 2 | 0 | 0 | 55 |
| Turks and Caicos Islands (TC) | 33 | 9 | 3 | 8 | 0 | 13 |
| Chad (TD) | 11617 | 8885 | 743 | 1 | 0 | 1988 |
| French Southern Territories (TF) | 1 | 0 | 0 | 1 | 0 | 0 |
| Togo (TG) | 4108 | 532 | 557 | 1 | 0 | 3018 |
| Thailand (TH) | 84443 | 21719 | 6575 | 35 | 0 | 56114 |
| Tajikistan (TJ) | 2541 | 488 | 669 | 0 | 0 | 1384 |
| Tokelau (TK) | 2 | 2 | 0 | 0 | 0 | 0 |
| Timor-Leste (TL) | 3287 | 2436 | 477 | 0 | 0 | 374 |
| Turkmenistan (TM) | 1242 | 180 | 209 | 1 | 0 | 852 |
| Tunisia (TN) | 1582 | 207 | 206 | 2 | 0 | 1167 |
| Tonga (TO) | 136 | 89 | 3 | 38 | 0 | 6 |
| Türkiye (TR) | 49419 | 36082 | 4383 | 1 | 0 | 8953 |
| Trinidad and Tobago (TT) | 415 | 157 | 26 | 1 | 0 | 231 |
| Taiwan (TW) | 15507 | 12928 | 1265 | 256 | 0 | 1058 |
| Tanzania (TZ) | 7395 | 2054 | 1058 | 3 | 0 | 4280 |
| Ukraine (UA) | 27423 | 12807 | 5254 | 701 | 0 | 8661 |
| Uganda (UG) | 10855 | 7553 | 1112 | 0 | 0 | 2190 |
| United States Minor Outlying Islands (UM) | 1 | 0 | 0 | 0 | 0 | 1 |
| Uruguay (UY) | 858 | 339 | 33 | 0 | 0 | 486 |
| Uzbekistan (UZ) | 6934 | 2707 | 806 | 4 | 0 | 3417 |
| Saint Vincent and the Grenadines (VC) | 80 | 35 | 10 | 6 | 0 | 29 |
| Venezuela (VE) | 22699 | 7268 | 937 | 16 | 0 | 14478 |
| British Virgin Islands (VG) | 16 | 5 | 1 | 0 | 0 | 10 |
| U.S. Virgin Islands (VI) | 180 | 139 | 12 | 0 | 0 | 29 |
| Vietnam (VN) | 40478 | 6254 | 4968 | 22 | 0 | 29234 |
| Vanuatu (VU) | 1266 | 139 | 358 | 61 | 0 | 708 |
| Wallis and Futuna (WF) | 35 | 4 | 8 | 14 | 0 | 9 |
| Samoa (WS) | 260 | 141 | 21 | 0 | 0 | 98 |
| Kosovo (XK) | 2433 | 642 | 828 | 0 | 0 | 963 |
| Yemen (YE) | 29678 | 17943 | 4624 | 57 | 0 | 7054 |
| Mayotte (YT) | 115 | 59 | 13 | 0 | 0 | 43 |
| South Africa (ZA) | 10336 | 1554 | 240 | 5 | 0 | 8537 |
| Zambia (ZM) | 12668 | 547 | 1729 | 0 | 0 | 10392 |
| Zimbabwe (ZW) | 1725 | 159 | 6 | 0 | 0 | 1560 |

## What is not here

**No claim of completeness.** Overture Maps carries the places that OpenStreetMap carries, GeoNames cities500 the places of 500 inhabitants and over, Who's On First the villages that GeoNames held in its 2024 snapshot: a country whose villages are in none of them is shorter here than on the ground, and a village founded or renamed after these snapshots is missing. Villages missing from the list are found by the online place search if you tick it, or by a postal code (`docs/POSTAL_COVERAGE.md`). The United States, Canada, Australia and the United Kingdom have no Who's On First rows (the first-level region of a place is needed there, and the OpenStreetMap and GNIS rows are the thick ones).

**Hosts tried for this list (the answers of the build machine's network).** Reached, and used: `raw.githubusercontent.com` (the postal files, test data), `codeload.github.com` (the repository archives of Who's On First and of countries-states-cities-database), `pypi.org` (the GeoNames wheel), `prd-tnm.s3.amazonaws.com` (GNIS), the public bucket of Overture Maps (divisions and places themes). Reached, nothing usable beyond what is above: `registry.npmjs.org` (the npm packages that carry GeoNames, such as `all-the-cities`, carry cities500 again), `pypi.org` packages (`reverse_geocoder`, `pgeocode` and others read cities1000 or download at run time), `gitlab.com`, `bitbucket.org`, `proxy.golang.org`, `index.crates.io`, `api.nuget.org`, `rubygems.org`. Reached, read, not merged: the repository `dr5hn/countries-states-cities-database` (ODbL 1.0, 176,659 cities: 8,012 have no place of that name in the list, mostly districts and provinces named like a town, and its README says that the redistribution basis of 233 of its sources is still under review, so none of it is bundled). Refused (connection rejected by the proxy, or no answer): `download.geonames.org`, `www.geonames.org`, `public.opendatasoft.com`, `data.opendatasoft.com`, `geonames.usgs.gov`, `geonames.nga.mil`, `download.geofabrik.de`, `planet.openstreetmap.org`, `overpass-api.de`, `dist.whosonfirst.org`, `data.whosonfirst.org`, `www.naturalearthdata.com`, `naciscdn.org`, `huggingface.co`, `www.wikidata.org`, `query.wikidata.org`, `en.wikipedia.org`, `dumps.wikimedia.org`, `www2.census.gov`, `zenodo.org`, `data.humdata.org`, `data.gov.il`, `www.geoboundaries.org`, `registry.opendata.aws`, `unpkg.com`, `cdn.jsdelivr.net`, `opendata.arcgis.com`, `services2.arcgis.com`, `api.github.com`. Answered with an error page and not used: `github.com` (the archive link redirects; the search and the repository pages answer 403), `www.npmjs.com`, `crates.io`, `sourceforge.net` (403), `repo1.maven.org` (429). The complete GeoNames dump (allCountries) and the national gazetteers of countries other than the United States could therefore not be read.
