# Postal codes: what is bundled

Terrain Builder understands a postal code in the *Where?* box, in `TerrainLocate`, in `terra place` and in `terra lookup`, offline, for the countries below. The table is made by `tools/postal/build_postal.py` from the GeoNames postal-code data (https://www.geonames.org/postal-codes/, Creative Commons Attribution 4.0; read as the per-country CSV files of the GitHub repository zauberware/postal-codes-json-xml-csv, the SHA-256 of each file is in `tools/postal/SOURCES.txt`). A position is the centre of the places that share the code, good to a few hundred metres to a few kilometres; a code that is not a whole code of the country is the centre of the area it names.

**Precision** says what the table keeps: *every code* is one row per postal code; *the first N of M characters* means the table is too large to bundle whole, so the codes that start with the same N characters share one row (the centre of that area). The United Kingdom and Ireland are the outward part (`SW1A`, `D02`), Canada the first three characters (`M5V`), the Netherlands the four digits: that is what the free GeoNames data holds, and a typed full code is looked up by that part.

| Country | Postal codes (distinct) | Precision | Rows bundled |
|---|---|---|---|
| Andorra (AD) | 7 | every code | 7 |
| Anguilla (AI) | 1 | every code | 1 |
| Albania (AL) | 489 | every code | 489 |
| Armenia (AM) | 772 | every code | 772 |
| Argentina (AR) | 1976 | every code | 1976 |
| American Samoa (AS) | 1 | every code | 1 |
| Austria (AT) | 2501 | every code | 2501 |
| Australia (AU) | 3170 | every code | 3170 |
| Åland Islands (AX) | 37 | every code | 37 |
| Azerbaijan (AZ) | 1186 | every code | 1186 |
| Bangladesh (BD) | 1349 | every code | 1349 |
| Belgium (BE) | 1147 | every code | 1147 |
| Bulgaria (BG) | 4359 | every code | 4359 |
| Bermuda (BM) | 81 | every code | 81 |
| Brazil (BR) | 5525 | every code | 5525 |
| Belarus (BY) | 3123 | every code | 3123 |
| Canada (CA) | 1653 | every code | 1653 |
| Cocos (Keeling) Islands (CC) | 1 | every code | 1 |
| Switzerland (CH) | 3362 | every code | 3362 |
| Chile (CL) | 346 | every code | 346 |
| China (CN) | 2349 | every code | 2349 |
| Colombia (CO) | 3681 | every code | 3681 |
| Costa Rica (CR) | 473 | every code | 473 |
| Christmas Island (CX) | 1 | every code | 1 |
| Cyprus (CY) | 1125 | every code | 1125 |
| Czechia (CZ) | 2694 | every code | 2694 |
| Germany (DE) | 10816 | every code | 10816 |
| Denmark (DK) | 1159 | every code | 1159 |
| Dominican Republic (DO) | 207 | every code | 207 |
| Algeria (DZ) | 3162 | every code | 3162 |
| Ecuador (EC) | 1225 | every code | 1225 |
| Estonia (EE) | 5293 | every code | 5293 |
| Egypt (EG) | 1788 | every code (Overture Maps places: the centre of the places that carry the code) | 1788 |
| Spain (ES) | 11150 | every code | 11150 |
| Finland (FI) | 3576 | every code | 3576 |
| Falkland Islands (FK) | 1 | every code | 1 |
| Micronesia (FM) | 4 | every code | 4 |
| Faroe Islands (FO) | 130 | every code | 130 |
| France (FR) | 20414 | every code | 20414 |
| United Kingdom (GB) | 3002 | every code | 3002 |
| French Guiana (GF) | 77 | every code | 77 |
| Guernsey (GG) | 10 | every code | 10 |
| Gibraltar (GI) | 1 | every code | 1 |
| Greenland (GL) | 33 | every code | 33 |
| Guadeloupe (GP) | 105 | every code | 105 |
| South Georgia and the South Sandwich Islands (GS) | 1 | every code | 1 |
| Guatemala (GT) | 548 | every code | 548 |
| Guam (GU) | 21 | every code | 21 |
| Hong Kong (HK) | 1 | every code | 1 |
| Heard Island and McDonald Islands (HM) | 1 | every code | 1 |
| Honduras (HN) | 37 | every code | 37 |
| Croatia (HR) | 309 | every code | 309 |
| Haiti (HT) | 230 | every code | 230 |
| Hungary (HU) | 3046 | every code | 3046 |
| Indonesia (ID) | 8266 | every code | 8266 |
| Ireland (IE) | 139 | every code | 139 |
| Israel (IL) | 6176 | every code (Overture Maps places: the centre of the places that carry the code) | 6176 |
| Isle of Man (IM) | 9 | every code | 9 |
| India (IN) | 19238 | every code | 19238 |
| British Indian Ocean Territory (IO) | 1 | every code | 1 |
| Iceland (IS) | 195 | every code | 195 |
| Italy (IT) | 4736 | every code | 4736 |
| Jersey (JE) | 4 | every code | 4 |
| Japan (JP) | 142577 | the first 5 of 7 characters | 7361 |
| Kenya (KE) | 877 | every code | 877 |
| South Korea (KR) | 34249 | the first 4 of 5 characters | 3540 |
| Kuwait (KW) | 289 | every code (Overture Maps places: the centre of the places that carry the code) | 289 |
| Liechtenstein (LI) | 13 | every code | 13 |
| Sri Lanka (LK) | 1833 | every code | 1833 |
| Lithuania (LT) | 2023 | every code | 2023 |
| Luxembourg (LU) | 4330 | every code | 4330 |
| Latvia (LV) | 697 | every code | 697 |
| Morocco (MA) | 1325 | every code | 1325 |
| Monaco (MC) | 1 | every code | 1 |
| Moldova (MD) | 1215 | every code | 1215 |
| Marshall Islands (MH) | 2 | every code | 2 |
| North Macedonia (MK) | 220 | every code | 220 |
| Mongolia (MN) | 354 | every code | 354 |
| Macao (MO) | 1 | every code | 1 |
| Northern Mariana Islands (MP) | 3 | every code | 3 |
| Martinique (MQ) | 95 | every code | 95 |
| Malta (MT) | 1019 | every code (Overture Maps places: the centre of the places that carry the code) | 1019 |
| Malawi (MW) | 491 | every code | 491 |
| Mexico (MX) | 32448 | the first 4 of 5 characters | 8120 |
| Malaysia (MY) | 2757 | every code | 2757 |
| New Caledonia (NC) | 50 | every code | 50 |
| Norfolk Island (NF) | 1 | every code | 1 |
| Nigeria (NG) | 1188 | every code (Overture Maps places: the centre of the places that carry the code) | 1188 |
| Netherlands (NL) | 4086 | every code | 4086 |
| Norway (NO) | 5132 | every code | 5132 |
| Nauru (NR) | 1 | every code | 1 |
| Niue (NU) | 1 | every code | 1 |
| New Zealand (NZ) | 1737 | every code | 1737 |
| Panama (PA) | 729 | every code | 729 |
| Peru (PE) | 2669 | every code | 2669 |
| French Polynesia (PF) | 83 | every code | 83 |
| Philippines (PH) | 2190 | every code | 2190 |
| Pakistan (PK) | 2560 | every code | 2560 |
| Poland (PL) | 20299 | every code | 20299 |
| Saint Pierre and Miquelon (PM) | 1 | every code | 1 |
| Pitcairn Islands (PN) | 1 | every code | 1 |
| Puerto Rico (PR) | 177 | every code | 177 |
| Portugal (PT) | 197772 | the first 5 of 7 characters | 3969 |
| Palau (PW) | 1 | every code | 1 |
| Paraguay (PY) | 2887 | every code | 2887 |
| Réunion (RE) | 151 | every code | 151 |
| Romania (RO) | 37914 | the first 5 of 6 characters | 5640 |
| Serbia (RS) | 1149 | every code | 1149 |
| Russia (RU) | 43538 | the first 5 of 6 characters | 8895 |
| Saudi Arabia (SA) | 2864 | every code (Overture Maps places: the centre of the places that carry the code) | 2864 |
| Sweden (SE) | 18887 | every code | 18887 |
| Singapore (SG) | 121135 | the first 5 of 6 characters | 17052 |
| Slovenia (SI) | 556 | every code | 556 |
| Svalbard and Jan Mayen (SJ) | 8 | every code | 8 |
| Slovakia (SK) | 3480 | every code | 3480 |
| San Marino (SM) | 10 | every code | 10 |
| Turks and Caicos Islands (TC) | 1 | every code | 1 |
| Thailand (TH) | 771 | every code | 771 |
| Türkiye (TR) | 2953 | every code | 2953 |
| Ukraine (UA) | 26579 | the first 4 of 5 characters | 3752 |
| United States (US) | 41488 | every code | 41488 |
| Uruguay (UY) | 122 | every code | 122 |
| Vatican City (VA) | 1 | every code | 1 |
| U.S. Virgin Islands (VI) | 16 | every code | 16 |
| Wallis and Futuna (WF) | 3 | every code | 3 |
| Samoa (WS) | 1 | every code | 1 |
| Mayotte (YT) | 11 | every code | 11 |
| South Africa (ZA) | 3266 | every code | 3266 |

## Codes that do not come from GeoNames

The GeoNames data has no usable rows for Egypt (EG), Israel (IL), Kuwait (KW), Malta (MT), Nigeria (NG), Saudi Arabia (SA). Their codes are read from the places of Overture Maps (theme places, release 2026-12-16.0, https://docs.overturemaps.org/; the records carry the licences CDLA-Permissive-2.0 (Meta), Apache-2.0 and CC0-1.0, which `tools/postal/read_overture_postcodes.py` checks record by record): a code is kept when at least three places carry it, its position is the median of their positions (places more than 25 km from it are left out), its place name the most frequent locality of those places, and codes that are one character repeated (`00000`) or all zeros are left out. These codes are therefore as exact as the addresses that the places carry: good to a district, not to a house, and a code that no three places carry is missing. Credit: "Postal codes: GeoNames (CC BY 4.0), Overture Maps Foundation (CDLA-Permissive-2.0, Apache-2.0, CC0-1.0)".

## Countries with no postal data bundled

Neither the GeoNames postal-code data nor the places of Overture Maps give a usable table for these countries (the United Arab Emirates and Qatar have no postal-code system, and the places of the others carry too few codes), so a code typed for them is not understood offline: Afghanistan (AF), Angola (AO), Antarctica (AQ), Antigua and Barbuda (AG), Aruba (AW), Bahamas (BS), Bahrain (BH), Barbados (BB), Belize (BZ), Benin (BJ), Bhutan (BT), Bolivia (BO), Bosnia and Herzegovina (BA), Botswana (BW), Bouvet Island (BV), British Virgin Islands (VG), Brunei (BN), Burkina Faso (BF), Burundi (BI), Cambodia (KH), Cameroon (CM), Cape Verde (CV), Caribbean Netherlands (BQ), Cayman Islands (KY), Central African Republic (CF), Chad (TD), Comoros (KM), Cook Islands (CK), Cuba (CU), Curaçao (CW), Côte d'Ivoire (CI), Democratic Republic of the Congo (CD), Djibouti (DJ), Dominica (DM), El Salvador (SV), Equatorial Guinea (GQ), Eritrea (ER), Eswatini (SZ), Ethiopia (ET), Fiji (FJ), French Southern Territories (TF), Gabon (GA), Gambia (GM), Georgia (GE), Ghana (GH), Greece (GR), Grenada (GD), Guinea (GN), Guinea-Bissau (GW), Guyana (GY), Iran (IR), Iraq (IQ), Jamaica (JM), Jordan (JO), Kazakhstan (KZ), Kiribati (KI), Kosovo (XK), Kyrgyzstan (KG), Laos (LA), Lebanon (LB), Lesotho (LS), Liberia (LR), Libya (LY), Madagascar (MG), Maldives (MV), Mali (ML), Mauritania (MR), Mauritius (MU), Montenegro (ME), Montserrat (MS), Mozambique (MZ), Myanmar (MM), Namibia (NA), Nepal (NP), Nicaragua (NI), Niger (NE), North Korea (KP), Oman (OM), Palestine (PS), Papua New Guinea (PG), Qatar (QA), Republic of the Congo (CG), Rwanda (RW), Saint Barthélemy (BL), Saint Helena (SH), Saint Kitts and Nevis (KN), Saint Lucia (LC), Saint Martin (French part) (MF), Saint Vincent and the Grenadines (VC), Senegal (SN), Seychelles (SC), Sierra Leone (SL), Sint Maarten (SX), Solomon Islands (SB), Somalia (SO), South Sudan (SS), Sudan (SD), Suriname (SR), Syria (SY), São Tomé and Príncipe (ST), Taiwan (TW), Tajikistan (TJ), Tanzania (TZ), Timor-Leste (TL), Togo (TG), Tokelau (TK), Tonga (TO), Trinidad and Tobago (TT), Tunisia (TN), Turkmenistan (TM), Tuvalu (TV), Uganda (UG), United Arab Emirates (AE), United States Minor Outlying Islands (UM), Uzbekistan (UZ), Vanuatu (VU), Venezuela (VE), Vietnam (VN), Western Sahara (EH), Yemen (YE), Zambia (ZM), Zimbabwe (ZW).

Typing the country with the code (`1234 AB nl`, `02139 us`, `us 02139`, `02139, USA`) picks the country; without it a code that several countries use is shown with the countries it fits, to choose from.
