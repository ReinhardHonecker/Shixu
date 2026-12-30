"""Rebuild the offline city index from Unicode CLDR 48. Optional maintainer tool only.
Run with uv run --with pypinyin==0.55.0 tools/build-city-catalog.py path/to/downloads
The input directory contains windowsZones.xml, timezone.xml, zh.xml and LICENSE.
"""
import hashlib
import sys
from pathlib import Path
from xml.etree import ElementTree as ET

from pypinyin import lazy_pinyin

SRC = Path(sys.argv[1])
OUT = Path(__file__).resolve().parents[1] / "shared" / "clock-data"
HASHES = {
    "zh.xml": "b1ef8bcadcf19fa8914d9ba812a7bcec124c72fecbf4acea02e4c8bd2fe51866",
    "windowsZones.xml": "9cf3db6a31fb382fee21b70be6feba1e82766b0fcd06e6261fb7936a73e537ff",
    "timezone.xml": "54ce7d9f1d385101e24356df7d48ae62cf2acc4421378da60a4007d2488c1aad",
    "LICENSE": "b4c0ae8ef04f7059f96ce5bbe0467f9fe6f6d81bbe13517701dfeb961fb4d0b6",
}
for filename, checksum in HASHES.items():
    if hashlib.sha256((SRC / filename).read_bytes()).hexdigest() != checksum:
        raise ValueError("Unexpected CLDR release or file: " + filename)

zh = ET.parse(SRC / "zh.xml")
cities = {z.get("type"): z.findtext("exemplarCity") for z in zh.findall(".//timeZoneNames/zone")}
regions = {z.get("type"): z.text for z in zh.findall(".//territories/territory") if not z.get("alt")}
zones = {id_: t for t in ET.parse(SRC / "timezone.xml").findall(".//type")
         for id_ in t.get("alias", "").split()}
windows = {id_: (z.get("other"), z.get("territory"))
           for z in ET.parse(SRC / "windowsZones.xml").findall(".//mapZone")
           if z.get("territory") not in ("001", "ZZ") for id_ in z.get("type").split()}

# Additional cities share a rule set, not a city key. Keep the three legacy keys stable.
extra = [
    ("china", "北京", "Beijing PEK BJS 京 北京时间", "Asia/Shanghai"),
    ("cnshenzhen", "深圳", "Shenzhen SZX", "Asia/Shanghai"),
    ("cnguangzhou", "广州", "Guangzhou CAN", "Asia/Shanghai"),
    ("cnchengdu", "成都", "Chengdu CTU", "Asia/Shanghai"),
    ("cnchongqing", "重庆", "Chongqing CKG cq", "Asia/Shanghai"),
    ("cnhangzhou", "杭州", "Hangzhou HGH", "Asia/Shanghai"),
    ("cnxian", "西安", "Xi'an Xian XIY", "Asia/Shanghai"),
    ("cnnanjing", "南京", "Nanjing NKG", "Asia/Shanghai"),
    ("cnwuhan", "武汉", "Wuhan WUH", "Asia/Shanghai"),
    ("cnxiamen", "厦门", "Xiamen XMN xm", "Asia/Shanghai"),
    ("cnsuzhou", "苏州", "Suzhou", "Asia/Shanghai"),
    ("cntianjin", "天津", "Tianjin TSN", "Asia/Shanghai"),
    ("cnqingdao", "青岛", "Qingdao TAO", "Asia/Shanghai"),
    ("cnharbin", "哈尔滨", "Harbin HRB", "Asia/Shanghai"),
    ("cnchangsha", "长沙", "Changsha CSX cs", "Asia/Shanghai"),
    ("cnshenyang", "沈阳", "Shenyang SHE", "Asia/Shanghai"),
    ("cntaiyuan", "太原", "Taiyuan TYN", "Asia/Shanghai"),
    ("cnzhengzhou", "郑州", "Zhengzhou CGO", "Asia/Shanghai"),
    ("cnkunming", "昆明", "Kunming KMG", "Asia/Shanghai"),
    ("cnfuzhou", "福州", "Fuzhou FOC", "Asia/Shanghai"),
    ("cnjinan", "济南", "Jinan TNA", "Asia/Shanghai"),
    ("cnhefei", "合肥", "Hefei HFE", "Asia/Shanghai"),
    ("usdc", "华盛顿", "Washington DC IAD", "America/New_York"),
    ("usboston", "波士顿", "Boston BOS", "America/New_York"),
    ("usphilly", "费城", "Philadelphia PHL", "America/New_York"),
    ("usmiami", "迈阿密", "Miami MIA", "America/New_York"),
    ("usatlanta", "亚特兰大", "Atlanta ATL", "America/New_York"),
    ("ussfo", "旧金山", "San Francisco SFO SF 三藩市 硅谷", "America/Los_Angeles"),
    ("usseattle", "西雅图", "Seattle SEA", "America/Los_Angeles"),
    ("uslasvegas", "拉斯维加斯", "Las Vegas LAS", "America/Los_Angeles"),
    ("ussandiego", "圣迭戈", "San Diego SAN 圣地亚哥", "America/Los_Angeles"),
    ("ussanjose", "圣何塞", "San Jose SJC", "America/Los_Angeles"),
    ("usdallas", "达拉斯", "Dallas DFW", "America/Chicago"),
    ("ushouston", "休斯敦", "Houston IAH 休斯顿", "America/Chicago"),
    ("usaustin", "奥斯汀", "Austin AUS", "America/Chicago"),
    ("caottawa", "渥太华", "Ottawa YOW", "America/Toronto"),
    ("camontreal", "蒙特利尔", "Montreal YUL", "America/Toronto"),
    ("cacalgary", "卡尔加里", "Calgary YYC", "America/Edmonton"),
    ("gbmanchester", "曼彻斯特", "Manchester MAN", "Europe/London"),
    ("gbedinburgh", "爱丁堡", "Edinburgh EDI", "Europe/London"),
    ("defrankfurt", "法兰克福", "Frankfurt FRA", "Europe/Berlin"),
    ("demunich", "慕尼黑", "Munich MUC", "Europe/Berlin"),
    ("fitampere", "坦佩雷", "Tampere TMP", "Europe/Helsinki"),
    ("fiturku", "图尔库", "Turku TKU", "Europe/Helsinki"),
    ("fiespoo", "埃斯波", "Espoo", "Europe/Helsinki"),
    ("finoulu", "奥卢", "Oulu OUL", "Europe/Helsinki"),
    ("ruled", "圣彼得堡", "Saint Petersburg LED", "Europe/Moscow"),
    ("esbcn", "巴塞罗那", "Barcelona BCN", "Europe/Madrid"),
    ("itmil", "米兰", "Milan MXP", "Europe/Rome"),
    ("chgeneva", "日内瓦", "Geneva GVA", "Europe/Zurich"),
    ("jpkyoto", "京都", "Kyoto", "Asia/Tokyo"),
    ("jposaka", "大阪", "Osaka KIX", "Asia/Tokyo"),
    ("inmumbai", "孟买", "Mumbai BOM", "Asia/Calcutta"),
    ("indelhi", "新德里", "Delhi New Delhi DEL", "Asia/Calcutta"),
    ("inblr", "班加罗尔", "Bengaluru Bangalore BLR", "Asia/Calcutta"),
    ("aedhabi", "阿布扎比", "Abu Dhabi AUH", "Asia/Dubai"),
    ("auscanberra", "堪培拉", "Canberra CBR", "Australia/Sydney"),
    ("nzwellington", "惠灵顿", "Wellington WLG", "Pacific/Auckland"),
    ("zajnbcape", "开普敦", "Cape Town CPT", "Africa/Johannesburg"),
    ("brriodej", "里约热内卢", "Rio de Janeiro GIG", "America/Sao_Paulo"),
]
hints = {
    "America/Los_Angeles": "美西 美国西部 LA LAX PST PDT 太平洋时间 California 加州",
    "America/New_York": "美国东部 美东 NYC JFK EST EDT 纽约市",
    "America/Chicago": "美中 芝加哥 ORD", "Europe/London": "英伦 LHR GMT BST UK",
    "America/Phoenix": "凤凰城 PHX", "Pacific/Honolulu": "夏威夷 火奴鲁鲁 HNL",
    "Australia/Lord_Howe": "豪勋爵岛 豪勋爵 Lord Howe",
    "Australia/Sydney": "雪梨 SYD", "Europe/Helsinki": "HEL EET EEST 芬兰时间",
    "Asia/Tokyo": "TYO NRT HND JST", "Asia/Seoul": "首尔 汉城 ICN",
    "Asia/Singapore": "SG SIN 新加坡时间", "Asia/Hong_Kong": "香港 HK HKG",
    "Asia/Taipei": "台北 Taipei TPE", "Pacific/Kiritimati": "圣诞岛 基里蒂马蒂岛",
    "Asia/Shanghai": "上海 PVG SHA 中国大陆 CST", "Asia/Katmandu": "尼泊尔 KTM",
}
shorts = {"布宜诺斯艾利斯": "布宜诺斯", "约翰内斯堡": "约堡", "里约热内卢": "里约",
    "基里地马地岛": "基里地马", "克拉斯诺亚尔斯克": "克拉斯诺", "洛杉矶": "洛杉矶",
          "印第安纳波利斯": "印第安纳"}
def row(key, city, src, extra_terms="", primary=True):
    win, territory = windows[src]
    entry = zones[src]
    region = {"HK": "中国", "MO": "中国", "TW": "中国台湾"}.get(territory, regions[territory])
    if key == "western":
        region = "美西"
    iana = entry.get("iana", src)
    aliases = entry.get("alias").split()
    names = [x.replace("_", " ").rsplit("/", 1)[-1] for x in aliases] if primary else []
    if primary:
        names.extend([entry.get("description", ""), hints.get(src, ""), entry.get("name")])
    names.extend([territory, regions[territory], extra_terms])
    pinyin = lazy_pinyin(city)
    if city == "加德满都":
        pinyin[-1] = "du"
    names.extend(["".join(pinyin), "".join(part[0] for part in pinyin if part)])
    short = shorts.get(city, city.rsplit("州", 1)[-1] if "州" in city and len(city)>6 else city)
    if len(short)>5:
        short=short[:4]+"…"
    if src == "America/Vancouver":
        win = "British Columbia Standard Time"
    return [key, city, region, iana, win, short, " ".join(" ".join(names).split()), src]

all_rows=[row(key, city, zone, terms, False) for key, city, terms, zone in extra]
for src in windows:
    key={"Europe/Helsinki":"finland","America/Los_Angeles":"western"}.get(src,zones[src].get("name"))
    all_rows.append(row(key, cities[src], src))
all_rows.append(["utc","UTC","协调世界时","Etc/UTC","UTC","UTC","格林尼治 GMT Universal Zulu","UTC"])
featured = "北京 赫尔辛基 洛杉矶 纽约 伦敦 东京 新加坡 上海 香港 巴黎 悉尼 迪拜 首尔 台北 多伦多 旧金山 柏林 深圳 新德里 加德满都 奥克兰 UTC".split()
all_rows.sort(key=lambda r:(featured.index(r[1]) if r[1] in featured else len(featured),r[3],r[0]))
assert len(all_rows)==len({r[0] for r in all_rows})
assert all(len(row)==8 and all(f and not any(c in f for c in '\n\r\t|') for f in row) for row in all_rows)
OUT.mkdir(parents=True, exist_ok=True)
with (OUT/'cities.tsv').open("w", encoding="utf-8",newline="\n") as file:
    file.write("# key\tcity\tregion\tiana\twindows\tcompact\tsearch\tcompatIana\n")
    for fields in all_rows:
        file.write("\t".join(fields)+"\n")
(OUT/'LICENSE-UNICODE.txt').write_bytes((SRC/'LICENSE').read_bytes())
print(f"{len(all_rows)} offline city entries, {len(windows)} geographic time zones")
