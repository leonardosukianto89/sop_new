"""Generate committed id/en resources from translation pairs. Run with Python 3."""
from pathlib import Path
import json
import html
import re
import sys
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[1]
resources = {"id": {}, "en": {}}
for language in resources:
    existing = root / f"SOP/Resources/Localization/SharedResource.{language}.resx"
    if existing.exists():
        resources[language].update({node.attrib["name"]: node.findtext("value") or "" for node in ET.parse(existing).getroot().findall("data")})
pairs = {}
pair_spellings = {}
aliases = []
for source in sorted((root / "SOP/Localization").glob("ui*-translations.json")):
    for en, indonesian in json.loads(source.read_text(encoding="utf-8")).items():
        # Resource lookup is case-insensitive. Keep the first canonical spelling
        # rather than letting a differently cased alias replace its meaning.
        spelling = pair_spellings.setdefault(en.casefold(), en)
        aliases.append((indonesian, spelling))
        if en == spelling:
            pairs[spelling] = indonesian
english_keys = {key.casefold() for key in pairs}
for language, values in resources.items():
    spellings = {key.casefold(): key for key in values}
    for en, indonesian in pairs.items():
        value = indonesian if language == "id" else en
        values[spellings.setdefault(en.casefold(), en)] = value
    # Retain aliases from differently cased variants too. Printed captions and
    # older source messages may use a different Indonesian wording for the same
    # canonical English key.
    for indonesian, en in aliases:
        value = pairs[en] if language == "id" else en
        if indonesian.casefold() not in english_keys:
            values[spellings.setdefault(indonesian.casefold(), indonesian)] = value
for language, values in resources.items():
    unique = {}
    for key, value in values.items():
        unique.setdefault(key.casefold(), (key, value))
    values = dict(unique.values())
    resources[language] = values
    xml = ET.Element("root")
    for key, value in [("resmimetype", "text/microsoft-resx"), ("version", "2.0"), ("reader", "System.Resources.ResXResourceReader, System.Windows.Forms"), ("writer", "System.Resources.ResXResourceWriter, System.Windows.Forms")]:
        ET.SubElement(ET.SubElement(xml, "resheader", name=key), "value").text = value
    for key, value in sorted(values.items()):
        ET.SubElement(ET.SubElement(xml, "data", name=key, attrib={"{http://www.w3.org/XML/1998/namespace}space": "preserve"}), "value").text = value
    ET.indent(xml)
    ET.ElementTree(xml).write(root / f"SOP/Resources/Localization/SharedResource.{language}.resx", encoding="utf-8", xml_declaration=True)
    print(f"{language}: {len(values)} resource keys")

if "--localize-known-views" in sys.argv:
    keys = resources["en"]
    canonical = {key.casefold(): key for key in keys}
    for path in (root / "SOP/Pages").rglob("*.cshtml"):
        source = path.read_text(encoding="utf-8-sig")
        def node(match):
            value = match.group(0); key = html.unescape(re.sub(r'\s+', ' ', value.strip()))
            key = canonical.get(key.casefold(), key)
            if key not in keys: return value
            start = source.rfind('<', 0, match.start())
            if start < 0 or not re.fullmatch(r'</?[A-Za-z][^<>]*>', source[start:match.start()]): return value
            leading = value[:len(value) - len(value.lstrip())]
            trailing = value[len(value.rstrip()):]
            return leading + "@T[" + json.dumps(key, ensure_ascii=False) + "]" + trailing
        # Preserve the underlying value of implicit HTML options across language changes.
        source = re.sub(r'<option\b([^>]*?)>([^<@\r\n]+)</option>', lambda m: '<option' + m[1] + ((' value=' + json.dumps(m[2])) if not re.search(r'\bvalue\s*=', m[1]) and m[2].strip().casefold() in canonical else '') + '>' + m[2] + '</option>', source)
        source = re.sub(r'(?<=>)[^<>@{}]+(?=<)', node, source)
        source = re.sub(r'(ViewData\["Title"\]\s*=\s*)("(?:\\.|[^"\\])*")', lambda m: m[1] + 'T[' + json.dumps(canonical[json.loads(m[2]).casefold()], ensure_ascii=False) + ']' if json.loads(m[2]).casefold() in canonical else m[0], source)
        source = re.sub(r'\b(placeholder|title|aria-label|data-confirm)="([^"@]+)"', lambda m: m[1] + '=\"@T[' + json.dumps(canonical[m[2].casefold()], ensure_ascii=False) + ']\"' if m[2].casefold() in canonical else m[0], source)
        # Resource names are case sensitive. Reuse the retained spelling when
        # old pages and newly added English labels differ only by casing.
        source = re.sub(r'\bT\[("(?:\\.|[^"\\])*")', lambda m: 'T[' + json.dumps(canonical.get(json.loads(m[1]).casefold(), json.loads(m[1])), ensure_ascii=False), source)
        if path.read_text(encoding="utf-8-sig") != source:
            path.write_text(source, encoding="utf-8")
