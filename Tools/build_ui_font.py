"""Build the shipped Japanese font from the OFL master using Tools/qa-requirements.txt."""

import json
import re
from io import BytesIO
from pathlib import Path

from fontTools import subset
from fontTools.ttLib import TTFont


ROOT = Path(__file__).resolve().parents[1]
MASTER = ROOT / 'Tools/FontSources/NotoSansCJKjp-Regular.otf'
FONTS = ROOT / 'Assets/Resources/Fonts'
OUTPUT = FONTS / 'LazyKickersUIJP-Regular.otf'


def character_set():
    # Windows Japanese includes JIS X 0208 and commonly used vendor extensions.
    chars = set()
    for lead in [*range(0x81, 0xA0), *range(0xE0, 0xFD)]:
        for trail in range(0x40, 0xFD):
            try:
                chars.update(map(ord, bytes((lead, trail)).decode('cp932')))
            except UnicodeDecodeError:
                pass
    for first, last in [(0x20, 0x024F), (0x2000, 0x206F), (0x2190, 0x21FF),
                        (0x3000, 0x30FF), (0x31F0, 0x31FF), (0xFF01, 0xFFEF)]:
        chars.update(range(first, last + 1))
    for folder, pattern in [('Scripts', '*.cs'), ('Resources/Data', '*.json'),
                            ('Plugins/Android', '*.java')]:
        for path in (ROOT / 'Assets' / folder).rglob(pattern):
            text = path.read_text(encoding='utf-8-sig')
            if path.suffix == '.json':
                text = json.dumps(json.loads(text), ensure_ascii=False)
            else:
                for escape in re.finditer(r'\\(?:u([\da-fA-F]{4})|U([\da-fA-F]{8}))', text):
                    chars.add(int(escape.group(1) or escape.group(2), 16))
            chars.update(map(ord, text))
    atlas = (FONTS / 'UI-Japanese.asset').read_text(encoding='utf-8')
    chars.update(map(int, re.findall(r'^\s*m_Unicode: (\d+)$', atlas, re.MULTILINE)))
    return chars


def main():
    font = TTFont(MASTER, recalcTimestamp=False)
    original = font.getBestCmap()
    required = character_set().intersection(original)
    expected = {code: font.getGlyphID(original[code]) for code in required}
    options = subset.Options()
    # The prewarmed TextMesh Pro atlas refers to the source's numeric glyph IDs.
    options.retain_gids = True
    options.notdef_outline = True
    options.name_IDs = ['*']
    options.layout_features = ['*']
    # Keep Japanese and default shaping, including kerning and vertical forms.
    # Other regional forms in the pan-CJK master are unused by this Japanese UI.
    scripts = {record.ScriptTag for tag in ('GSUB', 'GPOS')
               for record in font[tag].table.ScriptList.ScriptRecord}
    options.layout_scripts = [f'{script}.{language}' for script in sorted(scripts)
                              for language in ('dflt', 'JAN')]
    builder = subset.Subsetter(options=options)
    builder.populate(unicodes=required)
    builder.subset(font)

    family, full, postscript = 'Lazy Kickers UI JP', 'Lazy Kickers UI JP Regular', 'LazyKickersUIJP-Regular'
    names = {1: family, 2: 'Regular', 3: postscript, 4: full, 6: postscript,
             16: family, 17: 'Regular', 18: full, 25: 'LazyKickersUIJP'}
    for record in font['name'].names:
        if record.nameID in names:
            record.string = names[record.nameID]
    cff = font['CFF '].cff
    cff.fontNames[0] = postscript
    cff.topDictIndex[0].FamilyName = family
    cff.topDictIndex[0].FullName = full

    result = BytesIO()
    font.save(result)
    result.seek(0)
    verified = TTFont(result)
    cmap = verified.getBestCmap()
    if not all(code in cmap and verified.getGlyphID(cmap[code]) == glyph for code, glyph in expected.items()):
        raise ValueError('The subset does not match the source font glyph IDs')
    OUTPUT.write_bytes(result.getvalue())
    print(f'{len(required):,} code points, {OUTPUT.stat().st_size:,} bytes')


if __name__ == '__main__':
    main()
