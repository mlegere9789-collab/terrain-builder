#!/usr/bin/env python3
"""Reference offsets from Python's zoneinfo (reading the same IANA release as the bundle) for tests/Terra.Tests.Unit/Sun/Data/tz_reference.json.
Usage: python3 gen_tz_fixtures.py <tzdata/zoneinfo dir> <out.json>"""
import datetime, json, random, sys, os
from zoneinfo import ZoneInfo, reset_tzpath
reset_tzpath([sys.argv[1]])
rnd = random.Random(20261220)
names = []
for dp, dn, fn in os.walk(sys.argv[1]):
    dn[:] = [d for d in dn if d not in ("posix", "right")]
    for f in fn:
        p = os.path.join(dp, f)
        if f.endswith((".tab", ".zi")) or f in ("leapseconds", "SECURITY", "+VERSION", "posixrules", "Factory") or open(p, "rb").read(4) != b"TZif":
            continue
        names.append(os.path.relpath(p, sys.argv[1]).replace(os.sep, "/"))
names.sort()
fixed = [1005000000, 1768435200, 1784073600, 2000000000, 2200000000, 4102444800, 4118000000, 0, -1000000000, 1230768000, 1262304000, 1700000000]
offs = []
for n in names:
    z = ZoneInfo(n)
    for t in fixed:
        d = datetime.datetime.fromtimestamp(t, datetime.timezone.utc).astimezone(z)
        offs.append([n, t, int(d.utcoffset().total_seconds()), bool(d.dst()), d.tzname()])
big = rnd.sample(names, 90)
for n in big:
    z = ZoneInfo(n)
    for _ in range(40):
        t = rnd.randint(-2208988800, 4294967296)
        d = datetime.datetime.fromtimestamp(t, datetime.timezone.utc).astimezone(z)
        offs.append([n, t, int(d.utcoffset().total_seconds()), bool(d.dst()), d.tzname()])
loc = []
for n in ["Europe/Zurich", "America/Santiago", "America/Chicago", "Pacific/Auckland", "Australia/Lord_Howe", "Europe/Dublin", "Asia/Tokyo", "Africa/Nairobi", "America/Sao_Paulo", "Pacific/Chatham", "Asia/Tehran", "Africa/Casablanca"]:
    z = ZoneInfo(n)
    for _ in range(80):
        y = rnd.choice([2019, 2024, 2026, 2027, 2040])
        l = datetime.datetime(y, rnd.randint(1, 12), rnd.randint(1, 28), rnd.randint(0, 23), rnd.choice([0, 15, 30, 45]))
        a = l.replace(tzinfo=z, fold=0)
        b = l.replace(tzinfo=z, fold=1)
        ua = (a.astimezone(datetime.timezone.utc) - datetime.datetime(1970, 1, 1, tzinfo=datetime.timezone.utc)).total_seconds()
        ub = (b.astimezone(datetime.timezone.utc) - datetime.datetime(1970, 1, 1, tzinfo=datetime.timezone.utc)).total_seconds()
        # round trip tells whether the time exists
        back = a.astimezone(datetime.timezone.utc).astimezone(z).replace(tzinfo=None)
        exists = back == l
        loc.append([n, l.strftime("%Y-%m-%dT%H:%M:%S"), int(ua), int(ub), exists, ua != ub])
json.dump(dict(version=open(os.path.join(sys.argv[1], "tzdata.zi")).readline().strip(), offsets=offs, local=loc), open(sys.argv[2], "w"), separators=(",", ":"))
print(len(offs), len(loc))
