"""Write deterministic reference cases from a pinned TZif archive, independently of app code."""
from datetime import datetime, timedelta, timezone
import gzip
from hashlib import sha256
from io import BytesIO
from pathlib import Path
import random
import sys
from zipfile import ZipFile
from zoneinfo import ZoneInfo
from zoneinfo._common import load_data

data = Path(__file__).resolve().parents[1] / "shared" / "clock-data"
wheel = Path(sys.argv[1])
if sha256(wheel.read_bytes()).hexdigest() != "0a10eec6e13ef16b627fabed9a5f2ba61a62b1c67f327305f4e7e412a70b4aec":
    raise ValueError("Expected the tzdata 2026.6 wheel")
epoch = datetime(1970, 1, 1, tzinfo=timezone.utc)
start = 86400
end = int(datetime(2100, 12, 31, tzinfo=timezone.utc).timestamp())
rng = random.Random(310)
rules = {}
with gzip.open(data / "transitions.bin", "rt", encoding="ascii") as stream:
    if stream.readline().split("\t")[0] != "2026f":
        raise ValueError("Wrong rules version")
    for line in stream:
        names, events = line.split("\t")
        changes = {int(e.split(":")[0]) for e in events.split(",")}
        for name in names.split("|"):
            rules[name] = changes

# Include the upstream transition list as well as future transitions from the
# expanded POSIX tails. All expected offsets and folds come from Python ZoneInfo.
samples = {int(datetime(y, m, 15, 12, tzinfo=timezone.utc).timestamp())
           for y in (2026, 2027) for m in (1, 4, 7, 10, 12)}
total = 0
with ZipFile(wheel) as source, Path(sys.argv[2]).open("w", encoding="ascii", newline="\n") as output:
    for row in (data / "cities.tsv").read_text(encoding="utf-8").splitlines()[1:]:
        key, _, _, name, *_ = row.split("\t")
        raw = source.read("tzdata/zoneinfo/" + name)
        zone = ZoneInfo.from_file(BytesIO(raw))
        events = rules[name].union(load_data(BytesIO(raw))[1])
        times = samples.union(rng.randrange(start, end) for _ in range(40))
        times.update(t + d for t in events if start <= t < end for d in (-1, 0, 1))
        for t in sorted(times):
            wall = (epoch + timedelta(seconds=t)).astimezone(zone)
            seconds = int(wall.utcoffset().total_seconds())
            summer = int(wall.dst() > timedelta(0))
            output.write(f"{key}\t{t}\t{seconds}\t{wall.fold}\t{summer}\n")
            total += 1
print(f"Created {total} reference vectors from {len(rules)} time zones.")
