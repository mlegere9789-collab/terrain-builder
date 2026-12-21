#!/usr/bin/env python3
"""Writes tests/Terra.Tests.Unit/Sun/Data/tz_cities.json: reference clocks for the zone-boundary lookup (QC-8 M2).
Reference: timezonefinder 9.x (MIT; polygons of timezone-boundary-builder 2026f, ODbL) + Python zoneinfo on the tzdata package (2026.6), for
(a) every city of 300,000 inhabitants or more in geonamescache (a fixed order), (b) 600 random land points (seed 20261221).
Each row: [name, latitude, longitude, zone id, UTC offset in seconds on 2026-06-21 12:00 UTC, the same on 2026-12-21 12:00 UTC].
Run: python3 tools/sun/gen_tzgrid_fixture.py   (needs timezonefinder, geonamescache, tzdata)"""
import json, random, datetime, zoneinfo
from timezonefinder import TimezoneFinder
import geonamescache
zoneinfo.reset_tzpath(to=[])  # use the tzdata package, not the system copy
tf = TimezoneFinder()
gc = geonamescache.GeonamesCache()
T1 = datetime.datetime(2026, 6, 21, 12, tzinfo=datetime.timezone.utc)
T2 = datetime.datetime(2026, 12, 21, 12, tzinfo=datetime.timezone.utc)
def offs(z):
    zi = zoneinfo.ZoneInfo(z)
    return int(T1.astimezone(zi).utcoffset().total_seconds()), int(T2.astimezone(zi).utcoffset().total_seconds())
rows = []
cities = sorted((c for c in gc.get_cities().values() if c['population'] >= 300000), key=lambda c: (c['countrycode'], c['name'], c['geonameid']))
for c in cities:
    lat, lon = round(c['latitude'], 4), round(c['longitude'], 4)
    z = tf.timezone_at(lat=lat, lng=lon)
    if z is None:
        continue
    a, b = offs(z)
    rows.append(['city:' + c['name'] + ',' + c['countrycode'], lat, lon, z, a, b])
random.seed(20261221)
pts = []
while len(pts) < 600:
    lat = round(random.uniform(-58, 75), 4)
    lon = round(random.uniform(-180, 180), 4)
    z = tf.timezone_at_land(lat=lat, lng=lon)
    if z is None:
        continue
    a, b = offs(z)
    pts.append(['land', lat, lon, z, a, b])
json.dump({'comment': __doc__.strip().splitlines()[0], 'rows': rows + pts}, open('tests/Terra.Tests.Unit/Sun/Data/tz_cities.json', 'w'), separators=(',', ':'))
print(len(rows), len(pts))
