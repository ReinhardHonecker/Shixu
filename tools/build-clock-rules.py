"""Generate the compact public-domain civil-time transition data used by both applications.

Usage: python tools/build-clock-rules.py /path/to/tzdata-2026.6-py2.py3-none-any.whl
Input is a checksum-pinned IANA distribution, not an executable build dependency.
Uses CPython 3.12's TZif reader for exact historical transition instants and ZoneInfo for POSIX tails.
"""
from datetime import datetime, timedelta, timezone
import gzip
import hashlib
import io
from pathlib import Path
import sys
from zipfile import ZipFile
from zoneinfo import ZoneInfo
from zoneinfo._common import load_data

root = Path(__file__).resolve().parents[1] / "shared" / "clock-data"
package = Path(sys.argv[1])
expected = "0a10eec6e13ef16b627fabed9a5f2ba61a62b1c67f327305f4e7e412a70b4aec"
if hashlib.sha256(package.read_bytes()).hexdigest() != expected:
    raise ValueError("Expected the tzdata 2026.6 wheel (IANA 2026f)")
wheel = ZipFile(package)
assert wheel.read("tzdata/zoneinfo/tzdata.zi").startswith(b"# version 2026f\n")
start = int(datetime(1969, 12, 28, tzinfo=timezone.utc).timestamp())
end = int(datetime(2102, 1, 3, tzinfo=timezone.utc).timestamp())
step = 7 * 86400
epoch = datetime(1970, 1, 1, tzinfo=timezone.utc)


def states(name):
    raw = wheel.read("tzdata/zoneinfo/" + name)
    zone = ZoneInfo.from_file(io.BytesIO(raw))
    instants = load_data(io.BytesIO(raw))[1]

    def state(t):
        local = (epoch + timedelta(seconds=t)).astimezone(zone)
        return int(local.utcoffset().total_seconds()), int(local.dst().total_seconds())

    # TZif explicitly lists even very close historical transitions. Only its
    # repeating POSIX tail needs probing, with two changes per calendar year.
    events = [start] + [t for t in instants if start < t < end]
    left = events[-1]
    while left < end - 1:
        right = min(end - 1, left + step)
        if state(left) != state(right):
            lo, hi = left, right
            initial = state(lo)
            while hi > lo + 1:
                middle = (lo + hi) // 2
                if state(middle) == initial:
                    lo = middle
                else:
                    hi = middle
            events.append(hi)
        left = right
    output = []
    previous = None
    for instant in events:
        value = state(instant)
        if value != previous:
            output.append(f"{instant}:{value[0]}:{value[1]}")
            previous = value
    return ",".join(output)


names = {line.split("\t")[3] for line in (root / "cities.tsv").read_text(encoding="utf-8").splitlines()[1:]}
groups = {}
for name in sorted(names):
    groups.setdefault(states(name), []).append(name)
header = f"2026f\t{start}\t{end}\n"
body = "".join("|".join(names) + "\t" + data + "\n" for data, names in groups.items())
# AAPT transparently expands .gz assets and changes their names. Keep the
# compressed bytes under a .bin name so all targets read the identical stream.
target = root / "transitions.bin"
with target.open("wb") as f, gzip.GzipFile(filename="", mode="wb", fileobj=f, mtime=0) as out:
    out.write((header + body).encode("ascii"))
print(len(names), "zones,", len(groups), "distinct histories,", target.stat().st_size, "bytes")
