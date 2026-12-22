# Places: what is bundled

Terrain Builder finds a place by its name offline, anywhere on Earth: the file `places.bin` of the plug-in holds **5,345,918 named places** of 274 countries and territories: the localities (cities, towns, villages, hamlets), local administrative areas, neighbourhoods, counties, regions and countries of every country. The file is made by `tools/gazetteer/build_places.py` from four sources (below); each row is a name, a country, a region (a US state, a Canadian province, an Australian state or a UK nation where the place box knows it), a position (good to about 100 m), a population when a source has one and a kind (city, town, village, hamlet, ...).

| Source | Licence | What was read |
|---|---|---|
| Overture Maps Foundation, divisions theme, release 2026-12-16.0 (https://docs.overturemaps.org/), file SHA-256 `76aa551488ef9e04b932d1c749ea2096dc47a280baab727be394a168a5314b4b` | per record: OpenStreetMap contributors, ODbL 1.0 (about 99 %); CC0 1.0; CC BY 4.0 (geoBoundaries) | 4,714,452 places of the world (the names, countries and positions of the places, the population where the record has one) |
| GeoNames cities500 (https://www.geonames.org/), from the PyPI wheel geonamescache 3.0.2 (SHA-256 `b830e8942f2d58c7e68782dcf4dff2ffe8c4104a35ee881ed1ad4023cefcdba4`) | Creative Commons Attribution 4.0 | 234,899 populated places of 500 inhabitants and over, with their population |
| USGS Geographic Names Information System, Domestic Names, `DomesticNames_AllStates_Text.zip` of https://prd-tnm.s3.amazonaws.com/StagedProducts/GeographicNames/DomesticNames/ (SHA-256 `070d15cd8cc658f7be74926cd93995a2532a8db8fa42fbc6e7ce12babbc3887c`) | public domain (US Government work) | 267,257 populated places, census designated places, civil divisions and military sites of the United States and its territories |
| the 360 hand-made rows (`tools/gazetteer/base_gazetteer.txt`) | facts | cities and landmarks with their alternative names |

A place of one source that another source also has (the same name in the same country within 15 km) is bundled once: the GeoNames and hand-made rows win (they carry the population), the GNIS rows stand when no other source has the place, the Overture row stands otherwise. A name that has an English form in Overture is also bundled under it; the same name in the same country is kept once for one place (within 15 km; a county, region or country named like a populated place of the same country within 200 km is that place). The columns below are exact: *bundled = Overture rows - repeats + English forms + GeoNames + GNIS rows kept + hand-made - one place* (*one place*: rows of one country with the same name that name the same place, a city and its municipality, the English and the local spelling, a county named like its main town, are kept once); `PlacesCoverageTests` checks them against the file.

Credit: "Places: (c) OpenStreetMap contributors (ODbL 1.0, https://www.openstreetmap.org/copyright), Overture Maps Foundation, GeoNames (CC BY 4.0, https://www.geonames.org), US Geological Survey GNIS". The file `places.bin` is a database made from these sources and is offered under the ODbL 1.0 for its OpenStreetMap part (the share-alike rule is about the database, not about the program that reads it).

| Country | Overture rows | repeats | English forms | GeoNames | GNIS kept | hand-made | one place | bundled |
|---|---|---|---|---|---|---|---|---|
| Andorra (AD) | 92 | 25 | 0 | 20 | 0 | 1 | 3 | 85 |
| United Arab Emirates (AE) | 1795 | 2 | 1389 | 107 | 0 | 2 | 561 | 2730 |
| Afghanistan (AF) | 4040 | 2 | 2010 | 319 | 0 | 1 | 451 | 5917 |
| Antigua and Barbuda (AG) | 84 | 26 | 0 | 41 | 0 | 0 | 0 | 99 |
| Anguilla (AI) | 20 | 7 | 0 | 14 | 0 | 0 | 0 | 27 |
| Albania (AL) | 4850 | 382 | 44 | 419 | 0 | 0 | 69 | 4862 |
| Armenia (AM) | 1481 | 0 | 1446 | 625 | 0 | 2 | 699 | 2855 |
| Angola (AO) | 4103 | 410 | 31 | 565 | 0 | 1 | 151 | 4139 |
| Antarctica (AQ) | 48 | 0 | 28 | 0 | 0 | 0 | 0 | 76 |
| Argentina (AR) | 31154 | 1823 | 341 | 1200 | 0 | 5 | 1557 | 29320 |
| American Samoa (AS) | 111 | 23 | 1 | 28 | 94 | 0 | 10 | 201 |
| Austria (AT) | 29685 | 2842 | 17 | 3045 | 0 | 6 | 1122 | 28789 |
| Australia (AU) | 21699 | 6381 | 5 | 4899 | 0 | 11 | 558 | 19675 |
| Aruba (AW) | 137 | 13 | 0 | 14 | 0 | 0 | 9 | 129 |
| Åland Islands (AX) | 206 | 25 | 4 | 21 | 0 | 0 | 14 | 192 |
| Azerbaijan (AZ) | 4910 | 112 | 404 | 245 | 0 | 2 | 137 | 5312 |
| Bosnia and Herzegovina (BA) | 14893 | 459 | 2511 | 312 | 0 | 1 | 3341 | 13917 |
| Barbados (BB) | 975 | 17 | 0 | 16 | 0 | 0 | 175 | 799 |
| Bangladesh (BD) | 6943 | 6 | 5328 | 161 | 0 | 2 | 546 | 11882 |
| Belgium (BE) | 8431 | 2286 | 49 | 2256 | 0 | 11 | 158 | 8303 |
| Burkina Faso (BF) | 11335 | 168 | 224 | 118 | 0 | 0 | 1256 | 10253 |
| Bulgaria (BG) | 9285 | 0 | 6458 | 333 | 0 | 1 | 1070 | 15007 |
| Bahrain (BH) | 123 | 0 | 92 | 11 | 0 | 0 | 7 | 219 |
| Burundi (BI) | 1843 | 67 | 2 | 33 | 0 | 0 | 146 | 1665 |
| Benin (BJ) | 13540 | 118 | 12 | 87 | 0 | 0 | 809 | 12712 |
| Saint Barthélemy (BL) | 47 | 2 | 0 | 1 | 0 | 0 | 6 | 40 |
| Bermuda (BM) | 24 | 3 | 0 | 12 | 0 | 0 | 1 | 32 |
| Brunei (BN) | 432 | 50 | 55 | 63 | 0 | 0 | 80 | 420 |
| Bolivia (BO) | 21939 | 165 | 113 | 183 | 0 | 3 | 495 | 21578 |
| Caribbean Netherlands (BQ) | 29 | 3 | 0 | 10 | 0 | 0 | 0 | 36 |
| Brazil (BR) | 153456 | 5776 | 51 | 5889 | 0 | 11 | 9540 | 144091 |
| Bahamas (BS) | 683 | 25 | 1 | 28 | 0 | 0 | 7 | 680 |
| Bhutan (BT) | 1972 | 7 | 62 | 34 | 0 | 1 | 44 | 2018 |
| Bouvet Island (BV) | 1 | 0 | 1 | 0 | 0 | 0 | 0 | 2 |
| Botswana (BW) | 648 | 104 | 1 | 139 | 0 | 1 | 14 | 671 |
| Belarus (BY) | 26004 | 0 | 2635 | 314 | 0 | 1 | 748 | 28206 |
| Belize (BZ) | 751 | 165 | 1 | 138 | 0 | 0 | 69 | 656 |
| Canada (CA) | 22920 | 3183 | 422 | 3246 | 0 | 14 | 1060 | 22359 |
| Cocos (Keeling) Islands (CC) | 6 | 1 | 2 | 1 | 0 | 0 | 1 | 7 |
| Democratic Republic of the Congo (CD) | 18596 | 142 | 21 | 118 | 0 | 1 | 974 | 17620 |
| Central African Republic (CF) | 4471 | 68 | 1 | 51 | 0 | 0 | 122 | 4333 |
| Republic of the Congo (CG) | 1596 | 52 | 10 | 60 | 0 | 0 | 65 | 1549 |
| Switzerland (CH) | 17472 | 2627 | 15 | 1897 | 0 | 21 | 1458 | 15320 |
| Côte d'Ivoire (CI) | 10004 | 3767 | 48 | 5136 | 0 | 1 | 114 | 11308 |
| Cook Islands (CK) | 67 | 2 | 1 | 2 | 0 | 0 | 0 | 68 |
| Chile (CL) | 25344 | 306 | 76 | 315 | 0 | 6 | 588 | 24847 |
| Cameroon (CM) | 12428 | 127 | 20 | 145 | 0 | 0 | 368 | 12098 |
| China (CN) | 575029 | 1 | 297558 | 16047 | 0 | 9 | 56888 | 831754 |
| Colombia (CO) | 29070 | 1981 | 34 | 1179 | 0 | 3 | 1703 | 26602 |
| CP (CP) | 2 | 0 | 2 | 0 | 0 | 0 | 2 | 2 |
| Costa Rica (CR) | 9038 | 213 | 62 | 137 | 0 | 2 | 658 | 8368 |
| Cuba (CU) | 8535 | 340 | 13 | 212 | 0 | 3 | 193 | 8230 |
| Cape Verde (CV) | 764 | 142 | 2 | 228 | 0 | 0 | 36 | 816 |
| Curaçao (CW) | 391 | 8 | 0 | 14 | 0 | 0 | 19 | 378 |
| Christmas Island (CX) | 8 | 1 | 0 | 1 | 0 | 0 | 1 | 7 |
| Cyprus (CY) | 1244 | 76 | 632 | 132 | 0 | 3 | 138 | 1797 |
| Czechia (CZ) | 26253 | 5381 | 35 | 2754 | 0 | 3 | 4122 | 19542 |
| Germany (DE) | 118141 | 12942 | 62 | 11870 | 0 | 27 | 9562 | 107596 |
| Djibouti (DJ) | 209 | 2 | 77 | 32 | 0 | 0 | 32 | 284 |
| Denmark (DK) | 11376 | 492 | 117 | 505 | 0 | 5 | 155 | 11356 |
| Dominica (DM) | 123 | 21 | 0 | 20 | 0 | 0 | 0 | 122 |
| Dominican Republic (DO) | 4813 | 317 | 24 | 213 | 0 | 1 | 167 | 4567 |
| Algeria (DZ) | 13538 | 69 | 3949 | 351 | 0 | 2 | 564 | 17207 |
| Ecuador (EC) | 20032 | 650 | 147 | 542 | 0 | 2 | 897 | 19176 |
| Estonia (EE) | 5223 | 33 | 63 | 218 | 0 | 1 | 146 | 5326 |
| Egypt (EG) | 10862 | 80 | 9901 | 256 | 0 | 5 | 4758 | 16186 |
| Western Sahara (EH) | 0 | 0 | 0 | 27 | 0 | 0 | 0 | 27 |
| Eritrea (ER) | 519 | 7 | 321 | 18 | 0 | 0 | 59 | 792 |
| Spain (ES) | 112464 | 7390 | 122 | 7399 | 0 | 14 | 15780 | 96829 |
| Ethiopia (ET) | 3759 | 94 | 496 | 255 | 0 | 2 | 107 | 4311 |
| Finland (FI) | 17855 | 1212 | 138 | 930 | 0 | 4 | 1053 | 16662 |
| Fiji (FJ) | 600 | 13 | 1 | 16 | 0 | 1 | 9 | 596 |
| Falkland Islands (FK) | 150 | 2 | 0 | 1 | 0 | 0 | 17 | 132 |
| Micronesia (FM) | 129 | 33 | 1 | 61 | 0 | 0 | 2 | 156 |
| Faroe Islands (FO) | 406 | 34 | 7 | 35 | 0 | 1 | 10 | 405 |
| France (FR) | 324569 | 16571 | 77 | 15362 | 0 | 22 | 24782 | 298677 |
| Gabon (GA) | 1227 | 46 | 11 | 50 | 0 | 0 | 9 | 1233 |
| United Kingdom (GB) | 61793 | 6056 | 614 | 5912 | 0 | 15 | 1606 | 60672 |
| Grenada (GD) | 152 | 8 | 0 | 10 | 0 | 0 | 1 | 153 |
| Georgia (GE) | 5167 | 0 | 4944 | 218 | 0 | 1 | 399 | 9931 |
| French Guiana (GF) | 880 | 22 | 1 | 18 | 0 | 1 | 34 | 844 |
| Guernsey (GG) | 36 | 18 | 0 | 12 | 0 | 0 | 3 | 27 |
| Ghana (GH) | 9376 | 94 | 1 | 120 | 0 | 1 | 107 | 9297 |
| Gibraltar (GI) | 11 | 3 | 0 | 7 | 0 | 1 | 1 | 15 |
| Greenland (GL) | 231 | 17 | 7 | 18 | 0 | 1 | 12 | 228 |
| Gambia (GM) | 1222 | 111 | 6 | 180 | 0 | 0 | 10 | 1287 |
| Guinea (GN) | 12203 | 74 | 11 | 83 | 0 | 0 | 582 | 11641 |
| Guadeloupe (GP) | 644 | 26 | 1 | 25 | 0 | 1 | 27 | 618 |
| Equatorial Guinea (GQ) | 209 | 32 | 6 | 27 | 0 | 0 | 12 | 198 |
| Greece (GR) | 15444 | 2 | 8432 | 1986 | 0 | 5 | 1515 | 24350 |
| South Georgia and the South Sandwich Islands (GS) | 11 | 1 | 1 | 1 | 0 | 0 | 0 | 12 |
| Guatemala (GT) | 9959 | 601 | 28 | 340 | 0 | 1 | 336 | 9391 |
| Guam (GU) | 54 | 5 | 0 | 28 | 223 | 0 | 3 | 297 |
| Guinea-Bissau (GW) | 1020 | 38 | 10 | 52 | 0 | 0 | 6 | 1038 |
| Guyana (GY) | 1200 | 25 | 14 | 23 | 0 | 1 | 62 | 1151 |
| Hong Kong (HK) | 1818 | 0 | 1779 | 324 | 0 | 1 | 248 | 3674 |
| Heard Island and McDonald Islands (HM) | 2 | 0 | 0 | 0 | 0 | 0 | 0 | 2 |
| Honduras (HN) | 5851 | 630 | 13 | 544 | 0 | 0 | 222 | 5556 |
| Croatia (HR) | 22966 | 1719 | 43 | 1215 | 0 | 2 | 1815 | 20692 |
| Haiti (HT) | 4996 | 98 | 17 | 113 | 0 | 0 | 146 | 4882 |
| Hungary (HU) | 8760 | 1197 | 57 | 1223 | 0 | 1 | 155 | 8689 |
| Indonesia (ID) | 130397 | 5042 | 196 | 9300 | 0 | 3 | 20858 | 113996 |
| Ireland (IE) | 54371 | 780 | 1724 | 566 | 0 | 4 | 4111 | 51774 |
| Israel (IL) | 2741 | 0 | 2595 | 724 | 0 | 2 | 532 | 5530 |
| Isle of Man (IM) | 112 | 36 | 0 | 21 | 0 | 0 | 2 | 95 |
| India (IN) | 360776 | 4722 | 2078 | 7094 | 0 | 12 | 34623 | 330615 |
| British Indian Ocean Territory (IO) | 5 | 2 | 0 | 2 | 0 | 0 | 0 | 5 |
| Iraq (IQ) | 16883 | 4 | 12915 | 169 | 0 | 2 | 814 | 29151 |
| Iran (IR) | 59629 | 1 | 25590 | 2459 | 0 | 2 | 2793 | 84886 |
| Iceland (IS) | 403 | 49 | 15 | 50 | 0 | 1 | 23 | 397 |
| Italy (IT) | 98178 | 10724 | 108 | 11854 | 0 | 20 | 3896 | 95540 |
| Jersey (JE) | 125 | 10 | 0 | 6 | 0 | 0 | 11 | 110 |
| Jamaica (JM) | 2418 | 99 | 2 | 104 | 0 | 1 | 64 | 2362 |
| Jordan (JO) | 2563 | 1 | 751 | 148 | 0 | 1 | 971 | 2491 |
| Japan (JP) | 221440 | 1083 | 129103 | 2188 | 0 | 10 | 13637 | 338021 |
| Kenya (KE) | 11863 | 334 | 26 | 336 | 0 | 2 | 674 | 11219 |
| Kyrgyzstan (KG) | 2370 | 0 | 1163 | 111 | 0 | 0 | 189 | 3455 |
| Cambodia (KH) | 2266 | 95 | 1510 | 337 | 0 | 1 | 242 | 3777 |
| Kiribati (KI) | 162 | 2 | 5 | 37 | 0 | 0 | 0 | 202 |
| Comoros (KM) | 384 | 14 | 202 | 119 | 0 | 0 | 95 | 596 |
| Saint Kitts and Nevis (KN) | 113 | 14 | 0 | 18 | 0 | 0 | 0 | 117 |
| North Korea (KP) | 5414 | 0 | 4258 | 127 | 0 | 0 | 244 | 9555 |
| South Korea (KR) | 23766 | 0 | 22483 | 311 | 0 | 3 | 2474 | 44089 |
| Kuwait (KW) | 1132 | 4 | 939 | 28 | 0 | 0 | 396 | 1699 |
| Cayman Islands (KY) | 83 | 48 | 0 | 72 | 0 | 0 | 0 | 107 |
| Kazakhstan (KZ) | 12031 | 0 | 2300 | 351 | 0 | 1 | 735 | 13948 |
| Laos (LA) | 6661 | 7 | 4794 | 107 | 0 | 1 | 274 | 11282 |
| Lebanon (LB) | 2149 | 0 | 2004 | 52 | 0 | 2 | 173 | 4034 |
| Saint Lucia (LC) | 477 | 43 | 0 | 38 | 0 | 0 | 18 | 454 |
| Liechtenstein (LI) | 51 | 25 | 0 | 14 | 0 | 1 | 1 | 40 |
| Sri Lanka (LK) | 6311 | 71 | 5 | 89 | 0 | 1 | 107 | 6228 |
| Liberia (LR) | 13478 | 25 | 1 | 27 | 0 | 0 | 270 | 13211 |
| Lesotho (LS) | 6554 | 41 | 0 | 47 | 0 | 0 | 136 | 6424 |
| Lithuania (LT) | 21525 | 197 | 62 | 164 | 0 | 1 | 870 | 20685 |
| Luxembourg (LU) | 1062 | 385 | 18 | 235 | 0 | 3 | 79 | 854 |
| Latvia (LV) | 9466 | 171 | 17 | 147 | 0 | 1 | 469 | 8991 |
| Libya (LY) | 1471 | 0 | 1223 | 119 | 0 | 0 | 152 | 2661 |
| Morocco (MA) | 15162 | 3 | 3756 | 480 | 0 | 4 | 483 | 18916 |
| Monaco (MC) | 23 | 10 | 1 | 10 | 0 | 1 | 1 | 24 |
| Moldova (MD) | 2365 | 121 | 212 | 94 | 0 | 0 | 95 | 2455 |
| Montenegro (ME) | 4194 | 63 | 39 | 66 | 0 | 0 | 167 | 4069 |
| Saint Martin (French part) (MF) | 34 | 8 | 1 | 9 | 0 | 0 | 1 | 35 |
| Madagascar (MG) | 21706 | 159 | 11 | 152 | 0 | 1 | 2537 | 19174 |
| Marshall Islands (MH) | 96 | 7 | 44 | 26 | 0 | 0 | 51 | 108 |
| North Macedonia (MK) | 2442 | 12 | 2161 | 302 | 0 | 0 | 291 | 4602 |
| Mali (ML) | 18256 | 77 | 62 | 94 | 0 | 0 | 138 | 18197 |
| Myanmar (MM) | 59035 | 14 | 56931 | 575 | 0 | 2 | 7980 | 108549 |
| Mongolia (MN) | 1085 | 0 | 979 | 332 | 0 | 2 | 796 | 1602 |
| Macao (MO) | 74 | 0 | 30 | 8 | 0 | 2 | 16 | 98 |
| Northern Mariana Islands (MP) | 71 | 2 | 1 | 10 | 147 | 0 | 5 | 222 |
| Martinique (MQ) | 425 | 27 | 0 | 23 | 0 | 1 | 11 | 411 |
| Mauritania (MR) | 1747 | 22 | 300 | 88 | 0 | 0 | 105 | 2008 |
| Montserrat (MS) | 35 | 3 | 0 | 4 | 0 | 0 | 0 | 36 |
| Malta (MT) | 263 | 27 | 135 | 70 | 0 | 2 | 156 | 287 |
| Mauritius (MU) | 771 | 115 | 4 | 116 | 0 | 0 | 32 | 744 |
| Maldives (MV) | 65 | 0 | 57 | 34 | 0 | 0 | 24 | 132 |
| Malawi (MW) | 2598 | 52 | 3 | 39 | 0 | 0 | 97 | 2491 |
| Mexico (MX) | 75951 | 14445 | 172 | 16875 | 0 | 8 | 2087 | 76474 |
| Malaysia (MY) | 17945 | 544 | 626 | 740 | 0 | 1 | 490 | 18278 |
| Mozambique (MZ) | 2385 | 98 | 20 | 94 | 0 | 1 | 156 | 2246 |
| Namibia (NA) | 1213 | 93 | 12 | 93 | 0 | 1 | 47 | 1179 |
| New Caledonia (NC) | 418 | 76 | 5 | 63 | 0 | 1 | 13 | 398 |
| Niger (NE) | 20441 | 72 | 15 | 74 | 0 | 0 | 333 | 20125 |
| Norfolk Island (NF) | 6 | 1 | 0 | 1 | 0 | 0 | 1 | 5 |
| Nigeria (NG) | 24818 | 953 | 36 | 927 | 0 | 2 | 761 | 24069 |
| Nicaragua (NI) | 16091 | 436 | 62 | 168 | 0 | 0 | 5748 | 10137 |
| Netherlands (NL) | 12018 | 2173 | 29 | 1966 | 0 | 11 | 287 | 11564 |
| Norway (NO) | 27886 | 714 | 9 | 624 | 0 | 4 | 893 | 26916 |
| Nepal (NP) | 25103 | 19 | 6358 | 84 | 0 | 6 | 1401 | 30131 |
| Nauru (NR) | 40 | 21 | 8 | 14 | 0 | 0 | 7 | 34 |
| Niue (NU) | 102 | 1 | 0 | 1 | 0 | 0 | 2 | 100 |
| New Zealand (NZ) | 3365 | 752 | 0 | 730 | 0 | 5 | 18 | 3330 |
| Oman (OM) | 2984 | 0 | 2172 | 37 | 0 | 0 | 174 | 5019 |
| Panama (PA) | 4626 | 736 | 43 | 801 | 0 | 2 | 166 | 4570 |
| Peru (PE) | 57140 | 2237 | 167 | 2296 | 0 | 4 | 1653 | 55717 |
| French Polynesia (PF) | 860 | 48 | 11 | 45 | 0 | 2 | 58 | 812 |
| Papua New Guinea (PG) | 14676 | 52 | 4 | 53 | 0 | 1 | 127 | 14555 |
| Philippines (PH) | 64627 | 4249 | 33 | 4529 | 0 | 2 | 7713 | 57229 |
| Pakistan (PK) | 31840 | 28 | 13957 | 572 | 0 | 3 | 1329 | 45015 |
| Poland (PL) | 122026 | 4198 | 376 | 3866 | 0 | 9 | 10817 | 111262 |
| Saint Pierre and Miquelon (PM) | 8 | 1 | 1 | 2 | 0 | 0 | 0 | 10 |
| Pitcairn Islands (PN) | 2 | 1 | 0 | 1 | 0 | 0 | 0 | 2 |
| Puerto Rico (PR) | 6254 | 270 | 0 | 227 | 3007 | 1 | 377 | 8842 |
| Palestine (PS) | 0 | 0 | 0 | 448 | 0 | 0 | 1 | 447 |
| Portugal (PT) | 28976 | 1331 | 40 | 1079 | 0 | 7 | 1994 | 26777 |
| Palau (PW) | 60 | 10 | 1 | 29 | 0 | 0 | 5 | 75 |
| Paraguay (PY) | 2692 | 161 | 51 | 171 | 0 | 1 | 159 | 2595 |
| Qatar (QA) | 227 | 0 | 126 | 43 | 0 | 1 | 43 | 354 |
| Réunion (RE) | 389 | 51 | 1 | 28 | 0 | 1 | 8 | 360 |
| Romania (RO) | 19593 | 10524 | 50 | 7149 | 0 | 3 | 424 | 15847 |
| Serbia (RS) | 7514 | 0 | 5716 | 491 | 0 | 2 | 686 | 13037 |
| Russia (RU) | 180662 | 3 | 33093 | 5309 | 0 | 5 | 6740 | 212326 |
| Rwanda (RW) | 941 | 44 | 0 | 51 | 0 | 1 | 37 | 912 |
| Saudi Arabia (SA) | 10711 | 0 | 6926 | 160 | 0 | 4 | 545 | 17256 |
| Solomon Islands (SB) | 534 | 27 | 1 | 23 | 0 | 0 | 4 | 527 |
| Seychelles (SC) | 64 | 23 | 1 | 26 | 0 | 0 | 1 | 67 |
| Sudan (SD) | 13567 | 19 | 3971 | 112 | 0 | 0 | 809 | 16822 |
| Sweden (SE) | 49075 | 1308 | 33 | 1323 | 0 | 5 | 1592 | 47536 |
| Singapore (SG) | 810 | 90 | 5 | 121 | 0 | 2 | 75 | 773 |
| Saint Helena (SH) | 29 | 6 | 1 | 6 | 0 | 0 | 1 | 29 |
| Slovenia (SI) | 7601 | 726 | 8 | 602 | 0 | 1 | 200 | 7286 |
| Svalbard and Jan Mayen (SJ) | 41 | 1 | 3 | 2 | 0 | 1 | 1 | 45 |
| Slovakia (SK) | 9625 | 1485 | 95 | 750 | 0 | 1 | 2294 | 6692 |
| Sierra Leone (SL) | 9167 | 90 | 4 | 88 | 0 | 0 | 562 | 8607 |
| San Marino (SM) | 315 | 24 | 1 | 15 | 0 | 1 | 22 | 286 |
| Senegal (SN) | 9876 | 105 | 68 | 153 | 0 | 1 | 96 | 9897 |
| Somalia (SO) | 7930 | 20 | 293 | 76 | 0 | 0 | 179 | 8100 |
| Suriname (SR) | 501 | 48 | 3 | 35 | 0 | 1 | 39 | 453 |
| South Sudan (SS) | 1625 | 19 | 24 | 23 | 0 | 0 | 72 | 1581 |
| São Tomé and Príncipe (ST) | 433 | 48 | 2 | 50 | 0 | 0 | 16 | 421 |
| El Salvador (SV) | 4963 | 201 | 8 | 102 | 0 | 0 | 538 | 4334 |
| Sint Maarten (SX) | 29 | 5 | 0 | 7 | 0 | 0 | 0 | 31 |
| Syria (SY) | 9494 | 0 | 8476 | 308 | 0 | 0 | 254 | 18024 |
| Eswatini (SZ) | 528 | 17 | 2 | 25 | 0 | 0 | 4 | 534 |
| Turks and Caicos Islands (TC) | 32 | 7 | 0 | 11 | 0 | 0 | 1 | 35 |
| Chad (TD) | 21313 | 9 | 483 | 74 | 0 | 0 | 898 | 20963 |
| French Southern Territories (TF) | 49 | 1 | 17 | 1 | 0 | 0 | 0 | 66 |
| Togo (TG) | 1729 | 32 | 12 | 35 | 0 | 0 | 53 | 1691 |
| Thailand (TH) | 27812 | 777 | 23432 | 1072 | 0 | 2 | 3002 | 48539 |
| Tajikistan (TJ) | 2983 | 0 | 1646 | 103 | 0 | 0 | 155 | 4577 |
| Tokelau (TK) | 6 | 1 | 0 | 3 | 0 | 0 | 0 | 8 |
| Timor-Leste (TL) | 2936 | 40 | 46 | 32 | 0 | 0 | 205 | 2769 |
| Turkmenistan (TM) | 1887 | 114 | 138 | 106 | 0 | 0 | 28 | 1989 |
| Tunisia (TN) | 3636 | 0 | 1320 | 286 | 0 | 1 | 365 | 4878 |
| Tonga (TO) | 292 | 44 | 1 | 47 | 0 | 0 | 4 | 292 |
| Türkiye (TR) | 84316 | 4629 | 109 | 3968 | 0 | 2 | 3104 | 80662 |
| Trinidad and Tobago (TT) | 366 | 34 | 0 | 27 | 0 | 0 | 1 | 358 |
| Tuvalu (TV) | 62 | 2 | 0 | 12 | 0 | 0 | 13 | 59 |
| Taiwan (TW) | 24574 | 0 | 22348 | 89 | 0 | 1 | 4033 | 42979 |
| Tanzania (TZ) | 12866 | 283 | 51 | 320 | 0 | 4 | 853 | 12105 |
| Ukraine (UA) | 40512 | 0 | 33127 | 5488 | 0 | 2 | 5732 | 73397 |
| Uganda (UG) | 62926 | 283 | 1 | 212 | 0 | 1 | 8677 | 54180 |
| United States Minor Outlying Islands (UM) | 11 | 0 | 0 | 0 | 0 | 0 | 0 | 11 |
| United States (US) | 208398 | 21803 | 256 | 21783 | 76430 | 41 | 2879 | 282226 |
| Uruguay (UY) | 1708 | 225 | 1 | 154 | 0 | 1 | 90 | 1549 |
| Uzbekistan (UZ) | 11806 | 123 | 6284 | 221 | 0 | 2 | 951 | 17239 |
| Vatican City (VA) | 6 | 0 | 4 | 1 | 0 | 0 | 3 | 8 |
| Saint Vincent and the Grenadines (VC) | 83 | 16 | 0 | 25 | 0 | 0 | 0 | 92 |
| Venezuela (VE) | 19513 | 418 | 375 | 414 | 0 | 1 | 426 | 19459 |
| British Virgin Islands (VG) | 42 | 2 | 0 | 2 | 0 | 0 | 0 | 42 |
| U.S. Virgin Islands (VI) | 343 | 6 | 0 | 8 | 0 | 0 | 9 | 336 |
| Vietnam (VN) | 24908 | 612 | 2221 | 893 | 0 | 4 | 4607 | 22807 |
| Vanuatu (VU) | 1072 | 11 | 3 | 10 | 0 | 0 | 11 | 1063 |
| Wallis and Futuna (WF) | 56 | 7 | 2 | 8 | 0 | 0 | 1 | 58 |
| Samoa (WS) | 422 | 70 | 1 | 74 | 0 | 0 | 30 | 397 |
| XA (XA) | 1 | 0 | 1 | 0 | 0 | 0 | 0 | 2 |
| XB (XB) | 1 | 0 | 0 | 0 | 0 | 0 | 0 | 1 |
| XC (XC) | 6 | 0 | 4 | 0 | 0 | 0 | 1 | 9 |
| XD (XD) | 1 | 0 | 1 | 0 | 0 | 0 | 0 | 2 |
| XE (XE) | 11 | 0 | 0 | 0 | 0 | 0 | 0 | 11 |
| XG (XG) | 51 | 0 | 47 | 0 | 0 | 0 | 5 | 93 |
| XH (XH) | 48 | 0 | 47 | 0 | 0 | 0 | 2 | 93 |
| XI (XI) | 9 | 0 | 9 | 0 | 0 | 0 | 0 | 18 |
| XJ (XJ) | 4 | 0 | 1 | 0 | 0 | 0 | 0 | 5 |
| Kosovo (XK) | 2244 | 42 | 88 | 76 | 0 | 0 | 38 | 2328 |
| XL (XL) | 1 | 0 | 1 | 0 | 0 | 0 | 0 | 2 |
| XM (XM) | 1 | 0 | 0 | 0 | 0 | 0 | 0 | 1 |
| XN (XN) | 1 | 0 | 1 | 0 | 0 | 0 | 0 | 2 |
| XO (XO) | 3 | 0 | 3 | 0 | 0 | 0 | 0 | 6 |
| XP (XP) | 33 | 0 | 11 | 0 | 0 | 0 | 11 | 33 |
| XQ (XQ) | 7 | 0 | 1 | 0 | 0 | 0 | 0 | 8 |
| XR (XR) | 24 | 0 | 7 | 0 | 0 | 0 | 3 | 28 |
| XS (XS) | 6 | 0 | 0 | 0 | 0 | 0 | 0 | 6 |
| XT (XT) | 3 | 0 | 3 | 0 | 0 | 0 | 2 | 4 |
| XU (XU) | 13 | 0 | 8 | 0 | 0 | 0 | 0 | 21 |
| XW (XW) | 1225 | 0 | 1034 | 0 | 0 | 0 | 80 | 2179 |
| XX (XX) | 5 | 0 | 1 | 0 | 0 | 0 | 0 | 6 |
| XY (XY) | 49 | 0 | 29 | 0 | 0 | 0 | 3 | 75 |
| XZ (XZ) | 7 | 0 | 6 | 0 | 0 | 0 | 2 | 11 |
| Yemen (YE) | 67827 | 0 | 66448 | 316 | 0 | 0 | 17368 | 117223 |
| Mayotte (YT) | 195 | 75 | 0 | 66 | 0 | 1 | 4 | 183 |
| South Africa (ZA) | 12302 | 723 | 17 | 989 | 0 | 8 | 155 | 12438 |
| Zambia (ZM) | 1644 | 81 | 2 | 98 | 0 | 1 | 18 | 1646 |
| Zimbabwe (ZW) | 984 | 65 | 10 | 69 | 0 | 1 | 45 | 954 |

## What is not here

Overture Maps carries the places that OpenStreetMap carries: a country whose villages are not in OpenStreetMap is shorter here than on the ground. Places that no source on this list holds (the smallest hamlets of countries where OpenStreetMap has few) are found by the online place search if you tick it, or by a postal code (`docs/POSTAL_COVERAGE.md`). The host `download.geonames.org`, the USGS site `geonames.usgs.gov`, `geonames.nga.mil`, `download.geofabrik.de`, `overpass-api.de`, `huggingface.co`, `www.wikidata.org`, `dumps.wikimedia.org`, `www2.census.gov`, `zenodo.org` and `data.humdata.org` were refused by the build machine's network, so the complete GeoNames dump (allCountries) and the national gazetteers of other countries could not be read; no country is bundled from less than the sources above.
