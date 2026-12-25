# EXT TV catalog builder - Developed by EXT Ali
# مصدرين: iptv-org و Free-TV. يشيل الروابط المقرصنة والمدفوعة، ويطلع channels.json
from names import NAMES, CATS, COUNTRY, GENRE, SYN, EXTRA, AKA, ORDER, LINKS, MORE, GONE
import json, os, re, sys, time, collections, socket, urllib.request, urllib.parse, ssl, zlib
from concurrent.futures import ThreadPoolExecutor, as_completed
HERE = os.path.dirname(os.path.abspath(__file__)); SKIP_F = os.path.join(HERE, "skip.json"); API = os.path.join(HERE, "api"); os.makedirs(API, exist_ok=True)
CTX = ssl.create_default_context(); CTX.check_hostname = False; CTX.verify_mode = ssl.CERT_NONE
UA = "VLC/3.0.20 LibVLC/3.0.20"
def get(url, n=200000, t=7, ua=None, ref=None):
    h = {"User-Agent": ua or UA}
    if ref: h["Referer"] = ref
    r = urllib.request.urlopen(urllib.request.Request(url, headers=h), timeout=t, context=CTX)
    b = r.read(n)
    if b[:2] == b"\x1f\x8b": b = zlib.decompressobj(31).decompress(b)   # اكو سيرفرات ترسل القائمة مضغوطة حتى لو ما طلبنا (الميادين)
    return b, r.geturl(), (r.headers.get("Content-Type") or "").lower()
def fetch_api():
    def one(n):
        for m in ("https://iptv-org.github.io/api/", "https://cdn.jsdelivr.net/gh/iptv-org/api@gh-pages/", "https://raw.githubusercontent.com/iptv-org/api/gh-pages/"):
            try: b, _, _ = get(m + n + ".json", n=-1, t=50); json.loads(b); open(os.path.join(API, n + ".json"), "wb").write(b); return
            except Exception: pass
    def ft():
        for u in ("https://raw.githubusercontent.com/Free-TV/IPTV/master/playlist.m3u8", "https://cdn.jsdelivr.net/gh/Free-TV/IPTV@master/playlist.m3u8"):
            try: b, _, _ = get(u, n=-1, t=40); assert b"#EXTINF" in b; open(os.path.join(API, "freetv.m3u"), "wb").write(b); return
            except Exception: pass
    with ThreadPoolExecutor(6) as p: f = p.submit(ft); list(p.map(one, ["channels", "streams", "feeds", "blocklist", "logos"])); f.result()
j = lambda n: json.load(open(os.path.join(API, n + ".json"), encoding="utf-8"))
ARAB = "IQ SA AE QA KW BH OM YE EG SY LB JO PS DZ MA TN LY SD MR SO DJ KM".split()
KUR = {"kur", "ckb", "kmr", "sdh"}
# مضيفين يعيدون بث قنوات مدفوعة بدون إذن
BADHOST = re.compile(r"youtube\.com|youtu\.be|twitch\.tv|omxx\.net|ranapkz|freem3u|pishow|ektv\.in|tangotv|smartplaytv|185\.9\.2\.18|85\.237\.89\.159|170\.83\.16\.50|138\.121\.15\.230|klowdtv|antik\.sk|skygo\.mn|iptvperu|ottlive|giatvcdn|telewebion|88\.212\.|31\.148\.|213\.91\.|186\.33\.|190\.93\.|38\.250\.|15\.204\.|23\.237\.|onnethn|godstands|107\.167\.|91\.226\.|team-tv\.co|37\.122\.|alwaysdata\.net|taksimbilisim|githubusercontent|onrender|workers\.dev|tvplayer\.online|radyotv|rtmp\.org|4utv|duckdns|dpdns|rundle\.tv|\.cfd|radyotelekom|protv\.ro|iptvcat")
PAY = re.compile(r"^(bein(?! sports xtra$)|osn|showtime|star (movies|world|action)|sky (sport|cinema)|nick|cartoonito|disney|discovery channel|investigation|national geographic mid|babytv|dazn)", re.I)
SKIP = re.compile(r"^(MTA\d|Peace TV (Bangla|Chinese|Urdu)|Arirang|Mission Asia|LLBN|wedotv|BabyFirst|Turkmenistan|Muslim Network|Tele Tchad|CNA$|News of the World|Zoom News)", re.I)
SPORT = """FIFA+|FIFA+ Women|Red Bull TV|Sportitalia|Sportitalia 24|Sportitalia Motori|Sportitalia Solocalcio|Inter TV|Lazio Style Channel|Radio TV Serie A|Real Madrid TV|Real Madrid TV English|Betis TV|FB TV|TRT Spor|TRT Spor Yildiz|A Spor|HTSpor TV|Sport1|L'Equipe|Teledeporte|Esport3|SuperTennis|Olympic Channel|Eurovision Sport|beIN SPORTS XTRA|CBS Sports Golazo Network|Golazo Network|CBS Sports HQ|NBC Sports NOW|World of Freesports|DAZN Combat|Tennis Channel 2|Glory Kickboxing|PFL MMA|FITE 24/7|XFC TV|MMA TV|MMA-TV.com|Bellator MMA|M4 Sport|Stadium|Unbeaten|Overtime|Rally TV|ACI Sport TV|RACER International|FUEL TV|Trace Sport Stars|Billiard TV|Monster Jam|Pluto TV Snooker 900|Africa 24 Sport|Strongman Champions League|American Ninja Warrior|Persiana Fight|Rai Sport|MadeinBO TV|TR Sport|San Marino RTV Sport|More Than Sports TV|Swerve Combat|talkSPORT|MUTV""".split("|")
NEWS = """BBC News|CNN Headlines|Al Jazeera|DW|France 24|Euronews English|Sky News|CGTN|NHK World-Japan|TRT World|ABC News Live|NBC News NOW|CBS News 24/7|Al Arabiya English|RT|Reuters TV|Bloomberg TV|Bloomberg Television|i24NEWS|LiveNOW from FOX|Yahoo Finance|CNBC UK""".split("|")
FAST = re.compile(r"(amagi\.tv|wurl\.(tv|com)|frequency\.stream|getpublica\.com|jmp2\.uk|sofast\.tv|stingray\.com|trace\.plus|ottera\.tv|transmit\.live|pbskids\.org)$")
WORLD = {"movies", "documentary", "kids", "animation", "science", "cooking", "auto", "series", "comedy", "outdoor", "travel", "music", "classic", "lifestyle"}
ADULT = re.compile(r"adult|erotic|playboy|sex|lgbt|out ?tv|revry|casino|poker|slots|psychic|tarot|dating|cheaters|bikini|swimsuit|shopping|qvc|hsn|gospel|church|jesus|christ|bible|catholic|god |cop(s|ps)|jail", re.I)
FTC = {"Iraq": "IQ", "Saudi Arabia": "SA", "United Arab Emirates": "AE", "Qatar": "QA", "Egypt": "EG", "Lebanon": "LB", "News (AR)": None, "Documentaries (AR)": None}
def freetv():
    try: t = open(os.path.join(API, "freetv.m3u"), encoding="utf-8").read()
    except OSError: return []
    return [(m[2].strip(), FTC[g[1]], (re.search(r'tvg-logo="([^"]*)"', m[1]) or [0, ""])[1], (re.search(r'tvg-id="([^"]*)"', m[1]) or [0, ""])[1], m[3])
            for m in re.finditer(r"#EXTINF:-?\d+(.*),([^,\n]*)\r?\n(http\S+)", t) if (g := re.search(r'group-title="([^"]*)"', m[1])) and g[1] in FTC]
RANK = lambda x: ("Not 24/7" in x["lab"], -min(x["q"], 1080))
def candidates():
    C = {c["id"]: c for c in j("channels")}; blocked = {b["channel"] for b in j("blocklist")}
    lang, fl = collections.defaultdict(set), {}
    for f in j("feeds"):
        lang[f["channel"]] |= set(f["languages"]); fl[(f["channel"], f["id"])] = set(f["languages"])
        if f.get("is_main"): fl[(f["channel"], None)] = set(f["languages"])   # رابط بلا اسم نسخة = النسخة الرئيسية
    out = {}
    for s in j("streams"):
        c = C.get(s.get("channel"))
        if not c or c["is_nsfw"] or c["closed"] or c["id"] in blocked or "xxx" in c["categories"]: continue
        host = urllib.parse.urlparse(s["url"]).hostname or ""
        n = c["name"]
        if not s["url"].startswith("http"): continue
        if BADHOST.search(host) or PAY.search(n) or SKIP.search(n) or c["country"] == "IL" or c["id"] in GONE: continue
        if re.fullmatch(r"[\d.]+", host) and c["country"] not in ARAB: continue   # عناوين أرقام مجهولة
        if c["country"] == "TR" and "wns.live" in host: continue
        L = fl.get((c["id"], s.get("feed"))) or lang[c["id"]]
        cats, kind = c["categories"], None
        if L & KUR: kind = "kur"
        elif "ara" in L: kind = "ara"
        elif c["country"] in ARAB and "sports" in cats: kind = "ara"
        elif n in NEWS and "eng" in L: kind = "news"
        elif n in SPORT and "sports" in cats: kind = "sport"
        elif c["country"] == "TR" and "ara" not in L: kind = "tur"
        elif FAST.search(host) and set(cats) & WORLD and "eng" in L and not ADULT.search(n): kind = "world"
        if not kind: continue
        e = out.setdefault((c["id"], kind), {"id": c["id"] + ("" if kind != "news" else "#en"), "name": n, "alts": c["alt_names"], "country": c["country"], "cats": cats, "kind": kind, "urls": []})
        e["urls"].append({"u": s["url"], "ua": s.get("user_agent"), "ref": s.get("referrer"), "q": int((re.match(r"\d+", s.get("quality") or "") or ["0"])[0]), "lab": s.get("labels") or []})
    # f = نسخ القناة اللي بلغة هذا القسم. الأداة تاخذ منها بس لما تدوّر رابط جديد، حتى الجزيرة العربي ما تنقلب إنكليزي
    mine = {"kur": lambda L: L & KUR, "ara": lambda L: "ara" in L, "news": lambda L: "eng" in L, "world": lambda L: "eng" in L, "tur": lambda L: "ara" not in L}
    for (cid, k), e in out.items():
        fs = [(f, L) for (c, f), L in fl.items() if c == cid and f] if k in mine else []; ok = [f for f, L in fs if mine[k](L)]
        if ok and len(ok) < len(fs): e["f"] = ok
    # Free-TV: روابط إضافية لنفس القنوات + قنوات ناقصة
    key = lambda n: re.sub(r"[^a-z0-9]", "", re.sub(r"\b(al|tv|channel|television|hd)\b", "", n.lower().replace("-", " ")))
    idx = {}
    for (i, k), e in out.items():
        if k in ("ara", "kur"): idx.setdefault(key(e["name"]), e)
    ALIAS = {"Al-Iraqiya": "Al Iraqia", "Al-Sharqiya": "Al Sharqiya", "Al-Sharqiya News": "Al Sharqiya News"}
    bc = {c["name"]: c for c in C.values() if c["country"] in ARAB}
    for n, ctry, logo_, tid, u in freetv():
        n = re.sub(r"\s*[ⓈⒼⓎ]\s*", "", n).strip(); n = ALIAS.get(n, n); host = urllib.parse.urlparse(u).hostname or ""
        if BADHOST.search(host) or PAY.search(n) or "ft." + key(n) in GONE: continue
        e = idx.get(key(n))
        if not e:
            if n not in NAMES: continue
            c = bc.get(n) or bc.get(n.replace("Al-", "Al ")) or {}
            if c.get("id") in GONE or c.get("id") in blocked or c.get("closed") or c.get("is_nsfw"): continue   # انسدت بالمصدر الأصلي وبعدها مكتوبة هنا
            e = out.setdefault((c.get("id") or "ft." + key(n), "ara"), {"id": c.get("id") or "ft." + key(n), "name": n, "alts": c.get("alt_names") or [], "country": ctry or c.get("country") or "AE", "cats": c.get("categories") or [], "kind": "ara", "urls": [], "lg": logo_}); idx[key(n)] = e
        if all(x["u"] != u for x in e["urls"]): e["urls"].append({"u": u, "ua": None, "ref": None, "q": 720, "lab": []})
    # روابط رسمية لگيناها بمواقع القنوات نفسها وما موجودة بالمصادر: تصير الأولى
    for (cid, k), e in out.items():
        e["urls"].sort(key=RANK)
        for u in reversed(MORE.get(cid, [])): e["urls"] = [{"u": u, "ua": None, "ref": None, "q": 1080, "lab": []}] + [x for x in e["urls"] if x["u"] != u]
    return list(out.values())
def codecs(b):
    """يقرأ أنواع الصورة والصوت من جدول PMT حتى نعرف إذا المتصفح يشغلها"""
    p = {}
    for o in range(0, len(b) - 187, 188):
        if b[o] != 0x47: break
        pid = (b[o + 1] & 31) << 8 | b[o + 2]; a = o + 4
        if b[o + 3] & 32: a += 1 + b[a]
        if not b[o + 1] & 64 or a >= o + 180: continue
        if pid == 0: q = a + 1 + b[a]; p["pmt"] = (b[q + 10] & 31) << 8 | b[q + 11]
        elif pid == p.get("pmt"):
            q = a + 1 + b[a]; end = q + 3 + ((b[q + 1] & 15) << 8 | b[q + 2]) - 4; q += 12 + ((b[q + 10] & 15) << 8 | b[q + 11]); r = []
            while q + 4 < min(end, len(b)): r.append(b[q]); q += 5 + ((b[q + 3] & 15) << 8 | b[q + 4])
            return r
    return []
def mark(t):
    """علامة آخر قطعة بالقائمة. إذا ما تغيرت فالمصدر واقف ويعيد نفس آخر ثواني، حتى لو الرابط يفتح"""
    nx = [l.strip() for l in t.splitlines() if l.strip() and l.strip()[0] != "#"]; q = re.search(r"MEDIA-SEQUENCE:\s*(\d+)", t)
    return (int(q.group(1)) if q else 0) + len(nx), nx[-1].split("?")[0].split("/")[-1] if nx else ""
def moves(x):
    """نظرة ثانية بعد دقيقة تقريباً. أي شك = نعتبرها شغالة"""
    u, m, at = x.pop("look", (None, None, 0))
    if not u: return True
    time.sleep(max(0, at - time.time()))
    try: t = get(u, ua=x["ua"], ref=x["ref"])[0].decode("utf-8", "ignore"); return "#EXTINF" not in t or mark(t) != m
    except Exception: return True
def alive(x):
    try: return look(x, x["u"], 0)
    except Exception: return False
def look(x, url, deep):
    b, u, ct = get(url, ua=x["ua"], ref=x["ref"]); t = b.decode("utf-8", "ignore"); nx = [l.strip() for l in t.splitlines() if l.strip() and l.strip()[0] != "#"]
    if "#EXTM3U" not in t[:300] or not nx: return False
    if "#EXTINF" not in t:                                   # الجودات تموت وحدة وحدة: نجرب أقل وحدة، وبعدها أعلى وحدة
        if deep > 1: return False
        for v in dict.fromkeys((nx[-1], nx[0])):
            try:
                if look(x, urllib.parse.urljoin(u, v), deep + 1): return True
            except Exception: pass
        return False
    if "#EXT-X-ENDLIST" in t: return False                   # قائمة «منتهية» = المصدر طفّى وترك آخر تسجيل
    d = [float(m) for m in re.findall(r"#EXTINF:\s*([\d.]+)", t)[-5:]] or [10]; x["look"] = (u, mark(t), time.time() + max(45, min(80, 4 * sum(d) / len(d))))
    b, _, ct = get(urllib.parse.urljoin(u, nx[-2:][0]), n=200000, ua=x["ua"], ref=x["ref"])
    if len(b) < 1000 or "html" in ct: return False
    c = codecs(b) if b[:1] == b"G" else []
    if c and not {0x1b, 0x24, 0x0f, 0x11, 0x81} & set(c) or 0x02 in c or 0x01 in c: x["bad"] = c; return False
    if 0x24 in c or b"hvc1" in b or b"hev1" in b: x["hevc"] = 1
    return True
def check(items):
    socket.setdefaulttimeout(8)
    allu = [(i, x) for i in items for x in i["urls"]]
    with ThreadPoolExecutor(180) as p: res = list(p.map(lambda a: alive(a[1]), allu))
    # بعض السيرفرات ترفض لما ينسأل عن مئة قناة سوية: اللي ما جاوب نسأله مرة ثانية على مهل قبل ما نحكم
    again = [k for k, ok in enumerate(res) if not ok and not allu[k][1].get("bad")]
    with ThreadPoolExecutor(30) as p: back = [k for k, ok in zip(again, p.map(lambda k: alive(allu[k][1]), again)) if ok]
    for k in back: res[k] = True
    print("asked again", len(again), "came back", len(back))
    good = [k for k, ok in enumerate(res) if ok]
    with ThreadPoolExecutor(180) as p: still = [k for k, m in zip(good, p.map(lambda k: moves(allu[k][1]), good)) if not m]
    for k in still: res[k] = False
    print("frozen", len(still), [allu[k][0]["name"] for k in still][:40])
    for i in items: i["all"], i["urls"] = i["urls"], []
    for (i, x), ok in zip(allu, res):
        if ok: i["urls"].append(x)
    for i in items:
        if not i["urls"] and i["kind"] in ("ara", "kur", "sport", "tur") and not any(x.get("bad") for x in i["all"]): i["dead"] = 1; i["urls"] = i["all"]
    for i in items: i["urls"].sort(key=lambda x: (x["u"] not in MORE.get(i["id"], []), *RANK(x)))
    # الروابط اللي رفضها الفحص: التحديث اليومي على GitHub ما يفحص، فما يرجعها للجدول (الأداة تلگاها لحالها إذا رجعت تشتغل)
    had = {x["u"] for i in items for x in i["urls"]}
    with open(SKIP_F, "w", encoding="utf-8") as f: json.dump(sorted({x["u"] for i in items for x in i["all"]} - had), f, ensure_ascii=False, indent=0)
    return [i for i in items if i["urls"]], len(allu)
WG = (("kids", {"kids", "animation"}), ("docs", {"documentary", "science", "travel", "outdoor", "cooking", "auto", "lifestyle"}), ("movies", {"movies", "series", "comedy", "classic"}), ("music", {"music"}))
def genre(i):
    c = CATS.get(i["name"]) if i["kind"] not in ("world", "tur") else None
    c = c or i["cats"]
    if "christian" in c: return "religious", "christian"
    if i["kind"] == "world":
        for g, ks in WG:
            if ks & set(c): return g, None
    for g, ks in (("radio", ["radio"]), ("sports", ["sports"]), ("kids", ["kids", "animation"]), ("news", ["news", "business"]), ("religious", ["religious"]),
                  ("movies", ["movies", "series", "comedy", "classic", "entertainment"]), ("docs", ["documentary", "culture", "education", "cooking", "science", "travel"]), ("music", ["music"])):
        if any(k in c for k in ks): return g, None
    return "general", None
def light(im):
    """شعار بيه كتابة بيضة ولازم خلفية غامقة"""
    a = [p for p in im.convert("RGBA").resize((60, 60)).getdata() if p[3] > 120]; n = max(1, len(a))
    if n > 3400: return 0                                   # صندوق كامل بلا شفافية
    L = [.3 * r + .59 * g + .11 * b for r, g, b, _ in a]; w = sum(x > 225 for x in L) / n; d = sum(x < 70 for x in L) / n
    return int(sum(L) / n > 200 or w > .3 and d < .12)
def logo(cid, urls):
    """شعار شفاف صغير webp، ويرجع (الملف, هل هو فاتح)"""
    from PIL import Image
    import io, hashlib
    d = os.path.join(HERE, "..", "ui", "logos"); os.makedirs(d, exist_ok=True); h = hashlib.md5(cid.encode()).hexdigest()[:10]
    for lt in (0, 1):
        if os.path.exists(os.path.join(d, f"{h}{'l' if lt else ''}.webp")): return h, lt
    for u in urls[:3]:
        try:
            b, _, _ = get(u, n=4_000_000, t=7, ua="Mozilla/5.0 (Windows NT 10.0; Win64; x64)")
            im = Image.open(io.BytesIO(b)).convert("RGBA"); im = im.crop(im.getchannel("A").getbbox() or (0, 0) + im.size)
            lt = light(im)
            im.thumbnail((200, 104), Image.LANCZOS); im.save(os.path.join(d, f"{h}{'l' if lt else ''}.webp"), quality=82, method=6); return h, lt
        except Exception: pass
    return None, 0
def main():
    if "--nofetch" not in sys.argv: fetch_api()
    c = candidates(); n = 0
    if "--noprobe" in sys.argv:
        try: no = set(json.load(open(SKIP_F, encoding="utf-8")))
        except OSError: no = set()
        for i in c: i["urls"] = [x for x in i["urls"] if x["u"] not in no]
        live = [i for i in c if i["urls"]]
    else: live, n = check(c)
    lg = collections.defaultdict(list)
    for l in sorted(j("logos"), key=lambda l: (not l.get("in_use", True), -(l.get("width") or 0))):
        if (l.get("format") or "").upper() != "SVG" and not l["url"].lower().endswith(".svg"): lg[l["channel"]].append(l["url"])
    with ThreadPoolExecutor(80) as p: logos = list(p.map(lambda i: logo(i["id"].split("#")[0], ([i["lg"]] if i.get("lg") else []) + lg[i["id"].split("#")[0]]), live))
    ENG = {"Al Jazeera": "الجزيرة إنكليزي", "DW": "DW إنكليزي", "France 24": "فرانس 24 إنكليزي"}; by = {}
    ar = lambda i: next((re.sub("قناة|الفضائية|[\u200e\u200fـ]", "", a).strip() for a in i["alts"] if re.search("[\u0600-\u06ff]", a)), None)
    for i, (h, lt) in zip(live, logos):
        g, sub = genre(i); e = i["name"]; k = i["kind"]
        name = e if k in ("world", "tur") else ENG.get(e, NAMES.get(e)) if k == "news" else NAMES.get(e) or ar(i)
        r = {"i": i["id"], "n": name or e, "e": e, "a": AKA.get(e, []) + i["alts"][:4], "c": i["country"], "g": g, "s": sub, "k": k, "l": h, "lt": lt, "x": EXTRA.get(e, "") if k != "world" else "",
             "r": (ORDER.index(e) if e in ORDER else 999) + (200 if k == "news" else 0), "u": [[x["u"], x["ua"], x["ref"], x["q"]] for x in i["urls"][:5]]}
        if i.get("dead"): r["d"] = 1
        if i.get("f"): r["f"] = i["f"]
        o = by.get((r["n"], g, k))
        if o:
            o["u"] = (r["u"] + o["u"] if o.get("d") and not r.get("d") else o["u"] + r["u"])[:6]
            if not r.get("d"): o.pop("d", None)
            if o.get("f") and r.get("f"): o["f"] = sorted({*o["f"], *r["f"]})
            else: o.pop("f", None)
        else: by[(r["n"], g, k)] = r
    out = sorted(by.values(), key=lambda c: (c["r"], c["n"]))
    p = os.path.join(HERE, "..", "ui", "channels.json")
    if "--noprobe" in sys.argv:                              # التحديث اليومي على GitHub: يضيف وما يحذف، والأداة هي تفحص عند المستخدم
        old = json.load(open(p, encoding="utf-8")); before = json.dumps(old["channels"], sort_keys=True)
        # قناة انسدت أو انمنعت بالمصدر الأصلي (شكوى حقوق، بث مدفوع مسروق) تنشال من عند الكل
        out_ids = GONE | {b["channel"] for b in j("blocklist")} | {x["id"] for x in j("channels") if x["closed"] or x["is_nsfw"]}; keep = []
        for o in old["channels"]:
            o["u"] = [u for u in o["u"] if u[0].startswith("http") and not BADHOST.search(urllib.parse.urlparse(u[0]).hostname or "")]
            if o["u"] and o["i"].split("#")[0] not in out_ids and not PAY.search(o["e"]): keep.append(o)
        if len(old["channels"]) - len(keep) > 60: print("too many removed, keeping the old file:", len(old["channels"]) - len(keep)); return 1
        old["channels"] = keep; ob = {c["i"]: c for c in keep}; bn = {(c["n"], c["g"], c["k"]): c for c in keep}; now = {x["u"] for i in live for x in i["urls"]}
        for c in out:
            o = ob.get(c["i"]) or bn.get((c["n"], c["g"], c["k"]))
            if o:
                have = {u[0] for u in o["u"]}   # الموجود بالمصادر اليوم أول، بعده الجديد، والقديم آخر شي: حتى رابط ميت ما يسد مكان الجديد
                o["u"] = ([u for u in o["u"] if u[0] in now] + [u for u in c["u"] if u[0] not in have] + [u for u in o["u"] if u[0] not in now])[:8]
                if c["l"] and not o.get("l"): o["l"], o["lt"] = c["l"], c.get("lt")
                o.pop("f", None); c.get("f") and o.update(f=c["f"])
            elif c["k"] in ("ara", "kur") and c["i"].split("#")[0] not in out_ids and not any(x["n"] == c["n"] and x["k"] == c["k"] for x in old["channels"]): c["d"] = 1; old["channels"].append(c)
        if json.dumps(old["channels"], sort_keys=True) == before: print("no change"); return 0
        out = old["channels"]
    if len(out) < 300 or "--noprobe" not in sys.argv and sum(not c.get("d") for c in out) < 500: print("too few channels, keeping the old file:", len(out), sum(not c.get("d") for c in out)); return 1   # النت أو الفحص نفسه خربان
    import datetime
    d = {"v": 1, "date": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%MZ"), "countries": COUNTRY, "links": LINKS, "syn": SYN, "channels": out}
    json.dump(d, open(p + ".tmp", "w", encoding="utf-8"), ensure_ascii=False, separators=(",", ":")); os.replace(p + ".tmp", p)
    print("urls", n, "all", len(out), "live", sum(not c.get("d") for c in out), "logos", sum(bool(c["l"]) for c in out), "KB", os.path.getsize(p) // 1024, dict(collections.Counter(c["k"] for c in out)), dict(collections.Counter(c["g"] for c in out)))
if __name__ == "__main__": sys.exit(main())
