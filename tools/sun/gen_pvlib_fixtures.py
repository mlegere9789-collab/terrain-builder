#!/usr/bin/env python3
"""Generates the reference fixtures tests/Terra.Tests.Unit/Sun/Data/spa_pvlib.json with pvlib's NREL SPA (pvlib/spa.py, BSD-3).
The C# SPA in Terra.Sun must reproduce solar_position to 1e-8 degrees.  Usage: python3 gen_pvlib_fixtures.py <pvlib dir containing spa.py> <out.json>
Fixed seed: the file is reproducible byte for byte for a given pvlib version (recorded in the file)."""
import importlib.util, json, random, sys, math
import numpy as np
spec = importlib.util.spec_from_file_location("spa", sys.argv[1] + "/spa.py")
spa = importlib.util.module_from_spec(spec); spec.loader.exec_module(spa)
import datetime
rnd = random.Random(20261220)
def unix(y, mo, d, h, mi, s):
    return (datetime.datetime(y, mo, d, h, mi, s, tzinfo=datetime.timezone.utc) - datetime.datetime(1970,1,1,tzinfo=datetime.timezone.utc)).total_seconds()

places = [(0,0),(90,0),(-90,0),(89.9,10),(-89.9,170),(66.5,25.7),(-66.5,-70),(78.2,15.6),(69.6,19),(-54.8,-68.3),(1.3,103.8),(-1.3,36.8),
          (47.0,7.4),(-33.0,-71.6),(35.0,135.8),(30.3,-97.7),(52.1,5.1),(-77.8,166.7),(64.1,-21.9),(21.3,-157.9),(-17.7,-149.4),(51.5,-0.1),
          (0.1,179.9),(-0.1,-179.9),(45.0,180.0),(-45.0,-180.0)]
cases = []
for i in range(520):
    lat, lon = (places[i % len(places)] if i % 3 == 0 else (rnd.uniform(-90, 90), rnd.uniform(-180, 180)))
    year = rnd.choice([1850,1900,1950,1990,2000,2010,2020,2024,2025,2026,2027,2030,2050,2100,2500,3000,1600,1000,500,0,-1000,4000,5000])
    mo = rnd.randint(1,12); d = rnd.randint(1,28)
    h = rnd.randint(0,23); mi = rnd.randint(0,59); s = rnd.randint(0,59)
    try:
        t = unix(year, mo, d, h, mi, s) if year >= 1 else None
    except Exception:
        t = None
    if t is None: continue
    elev = rnd.choice([0, 0, 5, 30, 150, 600, 1400, 3500, 8000])
    pres = rnd.choice([1013.25, 1013.25, 900.0, 840.0, 700.0, 1100.0, 0.0])
    temp = rnd.choice([12.0, 12.0, -30.0, 0.0, 25.0, 45.0])
    dt = rnd.choice([67.0, 69.2, 0.0, 32.184, 100.0])
    refr = rnd.choice([0.5667, 0.5667, 0.0, 0.6])
    out = spa.solar_position_numpy(np.array([t]), lat, lon, elev, pres, temp, dt, refr, 1)
    theta, theta0, e, e0, phi, eot = [float(np.ravel(x)[0]) for x in out]
    R = float(np.ravel(spa.solar_position_numpy(np.array([t]), lat, lon, elev, pres, temp, dt, refr, 1, esd=True)[0])[0])
    cases.append(dict(unix=t, lat=lat, lon=lon, elev=elev, pressureHPa=pres, tempC=temp, deltaT=dt, refract=refr,
                      zenith=theta, zenithGeometric=theta0, elevation=e, elevationGeometric=e0, azimuth=phi, eot=eot, distanceAu=R))
rise = []
for (lat, lon) in [(47.0,7.4),(-33.0,-71.6),(35.0,135.8),(30.3,-97.7),(52.1,5.1),(-1.3,36.8),(1.3,103.8),(45.0,-122.0),(-37.8,145.0),(60.0,10.0),(-55.0,-68.0),(10.0,-179.0),(10.0,179.0)]:
    for (y, mo, d) in [(2024,3,20),(2024,6,21),(2024,9,22),(2024,12,21),(2026,1,15),(2026,7,4),(2030,5,5),(2000,2,29)]:
        day = unix(y, mo, d, 0, 0, 0)
        dt = float(spa.calculate_deltat(y, mo))
        tr, sr, ss = spa.transit_sunrise_sunset(np.array([day]), lat, lon, dt, 1)
        rise.append(dict(unixDay=day, lat=lat, lon=lon, deltaT=dt, transit=float(tr[0]), sunrise=float(sr[0]), sunset=float(ss[0])))
dts = []
for y in list(range(-1999, 3001, 37)) + [1999, 2000, 2004, 2005, 2010, 2024, 2026, 2049, 2050, 2051, 2149, 2150, 2151]:
    for mo in (1, 6, 12):
        dts.append(dict(year=y, month=mo, deltaT=float(spa.calculate_deltat(y, mo))))
json.dump(dict(source="pvlib 0.16.2 spa.py (BSD-3), see docs/SUN_VERIFICATION.md", cases=cases, sunrise=rise, deltat=dts), open(sys.argv[2], "w"), indent=0, allow_nan=False)
print(len(cases), len(rise), len(dts))
