"""Splits a C# or Dart file into pieces, like parse_vb does for Visual Basic: every method is its own piece, the rest stays together."""
import re


def mask(t, dart):
    """The same text with the letters inside strings and comments blanked out, so brackets in them do not count."""
    out, i, n = list(t), 0, len(t)

    def blank(a, b):
        for k in range(a, b):
            if out[k] != "\n":
                out[k] = " "

    def string(i, interp, raw, quote):
        """i = first character after the opening quote; gives the position after the closing one."""
        while i < n:
            if t.startswith(quote, i):
                if raw and quote == '"' and t.startswith('""', i) and not dart:
                    blank(i, i + 2); i += 2; continue
                blank(i, i + len(quote))
                return i + len(quote)
            if t[i] == "\\" and not raw:
                blank(i, i + 2); i += 2; continue
            if interp and (t.startswith("${", i) if dart else t[i] == "{" and not t.startswith("{{", i)):
                a = i + (2 if dart else 1)
                j, depth = a, 1
                while depth:
                    e = literal(j)
                    if e > j:
                        j = e; continue
                    depth += {"{": 1, "}": -1}.get(t[j], 0)
                    j += 1
                blank(i, j); i = j; continue
            if not dart and interp and t.startswith("{{", i):
                blank(i, i + 2); i += 2; continue
            blank(i, i + 1); i += 1
        return i

    def literal(i):
        """If a comment or string starts here, blanks it and gives its end; otherwise i."""
        if t.startswith("//", i):
            e = t.find("\n", i); e = n if e < 0 else e
            blank(i, e); return e
        if t.startswith("/*", i):
            e = t.find("*/", i) + 2
            blank(i, e); return e
        if dart:
            m = re.compile(r"(r?)('''|\"\"\"|'|\")").match(t, i)
            if m and not (m.group(1) and i and (t[i - 1].isalnum() or t[i - 1] == "_")):
                blank(i, m.end()); return string(m.end(), not m.group(1), bool(m.group(1)), m.group(2))
        else:
            m = re.compile(r"([$@]*)(\"\"\"+|\")").match(t, i)
            if m:
                blank(i, m.end()); return string(m.end(), "$" in m.group(1), "@" in m.group(1) or len(m.group(2)) > 1, m.group(2))
            m = re.compile(r"'(\\.[^']*|[^'\\])'").match(t, i)
            if m:
                blank(i, m.end()); return m.end()
        return i

    while i < n:
        e = literal(i)
        i = e if e > i else i + 1
    return "".join(out)


def parse(t, dart):
    m, lines, found = mask(t, dart), t.split("\n"), []
    starts, p = [], 0
    for l in lines:
        starts.append(p); p += len(l) + 1

    def line_of(pos):
        import bisect
        return bisect.bisect_right(starts, pos) - 1

    def items(a, b, cls):
        i = a
        while i < b:
            if m[i].isspace() or m[i] in ";}":
                i += 1; continue
            s, depth, eq, body = i, 0, False, None
            while i < b:
                c = m[i]
                if c in "([":
                    depth += 1
                elif c in ")]":
                    depth -= 1
                elif c == "=" and depth == 0:
                    eq = eq or m[i - 1] not in "<>!=" or m[i + 1:i + 2] == ">"
                elif c == "{":
                    if depth == 0 and not eq and body is None:
                        body = i
                    d = 1; i += 1
                    while d:
                        d += {"{": 1, "}": -1}.get(m[i], 0); i += 1
                    if depth == 0 and not eq:
                        # a property can have "= value;" after its brackets
                        if re.match(r"\s*=[^=>]", m[i:i + 200]) and not dart:
                            eq = True; continue
                        break
                    continue
                elif c == ";" and depth == 0:
                    i += 1; break
                i += 1
            head = m[s:body if body else i]
            plain = re.sub(r"^(\s*(\[[^\]]*\]|@\w+(\([^)]*\))?)\s*)+", "", head)
            if re.match(r"(using|import|export|part)\b", plain):
                continue
            ns = re.match(r"namespace\b", plain)
            if ns:
                if body:
                    items(body + 1, i - 1, "")
                continue
            ty = re.match(r"(?:\w+\s+)*?(class|record|struct|interface|enum|mixin|extension)\s+(\w+)", plain)
            if ty and body:
                if ty.group(1) == "enum":
                    found.append((line_of(s), line_of(i - 1), "enum", ty.group(2), cls))
                else:
                    items(body + 1, i - 1, ty.group(2))
                continue
            if ty:
                continue
            get = re.search(r"\bget\s+(\w+)\s*(=>|$|async)", plain.split("=>")[0] + ("=>" if "=>" in plain else "")) if dart else None
            first = plain.split("=")[0]
            call = re.search(r"(\w+(?:\.\w+)?)\s*(?:<[^()]*>)?\s*\(", first)
            if get:
                found.append((line_of(s), line_of(i - 1), "get", get.group(1), cls))
            elif call and (body or "=>" in plain):
                found.append((line_of(s), line_of(i - 1), "method", call.group(1).split(".")[-1], cls))

    items(0, len(m), "")
    segs, at = [], 0
    for a, b, kind, name, cls in found:
        if a < at:
            continue
        while a > at and re.match(r"\s*(//|\[|@)", lines[a - 1]):
            a -= 1
        if any(x.strip() for x in lines[at:a]):
            segs.append({"t": "d", "line": at + 1, "code": "\n".join(lines[at:a])})
        doc = " ".join(re.sub(r"^\s*///?\s?", "", x) for x in lines[a:b] if x.strip().startswith("//"))
        segs.append({"t": "m", "kind": kind, "name": name, "cls": cls, "line": a + 1, "code": "\n".join(lines[a:b + 1]), "doc": ""})
        at = b + 1
    if any(x.strip() for x in lines[at:]):
        segs.append({"t": "d", "line": at + 1, "code": "\n".join(lines[at:])})
    return segs
