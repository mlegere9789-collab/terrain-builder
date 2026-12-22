# -*- coding: utf-8 -*-
"""Data tables for providers_us.py: the 50 states, the District of Columbia and five territories of the United States.
Every URL below is the address of an official GIS portal or LiDAR / elevation program page as published by its owner; none could be reached from the build machine except where providers_us.py says so
(the build machine's proxy refuses almost every host), so each record keeps an empty `checked` field: 'from documentation'.
Fields: code, English name, French name, crs zones (EPSG, metre zones first), portal name, portal url, agency (for the credit line), LiDAR/elevation program (name, url) or None.
"""

# state plane zones, from the EPSG registry (names 'NAD83 / <State> ...'): metre zones then US-survey-foot zones; single zone states are written once
ZONES = {
 "AL": "26929;26930;", "AK": "26931;26932;26933;26934;26935;26936;26937;26938;26939;26940;3338", "AZ": "26948;26949;26950;2222;2223;2224", "AR": "26951;26952;3433;3434",
 "CA": "26941;26942;26943;26944;26945;26946;3310;2225;2226;2227;2228;2229;2230", "CO": "26953;26954;26955;2231;2232;2233", "CT": "26956;2234", "DE": "26957;2235", "DC": "26985;2248",
 "FL": "26958;26959;26960;3086;2236;2237;2238", "GA": "26966;26967;2239;2240", "HI": "26961;26962;26963;26964;26965;3759", "ID": "26968;26969;26970;8826;2241;2242;2243",
 "IL": "26971;26972;3435;3436", "IN": "26973;26974;2965;2966", "IA": "26975;26976;3417;3418", "KS": "26977;26978;3419;3420", "KY": "3088;26980;2205;3089;2246;2247",
 "LA": "26981;26982;3451;3452", "ME": "26983;26984;26847;26848;3072;3463;3074", "MD": "26985;2248", "MA": "26986;26987;26919;2249;2250", "MI": "26988;26989;26990;3078;2251;2252;2253",
 "MN": "26991;26992;26993;26849;26850;26851", "MS": "26994;26995;3814;2254;2255", "MO": "26996;26997;26998", "MT": "32100;2256", "NE": "32104;26852", "NV": "32107;32108;32109;3421;3422;3423",
 "NH": "32110;3437", "NJ": "32111;3424", "NM": "32112;32113;32114;2257;2258;2259", "NY": "32115;32116;32117;32118;2260;2261;2262;2263", "NC": "32119;2264", "ND": "32120;32121;2265;2266",
 "OH": "32122;32123;3734;3735", "OK": "32124;32125;2267;2268", "OR": "32126;32127;2991;2269;2270;2992", "PA": "32128;32129;2271;2272", "RI": "32130;3438", "SC": "32133;2273",
 "SD": "32134;32135;4457;3455", "TN": "32136;2274", "TX": "32137;32138;32139;32140;32141;3081;2275;2276;2277;2278;2279", "UT": "32142;32143;32144;3560;3566;3567", "VT": "32145;5646",
 "VA": "32146;32147;3968;2283;2284", "WA": "32148;32149;2285;2286", "WV": "32150;32151;26853;26854", "WI": "32152;32153;32154;3070;2287;2288;2289", "WY": "32155;32156;32157;32158;32159;3736;3737;3738;3739",
 "PR": "32161", "VI": "32161", "GU": "", "AS": "", "MP": "",
}

# code: (English name, French name)
NAMES = {
 "AL": ("Alabama", "Alabama"), "AK": ("Alaska", "Alaska"), "AZ": ("Arizona", "Arizona"), "AR": ("Arkansas", "Arkansas"), "CA": ("California", "Californie"), "CO": ("Colorado", "Colorado"),
 "CT": ("Connecticut", "Connecticut"), "DE": ("Delaware", "Delaware"), "DC": ("District of Columbia", "district de Columbia"), "FL": ("Florida", "Floride"), "GA": ("Georgia (US state)", "Géorgie (État américain)"),
 "HI": ("Hawaii", "Hawaï"), "ID": ("Idaho", "Idaho"), "IL": ("Illinois", "Illinois"), "IN": ("Indiana", "Indiana"), "IA": ("Iowa", "Iowa"), "KS": ("Kansas", "Kansas"), "KY": ("Kentucky", "Kentucky"),
 "LA": ("Louisiana", "Louisiane"), "ME": ("Maine", "Maine"), "MD": ("Maryland", "Maryland"), "MA": ("Massachusetts", "Massachusetts"), "MI": ("Michigan", "Michigan"), "MN": ("Minnesota", "Minnesota"),
 "MS": ("Mississippi", "Mississippi"), "MO": ("Missouri", "Missouri"), "MT": ("Montana", "Montana"), "NE": ("Nebraska", "Nebraska"), "NV": ("Nevada", "Nevada"), "NH": ("New Hampshire", "New Hampshire"),
 "NJ": ("New Jersey", "New Jersey"), "NM": ("New Mexico", "Nouveau-Mexique"), "NY": ("New York (state)", "New York (État)"), "NC": ("North Carolina", "Caroline du Nord"), "ND": ("North Dakota", "Dakota du Nord"),
 "OH": ("Ohio", "Ohio"), "OK": ("Oklahoma", "Oklahoma"), "OR": ("Oregon", "Oregon"), "PA": ("Pennsylvania", "Pennsylvanie"), "RI": ("Rhode Island", "Rhode Island"), "SC": ("South Carolina", "Caroline du Sud"),
 "SD": ("South Dakota", "Dakota du Sud"), "TN": ("Tennessee", "Tennessee"), "TX": ("Texas", "Texas"), "UT": ("Utah", "Utah"), "VT": ("Vermont", "Vermont"), "VA": ("Virginia", "Virginie"),
 "WA": ("Washington (state)", "Washington (État)"), "WV": ("West Virginia", "Virginie-Occidentale"), "WI": ("Wisconsin", "Wisconsin"), "WY": ("Wyoming", "Wyoming"),
 "PR": ("Puerto Rico", "Porto Rico"), "VI": ("U.S. Virgin Islands", "Îles Vierges des États-Unis"), "GU": ("Guam", "Guam"), "AS": ("American Samoa", "Samoa américaines"), "MP": ("Northern Mariana Islands", "Îles Mariannes du Nord"),
}

# code: (portal name, portal url, agency for the credit line)
GIS = {
 "AL": ("Alabama Open Data Portal (GeoHub)", "https://data-algeohub.opendata.arcgis.com/", "Alabama Geographic Information Office (AGIO), Alabama Law Enforcement Agency"),
 "AK": ("Alaska Geoportal", "https://gis.data.alaska.gov/", "State of Alaska (Alaska Geoportal)"),
 "AZ": ("AZGeo Data Hub", "https://azgeo-open-data-agic.hub.arcgis.com/", "Arizona Geographic Information Council (AGIC) and Arizona State Land Department"),
 "AR": ("Arkansas GIS Office", "https://gis.arkansas.gov/", "Arkansas GIS Office"),
 "CA": ("California Open Data Portal (geoportal)", "https://gis.data.ca.gov/", "State of California, California Natural Resources Agency and partners"),
 "CO": ("Colorado Geospatial Portal", "https://geodata.colorado.gov/", "State of Colorado, Governor's Office of Information Technology (OIT)"),
 "CT": ("Connecticut Geodata Portal", "https://geodata.ct.gov/", "State of Connecticut (Connecticut Geodata Portal)"),
 "DE": ("Delaware FirstMap", "https://firstmap.delaware.gov/", "State of Delaware, Delaware FirstMap"),
 "DC": ("DC GIS open data", "https://opendata.dc.gov/", "Government of the District of Columbia, Office of the Chief Technology Officer (DC GIS)"),
 "FL": ("Florida Geographic Data Library (FGDL)", "https://www.fgdl.org/", "Florida Geographic Data Library, University of Florida GeoPlan Center"),
 "GA": ("Georgia GIO Data Hub", "https://data-hub.gio.georgia.gov/", "Georgia Geospatial Information Office (GIO)"),
 "HI": ("Hawaii Statewide GIS Program geoportal", "https://geoportal.hawaii.gov/", "State of Hawaii, Office of Planning and Sustainable Development, Statewide GIS Program"),
 "ID": ("INSIDE Idaho", "https://insideidaho.org/", "INSIDE Idaho, University of Idaho and the Idaho Geospatial Office"),
 "IL": ("Illinois Geospatial Data Clearinghouse", "https://clearinghouse.isgs.illinois.edu/", "Illinois State Geological Survey, Illinois Geospatial Data Clearinghouse"),
 "IN": ("IndianaMap", "https://www.indianamap.org/", "Indiana Geographic Information Office, IndianaMap"),
 "IA": ("Iowa Geodata", "https://geodata.iowa.gov/", "State of Iowa (Iowa Geodata)"),
 "KS": ("Kansas Data Access and Support Center (DASC)", "https://www.kansasgis.org/", "Kansas Data Access and Support Center (DASC), Kansas Geological Survey"),
 "KY": ("Kentucky Geoportal", "https://kygeoportal.ky.gov/", "Commonwealth of Kentucky, Commonwealth Office of Technology (Kentucky Geoportal)"),
 "LA": ("Atlas: The Louisiana Statewide GIS", "https://atlas.ga.lsu.edu/", "Atlas: The Louisiana Statewide GIS, LSU Center for GeoInformatics"),
 "ME": ("Maine GeoLibrary (Maine Office of GIS)", "https://www.maine.gov/geolib/", "State of Maine, Maine Office of GIS (MEGIS) and the Maine GeoLibrary"),
 "MD": ("Maryland iMAP", "https://imap.maryland.gov/", "State of Maryland, Department of Information Technology (MD iMAP)"),
 "MA": ("MassGIS data layers (Bureau of Geographic Information)", "https://www.mass.gov/info-details/massgis-data-layers", "MassGIS (Bureau of Geographic Information), Commonwealth of Massachusetts"),
 "MI": ("Michigan GIS Open Data Portal", "https://www.michigan.gov/dtmb/services/gis", "State of Michigan, Department of Technology, Management and Budget (DTMB)"),
 "MN": ("Minnesota Geospatial Commons", "https://gisdata.mn.gov/", "State of Minnesota, Minnesota Geospatial Information Office (MnGeo), Minnesota Geospatial Commons"),
 "MS": ("MARIS (Mississippi Automated Resource Information System)", "https://maris.mississippi.edu/", "Mississippi Automated Resource Information System (MARIS)"),
 "MO": ("Missouri Spatial Data Information Service (MSDIS)", "https://msdis.missouri.edu/", "Missouri Spatial Data Information Service (MSDIS), University of Missouri"),
 "MT": ("Montana State Library Geographic Information", "https://msl.mt.gov/geoinfo/", "Montana State Library, Geographic Information"),
 "NE": ("NebraskaMap", "https://www.nebraskamap.gov/", "State of Nebraska, Office of the CIO and the Nebraska GIS Council (NebraskaMap)"),
 "NV": ("Nevada Bureau of Mines and Geology open data", "https://data-nbmg.opendata.arcgis.com/", "Nevada Bureau of Mines and Geology (NBMG), University of Nevada, Reno"),
 "NH": ("NH GRANIT (Geographically Referenced Analysis and Information Transfer)", "https://www.granit.unh.edu/", "NH GRANIT, University of New Hampshire"),
 "NJ": ("NJ Office of GIS open data (NJGIN)", "https://njogis-newjersey.opendata.arcgis.com/", "State of New Jersey, NJ Office of GIS (NJOGIS)"),
 "NM": ("Resource Geographic Information System (RGIS)", "https://rgis.unm.edu/", "Earth Data Analysis Center, University of New Mexico (RGIS)"),
 "NY": ("New York State GIS Clearinghouse (ITS Geospatial Services)", "https://gis.ny.gov/", "New York State Office of Information Technology Services (ITS), Geospatial Services"),
 "NC": ("NC OneMap", "https://www.nconemap.gov/", "State of North Carolina, NC OneMap and the Center for Geographic Information and Analysis"),
 "ND": ("North Dakota GIS Hub", "https://www.gis.nd.gov/", "State of North Dakota, Information Technology Department (North Dakota GIS Hub)"),
 "OH": ("Ohio Geographically Referenced Information Program (OGRIP) data download", "https://gis1.oit.ohio.gov/geodatadownload/", "State of Ohio, Ohio Geographically Referenced Information Program (OGRIP)"),
 "OK": ("OKMaps (Oklahoma Geographic Information Council)", "https://okmaps.onenet.net/", "Oklahoma Geographic Information Council (OKMaps)"),
 "OR": ("Oregon Spatial Data Library", "https://spatialdata.oregonexplorer.info/", "State of Oregon, Oregon Spatial Data Library (Oregon Explorer)"),
 "PA": ("Pennsylvania Spatial Data Access (PASDA)", "https://www.pasda.psu.edu/", "Commonwealth of Pennsylvania, Pennsylvania Spatial Data Access (PASDA), Penn State"),
 "RI": ("Rhode Island GIS (RIGIS)", "https://www.rigis.org/", "State of Rhode Island, RIGIS (Rhode Island Geographic Information System)"),
 "SC": ("SCDNR GIS data", "https://www.dnr.sc.gov/gis.html", "South Carolina Department of Natural Resources (SCDNR)"),
 "SD": ("South Dakota Geological Survey digital data", "https://www.sdgs.usd.edu/digitaldata/", "South Dakota Geological Survey, University of South Dakota"),
 "TN": ("TNMap (State of Tennessee GIS)", "https://tnmap.tn.gov/", "State of Tennessee (TNMap)"),
 "TX": ("Texas Geographic Information Office data hub (TNRIS)", "https://data.geographic.texas.gov/", "Texas Water Development Board, Texas Natural Resources Information System (TNRIS)"),
 "UT": ("Utah Geospatial Resource Center (UGRC)", "https://gis.utah.gov/", "State of Utah, Utah Geospatial Resource Center (UGRC)"),
 "VT": ("Vermont Open Geodata Portal (VCGI)", "https://geodata.vermont.gov/", "State of Vermont, Vermont Center for Geographic Information (VCGI)"),
 "VA": ("Virginia Geographic Information Network (VGIN)", "https://vgin.vdem.virginia.gov/", "Commonwealth of Virginia, Virginia Geographic Information Network (VGIN)"),
 "WA": ("Washington State Geospatial Open Data Portal", "https://geo.wa.gov/", "State of Washington, Washington Technology Solutions (WaTech), Geospatial Open Data Portal"),
 "WV": ("West Virginia GIS Technical Center", "https://wvgis.wvu.edu/", "West Virginia GIS Technical Center, West Virginia University"),
 "WI": ("Wisconsin State Cartographer's Office", "https://www.sco.wisc.edu/", "Wisconsin State Cartographer's Office, University of Wisconsin-Madison"),
 "WY": ("Wyoming Geographic Information Science Center (WyGISC)", "https://wygisc.uwyo.edu/", "Wyoming Geographic Information Science Center (WyGISC), University of Wyoming"),
 "PR": ("Mapa Interactivo de Puerto Rico (Planning Board)", "https://www.estadisticas.pr.gov/en-us/productos/mapa-interactivo-de-pr", "Government of Puerto Rico, Planning Board (Junta de Planificacion)"),
 "VI": ("Bureau of Information Technology, U.S. Virgin Islands", "https://bit.vi.gov/", "Government of the U.S. Virgin Islands, Bureau of Information Technology (BIT)"),
 "GU": ("GovGuam GIS (Bureau of Statistics and Plans)", "https://bsp.guam.gov/gis/", "Government of Guam, Bureau of Statistics and Plans (BSP)"),
 "AS": ("American Samoa Climate Data Portal (University of Hawaii partner portal)", "https://www.hawaii.edu/climate-data-portal/americansamoaportal/", "University of Hawaii Climate Data Portal, American Samoa partner portal"),
 "MP": ("CNMI Office of Planning and Development, geospatial data", "https://opd.gov.mp/geospatial-data.html", "Commonwealth of the Northern Mariana Islands, Office of Planning and Development"),
}

# code: (program name, url): the state's LiDAR / elevation program page where one exists
LIDAR = {
 "AK": ("Alaska Elevation Portal (DGGS, Statewide Digital Mapping Initiative)", "https://elevation.alaska.gov/"),
 "CT": ("CT ECO elevation and LiDAR (UConn)", "https://cteco.uconn.edu/"),
 "DE": ("Delaware DataMIL (elevation and LiDAR)", "https://datamil.delaware.gov/"),
 "ID": ("Idaho Lidar Consortium", "https://www.idaholidar.org/"),
 "KS": ("Kansas DASC data access (LiDAR and elevation downloads)", "https://data.kansasgis.org/"),
 "KY": ("KyFromAbove (Kentucky aerial imagery and elevation program)", "https://kyfromabove.ky.gov/"),
 "MA": ("MassGIS Data: LiDAR Terrain Data", "https://www.mass.gov/info-details/massgis-data-lidar-terrain-data"),
 "MI": ("State of Michigan maps and geographic data (statewide LiDAR coordinated through MiSAIL)", "https://www.michigan.gov/dtmb/services/maps"),
 "MN": ("Minnesota DNR LiDAR elevation data", "https://www.dnr.state.mn.us/lidar/"),
 "MS": ("MARIS elevation and LiDAR data", "https://maris.mississippi.edu/HTML/DATA/Elevation.html"),
 "NE": ("Nebraska Statewide Elevation Program Workgroup (GIS Council)", "https://nitc.nebraska.gov/gis_council/workgroups/elevation/index.html"),
 "NY": ("NYS ITS GIS Program Office: elevation and LiDAR", "https://gis.ny.gov/elevation"),
 "SC": ("SCDNR South Carolina LiDAR data", "https://www.dnr.sc.gov/GIS/lidar.html"),
 "SD": ("South Dakota Geological Survey LiDAR data", "https://www.sdgs.usd.edu/digitaldata/lidar.aspx"),
 "TX": ("TNRIS StratMap elevation and LiDAR", "https://tnris.org/stratmap/elevation-lidar/"),
}
