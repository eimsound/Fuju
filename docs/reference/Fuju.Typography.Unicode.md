# `Fuju.Typography.Unicode`

Generated from Fuju by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`BidiClass`](#bidiclass) | A value of the Unicode Bidi_Class property (UAX #9, table 4). |
| [`BidiPairedBracketType`](#bidipairedbrackettype) | The Bidi_Paired_Bracket_Type property. |
| [`BidiParagraph`](#bidiparagraph) | The result of resolving one paragraph. |
| [`BidiParagraphDirection`](#bidiparagraphdirection) | How the base direction of a paragraph is chosen (UAX #9, rules P2 and P3, or a higher-level protocol). |
| [`BidiResolver`](#bidiresolver) | The Unicode Bidirectional Algorithm (UAX #9): embedding levels for a paragraph, and visual order for a line. |
| [`BidiRun`](#bidirun) | A run of one embedding level on a line, in visual order. |
| [`GraphemeClusters`](#graphemeclusters) | Extended grapheme cluster boundaries (UAX #29, section 3): what a user sees as one character, for caret movement and deletion, and for any cut of text that is shown (initials, a title shortened with an ellipsis). |
| [`ScriptItemizer`](#scriptitemizer) | Splits text into runs of a single script (UAX #24), for shaping and font selection. |
| [`ScriptRun`](#scriptrun) | A run of text in one script. |
| [`ScriptRunEnumerator`](#scriptrunenumerator) | Enumerates the script runs of a text; see `Unicode.ScriptItemizer`. |
| [`UnicodeProperties`](#unicodeproperties) | Character properties from the Unicode Character Database, version `UnicodeProperties.Version`. |
| [`UnicodeScript`](#unicodescript) | A value of the Unicode Script property (UAX #24). |

## BidiClass

`enum BidiClass : byte`

A value of the Unicode Bidi_Class property (UAX #9, table 4).

**Fields**

- `ArabicLetter = 2`: AL: strong right-to-left, Arabic letter.
- `ArabicNumber = 6`: AN: Arabic number.
- `BoundaryNeutral = 9`: BN: boundary neutral (default ignorables, controls).
- `CommonSeparator = 7`: CS: common number separator.
- `EuropeanNumber = 3`: EN: European number.
- `EuropeanSeparator = 4`: ES: European separator (plus and minus signs).
- `EuropeanTerminator = 5`: ET: European terminator (currency and percent signs).
- `FirstStrongIsolate = 21`: FSI: first strong isolate, U+2068.
- `LeftToRight = 0`: L: strong left-to-right.
- `LeftToRightEmbedding = 14`: LRE: left-to-right embedding, U+202A.
- `LeftToRightIsolate = 19`: LRI: left-to-right isolate, U+2066.
- `LeftToRightOverride = 15`: LRO: left-to-right override, U+202D.
- `NonspacingMark = 8`: NSM: nonspacing mark.
- `OtherNeutral = 13`: ON: other neutral.
- `ParagraphSeparator = 10`: B: paragraph separator.
- `PopDirectionalFormat = 18`: PDF: pop directional format, U+202C.
- `PopDirectionalIsolate = 22`: PDI: pop directional isolate, U+2069.
- `RightToLeft = 1`: R: strong right-to-left.
- `RightToLeftEmbedding = 16`: RLE: right-to-left embedding, U+202B.
- `RightToLeftIsolate = 20`: RLI: right-to-left isolate, U+2067.
- `RightToLeftOverride = 17`: RLO: right-to-left override, U+202E.
- `SegmentSeparator = 11`: S: segment separator (tab).
- `WhiteSpace = 12`: WS: white space.


## BidiPairedBracketType

`enum BidiPairedBracketType : byte`

The Bidi_Paired_Bracket_Type property.

**Fields**

- `Close = 2`: A closing paired bracket.
- `None = 0`: Not a paired bracket.
- `Open = 1`: An opening paired bracket.


## BidiParagraph

`readonly struct BidiParagraph : IEquatable<BidiParagraph>`

The result of resolving one paragraph.

**Constructors**

- `BidiParagraph(int Length, byte Level)`: Creates a paragraph result.

**Properties**

- `byte Level { get; init; }`: The paragraph embedding level: 0 for left-to-right, 1 for right-to-left.
- `int Length { get; init; }`: The number of UTF-16 code units of the paragraph, including its paragraph separator if it has one.

**Methods**

- `bool Equals(BidiParagraph other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(BidiParagraph left, BidiParagraph right)`: Whether two results differ.
- `static bool operator ==(BidiParagraph left, BidiParagraph right)`: Whether two results are equal.


## BidiParagraphDirection

`enum BidiParagraphDirection : byte`

How the base direction of a paragraph is chosen (UAX #9, rules P2 and P3, or a higher-level protocol).

**Fields**

- `Auto = 0`: From the first strong character outside isolates; left-to-right if there is none.
- `LeftToRight = 1`: Left-to-right: paragraph embedding level 0.
- `RightToLeft = 2`: Right-to-left: paragraph embedding level 1.


## BidiResolver

`sealed class BidiResolver`

The Unicode Bidirectional Algorithm (UAX #9): embedding levels for a paragraph, and visual order for a line.

**Constructors**

- `BidiResolver()`

**Fields**

- `const int MaxDepth = 125`: The deepest explicit embedding level (max_depth in UAX #9).

**Methods**

- `BidiParagraph ResolveParagraph(ReadOnlySpan<char> text, BidiParagraphDirection direction, Span<byte> levels)`: Resolves the embedding levels of the first paragraph of `text`: the text up to and including the first paragraph separator (Bidi_Class B; CR LF counts as one), or all of it.
- `static int GetVisualRuns(ReadOnlySpan<byte> lineLevels, Span<BidiRun> runs)`: Rule L2: orders the level runs of a line for display. Each run is a maximal stretch of one level; the runs are written left to right, and a right-to-left run's characters are displayed from its end to its start.
- `static void ResolveLineLevels(ReadOnlySpan<char> line, ReadOnlySpan<byte> levels, byte paragraphLevel, Span<byte> lineLevels)`: Applies rule L1 to one line: segment and paragraph separators, the white space and isolate controls before them, and those at the end of the line get the paragraph level. Other levels are copied.


## BidiRun

`readonly struct BidiRun : IEquatable<BidiRun>`

A run of one embedding level on a line, in visual order.

**Constructors**

- `BidiRun(int Start, int Length, byte Level)`: Creates a run.

**Properties**

- `bool IsRightToLeft { get; }`: Whether the run is displayed right-to-left: its characters are laid out from its end to its start.
- `byte Level { get; init; }`: The embedding level; odd levels are right-to-left.
- `int Length { get; init; }`: The number of UTF-16 code units of the run.
- `int Start { get; init; }`: The UTF-16 index of the run's first code unit in the line, in logical order.

**Methods**

- `bool Equals(BidiRun other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(BidiRun left, BidiRun right)`: Whether two runs differ.
- `static bool operator ==(BidiRun left, BidiRun right)`: Whether two runs are equal.


## GraphemeClusters

`static class GraphemeClusters`

Extended grapheme cluster boundaries (UAX #29, section 3): what a user sees as one character, for caret movement and deletion, and for any cut of text that is shown (initials, a title shortened with an ellipsis).

**Methods**

- `static bool IsBoundary(ReadOnlySpan<char> text, int index)`: Whether a grapheme cluster boundary falls at `index`.
- `static int Next(ReadOnlySpan<char> text, int index)`: The first boundary after `index`, or `text.Length` if there is none.
- `static int Previous(ReadOnlySpan<char> text, int index)`: The last boundary before `index`, or 0 if there is none.


## ScriptItemizer

`static class ScriptItemizer`

Splits text into runs of a single script (UAX #24), for shaping and font selection.

**Fields**

- `const int BracketDepth = 32`: How many nested open brackets are tracked.

**Methods**

- `static ScriptRunEnumerator EnumerateRuns(ReadOnlySpan<char> text)`: Enumerates the script runs of a text, in order; allocation-free.


## ScriptRun

`readonly struct ScriptRun : IEquatable<ScriptRun>`

A run of text in one script.

**Constructors**

- `ScriptRun(int Start, int Length, UnicodeScript Script)`: Creates a run.

**Properties**

- `UnicodeScript Script { get; init; }`: The script of the run. `UnicodeScript.Common` only for a run with no character of a specific script (digits, punctuation and symbols alone); never `UnicodeScript.Inherited`.
- `int Length { get; init; }`: The number of UTF-16 code units in the run.
- `int Start { get; init; }`: The UTF-16 index of the first code unit of the run.

**Methods**

- `bool Equals(ScriptRun other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(ScriptRun left, ScriptRun right)`: Whether two runs differ.
- `static bool operator ==(ScriptRun left, ScriptRun right)`: Whether two runs are equal.


## ScriptRunEnumerator

`ref struct ScriptRunEnumerator`

Enumerates the script runs of a text; see `Unicode.ScriptItemizer`.

**Properties**

- `ScriptRun Current { get; }`: The current run.

**Methods**

- `ScriptRunEnumerator GetEnumerator()`: Returns this enumerator, so that it can be used in `foreach`.
- `bool MoveNext()`: Advances to the next run.


## UnicodeProperties

`static class UnicodeProperties`

Character properties from the Unicode Character Database, version `UnicodeProperties.Version`.

**Fields**

- `const int MaxScriptExtensions = 23`: The largest number of scripts `UnicodeProperties.GetScriptExtensions` returns.
- `const string Version = "18.0.0"`: The version of the Unicode Character Database the tables come from.

**Methods**

- `static BidiClass GetBidiClass(int codePoint)`: The Bidi_Class of a code point.
- `static BidiPairedBracketType GetBidiPairedBracketType(int codePoint)`: The Bidi_Paired_Bracket_Type of a code point.
- `static ReadOnlySpan<UnicodeScript> GetScriptExtensions(int codePoint)`: The Script_Extensions of a code point: the scripts it is used with. For most code points this is its Script value alone. Characters used with several scripts list them, in the order of the data file; their Script value is then usually `UnicodeScript.Common` or `UnicodeScript.Inherited`, which the set does not contain.
- `static UnicodeScript GetScript(int codePoint)`: The Script property of a code point.
- `static bool HasScriptExtension(int codePoint, UnicodeScript script)`: Whether a script is in the Script_Extensions of a code point.
- `static bool IsEmoji(int codePoint)`: The Emoji property: the character can be an emoji.
- `static bool IsEmojiComponent(int codePoint)`: The Emoji_Component property: the character can be part of an emoji sequence.
- `static bool IsEmojiModifier(int codePoint)`: The Emoji_Modifier property (the skin tone modifiers).
- `static bool IsEmojiModifierBase(int codePoint)`: The Emoji_Modifier_Base property: an emoji modifier can follow the character.
- `static bool IsEmojiPresentation(int codePoint)`: The Emoji_Presentation property: the character is displayed as an emoji by default.
- `static bool IsExtendedPictographic(int codePoint)`: The Extended_Pictographic property, which the segmentation algorithms use for emoji sequences.
- `static int GetBidiMirroringGlyph(int codePoint)`: The Bidi_Mirroring_Glyph of a code point: the character whose glyph is the mirror image of this one's, or the code point itself if there is none. A mirrored character may take a different number of UTF-16 code units.
- `static int GetBidiPairedBracket(int codePoint)`: The Bidi_Paired_Bracket of a code point: the matching bracket, or the code point itself if it is not a paired bracket.
- `static uint GetIso15924Code(UnicodeScript script)`: The ISO 15924 code of a script (the Script property's short name, such as `Latn`) as four ASCII characters packed big-endian: the first letter in the high byte, as OpenType and HarfBuzz tags are written.


## UnicodeScript

`enum UnicodeScript : byte`

A value of the Unicode Script property (UAX #24).

**Fields**

- `Adlam = 3`: Adlam (Adlm).
- `Ahom = 4`: Ahom (Ahom).
- `AnatolianHieroglyphs = 5`: Anatolian Hieroglyphs (Hluw).
- `Arabic = 6`: Arabic (Arab).
- `Armenian = 7`: Armenian (Armn).
- `Avestan = 8`: Avestan (Avst).
- `Balinese = 9`: Balinese (Bali).
- `Bamum = 10`: Bamum (Bamu).
- `BassaVah = 11`: Bassa Vah (Bass).
- `Batak = 12`: Batak (Batk).
- `Bengali = 13`: Bengali (Beng).
- `BeriaErfe = 14`: Beria Erfe (Berf).
- `Bhaiksuki = 15`: Bhaiksuki (Bhks).
- `Bopomofo = 16`: Bopomofo (Bopo).
- `Brahmi = 17`: Brahmi (Brah).
- `Braille = 18`: Braille (Brai).
- `Buginese = 19`: Buginese (Bugi).
- `Buhid = 20`: Buhid (Buhd).
- `CanadianAboriginal = 21`: Canadian Aboriginal (Cans).
- `Carian = 22`: Carian (Cari).
- `CaucasianAlbanian = 23`: Caucasian Albanian (Aghb).
- `Chakma = 24`: Chakma (Cakm).
- `Cham = 25`: Cham (Cham).
- `Cherokee = 26`: Cherokee (Cher).
- `Chorasmian = 27`: Chorasmian (Chrs).
- `Common = 1`: Common (Zyyy).
- `Coptic = 28`: Coptic (Copt).
- `Cuneiform = 29`: Cuneiform (Xsux).
- `Cypriot = 30`: Cypriot (Cprt).
- `CyproMinoan = 31`: Cypro Minoan (Cpmn).
- `Cyrillic = 32`: Cyrillic (Cyrl).
- `Deseret = 33`: Deseret (Dsrt).
- `Devanagari = 34`: Devanagari (Deva).
- `DivesAkuru = 35`: Dives Akuru (Diak).
- `Dogra = 36`: Dogra (Dogr).
- `Duployan = 37`: Duployan (Dupl).
- `EgyptianHieroglyphs = 38`: Egyptian Hieroglyphs (Egyp).
- `Elbasan = 39`: Elbasan (Elba).
- `Elymaic = 40`: Elymaic (Elym).
- `Ethiopic = 41`: Ethiopic (Ethi).
- `Garay = 42`: Garay (Gara).
- `Georgian = 43`: Georgian (Geor).
- `Glagolitic = 44`: Glagolitic (Glag).
- `Gothic = 45`: Gothic (Goth).
- `Grantha = 46`: Grantha (Gran).
- `Greek = 47`: Greek (Grek).
- `Gujarati = 48`: Gujarati (Gujr).
- `GunjalaGondi = 49`: Gunjala Gondi (Gong).
- `Gurmukhi = 50`: Gurmukhi (Guru).
- `GurungKhema = 51`: Gurung Khema (Gukh).
- `Han = 52`: Han (Hani).
- `Hangul = 53`: Hangul (Hang).
- `HanifiRohingya = 54`: Hanifi Rohingya (Rohg).
- `Hanunoo = 55`: Hanunoo (Hano).
- `Hatran = 56`: Hatran (Hatr).
- `Hebrew = 57`: Hebrew (Hebr).
- `Hiragana = 58`: Hiragana (Hira).
- `ImperialAramaic = 59`: Imperial Aramaic (Armi).
- `Inherited = 2`: Inherited (Zinh).
- `InscriptionalPahlavi = 60`: Inscriptional Pahlavi (Phli).
- `InscriptionalParthian = 61`: Inscriptional Parthian (Prti).
- `Javanese = 62`: Javanese (Java).
- `Jurchen = 63`: Jurchen (Jurc).
- `Kaithi = 64`: Kaithi (Kthi).
- `Kannada = 65`: Kannada (Knda).
- `Katakana = 66`: Katakana (Kana).
- `KatakanaOrHiragana = 67`: Katakana Or Hiragana (Hrkt).
- `Kawi = 68`: Kawi (Kawi).
- `KayahLi = 69`: Kayah Li (Kali).
- `Kharoshthi = 70`: Kharoshthi (Khar).
- `KhitanSmallScript = 71`: Khitan Small Script (Kits).
- `Khmer = 72`: Khmer (Khmr).
- `Khojki = 73`: Khojki (Khoj).
- `Khudawadi = 74`: Khudawadi (Sind).
- `KiratRai = 75`: Kirat Rai (Krai).
- `Lao = 76`: Lao (Laoo).
- `Latin = 77`: Latin (Latn).
- `Lepcha = 78`: Lepcha (Lepc).
- `Limbu = 79`: Limbu (Limb).
- `LinearA = 80`: Linear A (Lina).
- `LinearB = 81`: Linear B (Linb).
- `Lisu = 82`: Lisu (Lisu).
- `Lycian = 83`: Lycian (Lyci).
- `Lydian = 84`: Lydian (Lydi).
- `Mahajani = 85`: Mahajani (Mahj).
- `Makasar = 86`: Makasar (Maka).
- `Malayalam = 87`: Malayalam (Mlym).
- `Mandaic = 88`: Mandaic (Mand).
- `Manichaean = 89`: Manichaean (Mani).
- `Marchen = 90`: Marchen (Marc).
- `MasaramGondi = 91`: Masaram Gondi (Gonm).
- `Medefaidrin = 92`: Medefaidrin (Medf).
- `MeeteiMayek = 93`: Meetei Mayek (Mtei).
- `MendeKikakui = 94`: Mende Kikakui (Mend).
- `MeroiticCursive = 95`: Meroitic Cursive (Merc).
- `MeroiticHieroglyphs = 96`: Meroitic Hieroglyphs (Mero).
- `Miao = 97`: Miao (Plrd).
- `Modi = 98`: Modi (Modi).
- `Mongolian = 99`: Mongolian (Mong).
- `Mro = 100`: Mro (Mroo).
- `Multani = 101`: Multani (Mult).
- `Myanmar = 102`: Myanmar (Mymr).
- `Nabataean = 103`: Nabataean (Nbat).
- `NagMundari = 104`: Nag Mundari (Nagm).
- `Nandinagari = 105`: Nandinagari (Nand).
- `NewTaiLue = 106`: New Tai Lue (Talu).
- `Newa = 107`: Newa (Newa).
- `Nko = 108`: Nko (Nkoo).
- `Nushu = 109`: Nushu (Nshu).
- `NyiakengPuachueHmong = 110`: Nyiakeng Puachue Hmong (Hmnp).
- `Ogham = 111`: Ogham (Ogam).
- `OlChiki = 112`: Ol Chiki (Olck).
- `OlOnal = 113`: Ol Onal (Onao).
- `OldHungarian = 114`: Old Hungarian (Hung).
- `OldItalic = 115`: Old Italic (Ital).
- `OldNorthArabian = 116`: Old North Arabian (Narb).
- `OldPermic = 117`: Old Permic (Perm).
- `OldPersian = 118`: Old Persian (Xpeo).
- `OldSogdian = 119`: Old Sogdian (Sogo).
- `OldSouthArabian = 120`: Old South Arabian (Sarb).
- `OldTurkic = 121`: Old Turkic (Orkh).
- `OldUyghur = 122`: Old Uyghur (Ougr).
- `Oriya = 123`: Oriya (Orya).
- `Osage = 124`: Osage (Osge).
- `Osmanya = 125`: Osmanya (Osma).
- `PahawhHmong = 126`: Pahawh Hmong (Hmng).
- `Palmyrene = 127`: Palmyrene (Palm).
- `PauCinHau = 128`: Pau Cin Hau (Pauc).
- `PhagsPa = 129`: Phags Pa (Phag).
- `Phoenician = 130`: Phoenician (Phnx).
- `ProtoCuneiform = 131`: Proto Cuneiform (Pcun).
- `PsalterPahlavi = 132`: Psalter Pahlavi (Phlp).
- `Rejang = 133`: Rejang (Rjng).
- `Runic = 134`: Runic (Runr).
- `Samaritan = 135`: Samaritan (Samr).
- `Saurashtra = 136`: Saurashtra (Saur).
- `Seal = 137`: Seal (Seal).
- `Sharada = 138`: Sharada (Shrd).
- `Shavian = 139`: Shavian (Shaw).
- `Siddham = 140`: Siddham (Sidd).
- `Sidetic = 141`: Sidetic (Sidt).
- `SignWriting = 142`: SignWriting (Sgnw).
- `Sinhala = 143`: Sinhala (Sinh).
- `Sogdian = 144`: Sogdian (Sogd).
- `SoraSompeng = 145`: Sora Sompeng (Sora).
- `Soyombo = 146`: Soyombo (Soyo).
- `Sundanese = 147`: Sundanese (Sund).
- `Sunuwar = 148`: Sunuwar (Sunu).
- `SylotiNagri = 149`: Syloti Nagri (Sylo).
- `Syriac = 150`: Syriac (Syrc).
- `Tagalog = 151`: Tagalog (Tglg).
- `Tagbanwa = 152`: Tagbanwa (Tagb).
- `TaiLe = 153`: Tai Le (Tale).
- `TaiTham = 154`: Tai Tham (Lana).
- `TaiViet = 155`: Tai Viet (Tavt).
- `TaiYo = 156`: Tai Yo (Tayo).
- `Takri = 157`: Takri (Takr).
- `Tamil = 158`: Tamil (Taml).
- `Tangsa = 159`: Tangsa (Tnsa).
- `Tangut = 160`: Tangut (Tang).
- `Telugu = 161`: Telugu (Telu).
- `Thaana = 162`: Thaana (Thaa).
- `Thai = 163`: Thai (Thai).
- `Tibetan = 164`: Tibetan (Tibt).
- `Tifinagh = 165`: Tifinagh (Tfng).
- `Tirhuta = 166`: Tirhuta (Tirh).
- `Todhri = 167`: Todhri (Todr).
- `TolongSiki = 168`: Tolong Siki (Tols).
- `Toto = 169`: Toto (Toto).
- `TuluTigalari = 170`: Tulu Tigalari (Tutg).
- `Ugaritic = 171`: Ugaritic (Ugar).
- `Unknown = 0`: Unknown (Zzzz).
- `Vai = 172`: Vai (Vaii).
- `Vithkuqi = 173`: Vithkuqi (Vith).
- `Wancho = 174`: Wancho (Wcho).
- `WarangCiti = 175`: Warang Citi (Wara).
- `Yezidi = 176`: Yezidi (Yezi).
- `Yi = 177`: Yi (Yiii).
- `ZanabazarSquare = 178`: Zanabazar Square (Zanb).
