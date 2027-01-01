"""Makes "Darwin Trading Book.html" from the chapters, the notes and the real code.
Run it again after the system changes:  python make_book.py
chapters/*.html = how each module works.  notes/*.txt = what each piece of code does.  The code itself is read from the project."""
import base64, html, json, re, subprocess, sys, zipfile
from datetime import date
from pathlib import Path

import parse_braces

HERE = Path(__file__).resolve().parent
DESK = HERE.parent
MOBILE = Path(r"C:\Users\alnae\Downloads\DarwinTradingMobile")

# in reading order: (key, title, group). A chapter without a file in chapters/ is listed as "not written yet".
CHAPTERS = [
    ("start", "How to use this book", "Start here"), ("reading-code", "How to read the code", "Start here"),
    ("messages", "Messages and what to do", "Start here"),
    ("login", "Login, connection and passwords", "Opening the system"), ("home", "Main window and Dashboard", "Opening the system"),
    ("users", "Users", "File Maintenance"), ("suppliers", "Suppliers", "File Maintenance"), ("products", "Products", "File Maintenance"),
    ("customers", "Customer Accounts", "File Maintenance"), ("discounts", "Discounts", "File Maintenance"), ("payment-methods", "Payment Methods", "File Maintenance"),
    ("pos", "POS", "Transactions"), ("delivery", "Delivery Management", "Transactions"),
    ("inventory", "Inventory", "Reports"), ("inventory-report", "Inventory Report", "Reports"), ("delivery-report", "Delivery Report", "Reports"),
    ("sales-report", "Sales Report", "Reports"), ("promotions-report", "Promotions Report", "Reports"), ("loss-report", "Loss Report", "Reports"),
    ("user-monitoring", "User Monitoring", "Reports"),
    ("vat", "VAT", "Settings"), ("stock-threshold", "Stock Threshold", "Settings"), ("database-settings", "Database Settings", "Settings"),
    ("permissions", "Permission Maintenance", "Settings"), ("text-size", "Text Size", "Settings"), ("shortcut-keys", "Shortcut Keys", "Settings"),
    ("helper-tips", "Helper Tips", "Settings"),
    ("devices", "Devices", "Utilities"), ("audit-trail", "Audit Trail", "Utilities"),
    ("phone-app", "Phone app", "Phone app and server"), ("mobile-server", "Mobile server", "Phone app and server"),
    ("shared-code", "Shared code: input boxes, look and database", "Behind the screens"), ("database", "Database tables", "Behind the screens"),
]

MOD = r"(?:Public|Private|Friend|Protected|Shared|Overrides|Overridable|ReadOnly|WriteOnly|Async|MustOverride|Shadows|Default|Partial|NotInheritable|MustInherit|Iterator|Custom|Declare|Auto|NotOverridable|Overloads)"
MEMBER = re.compile(rf"^(\s*)((?:{MOD}\s+)*)(Sub|Function|Property|Enum|Class|Module|Structure|Interface|Event)\s+(\w+)")


def parse_vb(text):
    """Splits a VB file into pieces: every Sub, Function, Property and Enum is its own piece; the lines between stay together."""
    lines = text.split("\n")
    segs, buf, owners, i = [], [], [], 0

    def flush(upto):
        if buf and any(l.strip() for l in lines[buf[0]:upto]):
            segs.append({"t": "d", "line": buf[0] + 1, "code": "\n".join(lines[buf[0]:upto])})
        buf.clear()

    while i < len(lines):
        m = MEMBER.match(lines[i])
        if not m:
            e = re.match(r"^(\s*)End (Class|Module|Structure|Interface)\b", lines[i])
            if e and owners:
                owners.pop()
            if not buf:
                buf.append(i)
            i += 1
            continue
        indent, mods, kind, name = m.groups()
        if kind in ("Class", "Module", "Structure", "Interface"):
            owners.append(name)
            if not buf:
                buf.append(i)
            i += 1
            continue
        end = i
        sig = i
        while sig < len(lines) - 1 and re.search(r"(,|\(|&|\s_)\s*$", lines[sig].split("  '")[0]):
            sig += 1
        block = kind in ("Sub", "Function", "Enum")
        if "MustOverride" in mods or "Declare" in mods or kind == "Event":
            block = False
        if kind == "Property":
            nxt = next((l.strip() for l in lines[sig + 1:] if l.strip()), "")
            block = bool(re.match(r"^(?:\w+ )?(Get|Set)\b", nxt))
        if block:
            stop = f"{indent}End {kind}"
            end = next((j for j in range(sig + 1, len(lines)) if lines[j].startswith(stop)), None)
            if end is None:
                raise SystemExit(f"no end for {kind} {name} at line {i + 1}")
        else:
            end = sig
            if kind in ("Property", "Event") or "Declare" in mods or "MustOverride" in mods:  # one-line pieces stay with the lines around them
                if not buf:
                    buf.append(i)
                i = end + 1
                continue
        start = i
        while start > 0 and re.match(r"^\s*('|<)", lines[start - 1]) and (not buf or start - 1 >= buf[0]):
            start -= 1
        if buf:
            flush(start)
        doc = " ".join(re.sub(r"^\s*'''\s?", "", l) for l in lines[start:i] if l.strip().startswith("'''"))
        doc = re.sub(r"<paramref name=\"(\w+)\"\s*/>", r"\1", doc)
        doc = re.sub(r"\s+", " ", html.unescape(re.sub(r"</?\w+[^>]*>", "", doc))).strip()
        segs.append({"t": "m", "kind": kind, "name": name, "cls": owners[-1] if owners else "", "line": start + 1,
                     "code": "\n".join(lines[start:end + 1]), "doc": doc})
        i = end + 1
    flush(len(lines))
    return segs


def read_notes():
    """notes/*.txt:  '## path' starts a file (the text under it says what the file is for); '### Class.Member' starts a piece
    ('Class.Member#2' is the second one with that name)."""
    notes = {}
    for f in sorted((HERE / "notes").glob("[!_]*.txt")):
        path = key = None
        for line in f.read_text("utf-8").split("\n"):
            if line.startswith("### "):
                key = line[4:].strip()
                if key in notes[path]:
                    raise SystemExit(f"{f.name}: {key} is explained twice")
                notes[path][key] = ""
            elif line.startswith("## "):
                path, key = line[3:].strip(), ""
                notes[path] = {"": ""}
            elif path:
                notes[path][key] += line + "\n"
    return notes


def common_notes(name):
    """notes/_common.txt and notes/_common_mobile.txt: small helpers that are the same on many screens ('### Name');
    used when a file has no note of its own for them."""
    out, key = {}, None
    for line in (HERE / "notes" / name).read_text("utf-8").split("\n"):
        if line.startswith("### "):
            key = line[4:].strip()
            out[key] = ""
        elif key:
            out[key] += line + "\n"
    return {k: v.strip() for k, v in out.items()}


def explain(p, segs, notes, common, used):
    """Puts the notes at the pieces of one file and gives back what the file is for."""
    if p not in notes:
        return ""
    used.add(p)
    seen = {}
    for s in segs:
        if s["t"] == "m":
            key = f"{s['cls']}.{s['name']}"
            seen[key] = seen.get(key, 0) + 1
            own = notes[p].pop(key if seen[key] == 1 else f"{key}#{seen[key]}", "").strip()
            s["note"] = own or common.get("(made)" if s["cls"] == s["name"] else s["name"], "")
            if not s["note"]:
                print(f"  NOT EXPLAINED: {p}  {key}#{seen[key]}")
    for left in [k for k in notes[p] if k]:
        raise SystemExit(f"notes explain {left}, but {p} has no such piece")
    return notes[p][""].strip()


# ---- the book for Admins and cashiers: no code, nothing about the database, and only the screens they may open
OWNER_ONLY = {"reading-code", "mobile-server", "shared-code", "database"}
EVERYONE = {"start", "messages", "login", "home"}
SCREEN = {"phone-app": "mobile_app"}  # other chapters have the same name as their screen in Modules/ModuleCatalog.vb
KEEP = {("pos", "How the total is worked out"), ("inventory", "What a new price changes")}  # the only useful parts of "Behind the screen"
TECHNICAL = re.compile(r"<code>|#file/|\bSQL\b|\bhash\b|in the code|foreign key", re.I)


def user_chapter(key, body):
    if key == "start":
        body = (HERE / "chapters" / "start-user.html").read_text("utf-8")
    body = body.split("<h2>The code</h2>")[0]
    out = []
    for sec in re.split(r"(?=<h2>)", body):
        name = re.match(r"<h2>(.*?)</h2>", sec)
        if name and name[1] in ("Behind the screen", "Questions and answers"):
            parts = re.split(r"(?=<h3>)", sec)
            title = lambda p: re.match(r"<h3>(.*?)</h3>", p)[1]
            if name[1] == "Behind the screen":
                keep = [p for p in parts[1:] if (key, title(p)) in KEEP]
                sec = "<h2>Good to know</h2>\n" + "".join(keep) if keep else ""
            else:
                sec = parts[0] + "".join(p for p in parts[1:] if not TECHNICAL.search(p))
        out.append(sec)
    body = "".join(out)
    body = re.sub(r"<code>(.*?)</code>", r"<b>\1</b>", body)
    if re.search(r"data-file|#file/|#library|<code|\.vb\b|\bSQL\b", body):
        raise SystemExit(f"{key}: there is still something about the code in the book for Admins and cashiers")
    return body


def script_safe(text):
    return text.replace("</", "<\\/").replace("<!--", "<\\!--")


def pack(page, template, chapters, made):
    """book.zip goes inside DTSIMS2.exe (see Modules/BookReader.vb)."""
    screens = set(re.findall(r'New ModuleInfo\("(\w+)"', (DESK / "Modules" / "ModuleCatalog.vb").read_text("utf-8-sig"))) | {"mobile_app"}
    parts, order, seen = {"full.html": page}, [], set()
    for c in chapters:
        if c["k"] in OWNER_ONLY:
            continue
        screen = "*" if c["k"] in EVERYONE else SCREEN.get(c["k"], c["k"].replace("-", "_"))
        if screen != "*" and screen not in screens:
            raise SystemExit(f"{c['k']}: the system has no screen {screen}")
        seen.add(screen)
        order.append(f"{c['k']}|{screen}")
        parts[f"user/{c['k']}.json"] = script_safe(json.dumps({**c, "h": user_chapter(c["k"], c["h"])}, ensure_ascii=False, separators=(",", ":")))
    if screens - seen:
        raise SystemExit(f"screens without a chapter: {screens - seen}")
    start, end = template.split("/*DATA*/")
    parts["user_chapters.txt"] = "\n".join(order)
    parts["user_start.txt"] = start + '{"made":' + json.dumps(made) + ',"chapters":['
    parts["user_end.txt"] = '],"files":[]}' + end
    with zipfile.ZipFile(HERE / "book.zip", "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for name, text in parts.items():  # a fixed date, so the same book gives the same file
            z.writestr(zipfile.ZipInfo(name, (2027, 1, 1, 0, 0, 0)), text.encode("utf-8"), zipfile.ZIP_DEFLATED)


def squeeze(t):
    return re.sub(r"[^a-z0-9]+", " ", t.lower()).strip()


def check_messages(chapters, files):
    """Every message in a 'msgs' table must really be in the code. '...' stands for a part that changes; ' / ' separates two messages."""
    texts = []
    for f in files:
        code = "\n".join(s["code"] for s in f["s"]).replace('""', "'")
        code = re.sub(r'"\s*&\s*_?\s*(?:(?:Environment\.NewLine|vbCrLf|vbLf)\s*&\s*_?\s*)+\$?"', " ", code)
        code = re.sub(r'"\s*[&+]?\s*_?\s*\n\s*(?:[&+]\s*)?\$?"', "", code)
        texts += [squeeze(x) for x in re.findall(r'"([^"\n]*)"', code)] + [squeeze(x) for x in re.findall(r"'([^'\n]{6,})'", code)]
    pool = "|".join(t for t in texts if t)
    for c in chapters:
        for table in re.findall(r'<table class="msgs">(.*?)</table>', c["h"], re.S):
            for cell in re.findall(r"<tr><td>(.*?)</td>", table, re.S):
                for msg in html.unescape(re.sub(r"<[^>]+>", "", cell)).split(" / "):
                    for part in msg.split("..."):
                        words = squeeze(part).split()
                        # the first words may be a box's name, filled in by the code: "Product name" + " is required."
                        if words and not any(" ".join(words[i:]) in pool for i in range(0, min(8, max(1, len(words) - 1)))):
                            print(f"  MESSAGE NOT IN THE CODE: {c['k']}: {part.strip()}")


def hide_secrets(text, secrets):
    def cover(m):
        secrets.add(m.group(2))
        return m.group(1) + '"(hidden in this book)"'
    return re.sub(r'((?:Property\s+)?Password As String = )"([^"]+)"', cover, text)


def tracked(root, *patterns):
    out = subprocess.run(["git", "ls-files", "-co", "--exclude-standard", "--", *patterns], cwd=root, capture_output=True, text=True, check=True).stdout
    return [p for p in out.split("\n") if p and (root / p).exists()]


def main():
    notes, secrets, files, used = read_notes(), set(), [], set()
    common, common_mobile = common_notes("_common.txt"), common_notes("_common_mobile.txt")
    for p in tracked(DESK, "*.vb", "Database/*.sql"):
        if p.startswith(("sandbox/", "letters/", "Book/")):
            continue
        text = hide_secrets((DESK / p).read_text("utf-8-sig").replace("\r\n", "\n").rstrip("\n"), secrets)
        segs = parse_vb(text) if p.endswith(".vb") else [{"t": "d", "line": 1, "code": text}]
        if p.endswith(".vb") and "\n".join(s["code"] for s in segs).replace("\n", "") != text.replace("\n", ""):
            raise SystemExit(f"{p}: the pieces do not add up to the whole file")
        about = explain(p, segs, notes, common, used)
        files.append({"p": p, "g": "PC system" if not p.startswith("DTSIMS2.Tests") else "PC system tests", "about": about, "s": segs})
    for p in tracked(MOBILE, "*.cs", "*.dart", "MobileServerSetup/*.ps1"):
        text = hide_secrets((MOBILE / p).read_text("utf-8-sig").replace("\r\n", "\n").rstrip("\n"), secrets)
        is_test = "test" in p.lower() and "DatabaseTest" not in p
        whole = p.endswith((".ps1", "Program.cs")) or is_test
        segs = [{"t": "d", "line": 1, "code": text}] if whole else parse_braces.parse(text, p.endswith(".dart"))
        if "\n".join(s["code"] for s in segs).replace("\n", "") != text.replace("\n", ""):
            raise SystemExit(f"{p}: the pieces do not add up to the whole file")
        about = explain(p, segs, notes, common_mobile, used)
        g = "Phone app" if p.startswith("darwin_trading_mobile") else "Mobile server"
        files.append({"p": p, "g": g + (" tests" if is_test else ""), "about": about, "s": segs})
    if set(notes) - used:
        raise SystemExit(f"notes for files that do not exist: {set(notes) - used}")

    def picture(m):
        if not (HERE / "images" / m.group(1)).exists():
            print(f"  MISSING PICTURE: {m.group(1)}")
            return ""
        data = base64.b64encode((HERE / "images" / m.group(1)).read_bytes()).decode()
        return f'<figure><img alt="{m.group(2)}" src="data:image/png;base64,{data}"><figcaption>{m.group(2)}</figcaption></figure>'

    paths, chapters = {f["p"] for f in files}, []
    for key, title, group in CHAPTERS:
        f = HERE / "chapters" / f"{key}.html"
        body = f.read_text("utf-8") if f.exists() else ""
        body = re.sub(r'<picture file="([^"]+)" caption="([^"]+)"\s*/>', picture, body)
        for p in re.findall(r'data-file="([^"]+)"', body) + re.findall(r'href="#file/([^"@]+)', body):
            if p not in paths:
                raise SystemExit(f"{key}: there is no file {p}")
        for k in re.findall(r'href="#([a-z\-]+)[/"]', body):
            if k not in {c[0] for c in CHAPTERS} | {"library", "file"}:
                raise SystemExit(f"{key}: there is no chapter {k}")
        chapters.append({"k": key, "t": title, "g": group, "h": body})

    check_messages(chapters, files)
    shown = {p for c in chapters for p in re.findall(r'data-file="([^"]+)"', c["h"])}
    if all(c["h"] for c in chapters):
        for p in sorted(x["p"] for x in files if x["p"] not in shown and "test" not in x["p"].lower()):
            print(f"  NOT IN ANY CHAPTER: {p}")
        for p in sorted(x["p"] for x in files if not x["about"] and x["p"] in shown):
            print(f"  NO EXPLANATION FOR THE FILE: {p}")
    made = date.today().strftime("%B %#d, %Y")
    template = (HERE / "template.html").read_text("utf-8")
    data = json.dumps({"made": made, "chapters": chapters, "files": files}, ensure_ascii=False, separators=(",", ":"))
    page = template.replace("/*DATA*/", script_safe(data))
    for s in secrets:
        if s in page:
            raise SystemExit("A password would be readable in the book. Nothing was saved.")
    out = HERE / "Darwin Trading Book.html"
    out.write_text(page, "utf-8")
    pack(page, template, chapters, made)
    n = sum(s["code"].count("\n") + 1 for f in files for s in f["s"])
    print(f"Saved {out.name}: {sum(1 for c in chapters if c['h'])} of {len(chapters)} chapters written, {len(files)} code files, {n:,} lines, "
          f"{out.stat().st_size / 1e6:.1f} MB, {len(secrets)} password(s) hidden")


if __name__ == "__main__":
    main()
