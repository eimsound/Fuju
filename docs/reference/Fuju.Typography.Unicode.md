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
| [`ScriptItemizer`](#scriptitemizer) | Splits text into runs of a single script (UAX #24), for shaping and font selection. |
| [`ScriptRun`](#scriptrun) | A run of text in one script. |
| [`ScriptRunEnumerator`](#scriptrunenumerator) | Enumerates the script runs of a text; see `Unicode.ScriptItemizer`. |
| [`UnicodeProperties`](#unicodeproperties) | Character properties from the Unicode Character Database, version `UnicodeProperties.Version`. |
| [`UnicodeScript`](#unicodescript) | A value of the Unicode Script property (UAX #24). |

## BidiClass

`enum BidiClass`

A value of the Unicode Bidi_Class property (UAX #9, table 4).

**Fields**

- `ArabicLetter`: AL: strong right-to-left, Arabic letter.
- `ArabicNumber`: AN: Arabic number.
- `BoundaryNeutral`: BN: boundary neutral (default ignorables, controls).
- `CommonSeparator`: CS: common number separator.
- `EuropeanNumber`: EN: European number.
- `EuropeanSeparator`: ES: European separator (plus and minus signs).
- `EuropeanTerminator`: ET: European terminator (currency and percent signs).
- `FirstStrongIsolate`: FSI: first strong isolate, U+2068.
- `LeftToRight`: L: strong left-to-right.
- `LeftToRightEmbedding`: LRE: left-to-right embedding, U+202A.
- `LeftToRightIsolate`: LRI: left-to-right isolate, U+2066.
- `LeftToRightOverride`: LRO: left-to-right override, U+202D.
- `NonspacingMark`: NSM: nonspacing mark.
- `OtherNeutral`: ON: other neutral.
- `ParagraphSeparator`: B: paragraph separator.
- `PopDirectionalFormat`: PDF: pop directional format, U+202C.
- `PopDirectionalIsolate`: PDI: pop directional isolate, U+2069.
- `RightToLeft`: R: strong right-to-left.
- `RightToLeftEmbedding`: RLE: right-to-left embedding, U+202B.
- `RightToLeftIsolate`: RLI: right-to-left isolate, U+2067.
- `RightToLeftOverride`: RLO: right-to-left override, U+202E.
- `SegmentSeparator`: S: segment separator (tab).
- `WhiteSpace`: WS: white space.


## BidiPairedBracketType

`enum BidiPairedBracketType`

The Bidi_Paired_Bracket_Type property.

**Fields**

- `Close`: A closing paired bracket.
- `None`: Not a paired bracket.
- `Open`: An opening paired bracket.


## BidiParagraph

`readonly struct BidiParagraph : IEquatable<BidiParagraph>`

The result of resolving one paragraph.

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

`enum BidiParagraphDirection`

How the base direction of a paragraph is chosen (UAX #9, rules P2 and P3, or a higher-level protocol).

**Fields**

- `Auto`: From the first strong character outside isolates; left-to-right if there is none.
- `LeftToRight`: Left-to-right: paragraph embedding level 0.
- `RightToLeft`: Right-to-left: paragraph embedding level 1.


## BidiResolver

`sealed class BidiResolver`

The Unicode Bidirectional Algorithm (UAX #9): embedding levels for a paragraph, and visual order for a line.

**Fields**

- `const int MaxDepth`: The deepest explicit embedding level (max_depth in UAX #9).

**Methods**

- `BidiParagraph ResolveParagraph(ReadOnlySpan<char> text, BidiParagraphDirection direction, Span<byte> levels)`: Resolves the embedding levels of the first paragraph of `text`: the text up to and including the first paragraph separator (Bidi_Class B; CR LF counts as one), or all of it.
- `static int GetVisualRuns(ReadOnlySpan<byte> lineLevels, Span<BidiRun> runs)`: Rule L2: orders the level runs of a line for display. Each run is a maximal stretch of one level; the runs are written left to right, and a right-to-left run's characters are displayed from its end to its start.
- `static void ResolveLineLevels(ReadOnlySpan<char> line, ReadOnlySpan<byte> levels, byte paragraphLevel, Span<byte> lineLevels)`: Applies rule L1 to one line: segment and paragraph separators, the white space and isolate controls before them, and those at the end of the line get the paragraph level. Other levels are copied.


## BidiRun

`readonly struct BidiRun : IEquatable<BidiRun>`

A run of one embedding level on a line, in visual order.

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


## ScriptItemizer

`static class ScriptItemizer`

Splits text into runs of a single script (UAX #24), for shaping and font selection.

**Fields**

- `const int BracketDepth`: How many nested open brackets are tracked.

**Methods**

- `static ScriptRunEnumerator EnumerateRuns(ReadOnlySpan<char> text)`: Enumerates the script runs of a text, in order; allocation-free.


## ScriptRun

`readonly struct ScriptRun : IEquatable<ScriptRun>`

A run of text in one script.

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

`struct ScriptRunEnumerator`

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

- `const int MaxScriptExtensions`: The largest number of scripts `UnicodeProperties.GetScriptExtensions` returns.
- `const string Version`: The version of the Unicode Character Database the tables come from.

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

`enum UnicodeScript`

A value of the Unicode Script property (UAX #24).

**Fields**

- `Adlam`: Adlam (Adlm).
- `Ahom`: Ahom (Ahom).
- `AnatolianHieroglyphs`: Anatolian Hieroglyphs (Hluw).
- `Arabic`: Arabic (Arab).
- `Armenian`: Armenian (Armn).
- `Avestan`: Avestan (Avst).
- `Balinese`: Balinese (Bali).
- `Bamum`: Bamum (Bamu).
- `BassaVah`: Bassa Vah (Bass).
- `Batak`: Batak (Batk).
- `Bengali`: Bengali (Beng).
- `BeriaErfe`: Beria Erfe (Berf).
- `Bhaiksuki`: Bhaiksuki (Bhks).
- `Bopomofo`: Bopomofo (Bopo).
- `Brahmi`: Brahmi (Brah).
- `Braille`: Braille (Brai).
- `Buginese`: Buginese (Bugi).
- `Buhid`: Buhid (Buhd).
- `CanadianAboriginal`: Canadian Aboriginal (Cans).
- `Carian`: Carian (Cari).
- `CaucasianAlbanian`: Caucasian Albanian (Aghb).
- `Chakma`: Chakma (Cakm).
- `Cham`: Cham (Cham).
- `Cherokee`: Cherokee (Cher).
- `Chorasmian`: Chorasmian (Chrs).
- `Common`: Common (Zyyy).
- `Coptic`: Coptic (Copt).
- `Cuneiform`: Cuneiform (Xsux).
- `Cypriot`: Cypriot (Cprt).
- `CyproMinoan`: Cypro Minoan (Cpmn).
- `Cyrillic`: Cyrillic (Cyrl).
- `Deseret`: Deseret (Dsrt).
- `Devanagari`: Devanagari (Deva).
- `DivesAkuru`: Dives Akuru (Diak).
- `Dogra`: Dogra (Dogr).
- `Duployan`: Duployan (Dupl).
- `EgyptianHieroglyphs`: Egyptian Hieroglyphs (Egyp).
- `Elbasan`: Elbasan (Elba).
- `Elymaic`: Elymaic (Elym).
- `Ethiopic`: Ethiopic (Ethi).
- `Garay`: Garay (Gara).
- `Georgian`: Georgian (Geor).
- `Glagolitic`: Glagolitic (Glag).
- `Gothic`: Gothic (Goth).
- `Grantha`: Grantha (Gran).
- `Greek`: Greek (Grek).
- `Gujarati`: Gujarati (Gujr).
- `GunjalaGondi`: Gunjala Gondi (Gong).
- `Gurmukhi`: Gurmukhi (Guru).
- `GurungKhema`: Gurung Khema (Gukh).
- `Han`: Han (Hani).
- `Hangul`: Hangul (Hang).
- `HanifiRohingya`: Hanifi Rohingya (Rohg).
- `Hanunoo`: Hanunoo (Hano).
- `Hatran`: Hatran (Hatr).
- `Hebrew`: Hebrew (Hebr).
- `Hiragana`: Hiragana (Hira).
- `ImperialAramaic`: Imperial Aramaic (Armi).
- `Inherited`: Inherited (Zinh).
- `InscriptionalPahlavi`: Inscriptional Pahlavi (Phli).
- `InscriptionalParthian`: Inscriptional Parthian (Prti).
- `Javanese`: Javanese (Java).
- `Jurchen`: Jurchen (Jurc).
- `Kaithi`: Kaithi (Kthi).
- `Kannada`: Kannada (Knda).
- `Katakana`: Katakana (Kana).
- `KatakanaOrHiragana`: Katakana Or Hiragana (Hrkt).
- `Kawi`: Kawi (Kawi).
- `KayahLi`: Kayah Li (Kali).
- `Kharoshthi`: Kharoshthi (Khar).
- `KhitanSmallScript`: Khitan Small Script (Kits).
- `Khmer`: Khmer (Khmr).
- `Khojki`: Khojki (Khoj).
- `Khudawadi`: Khudawadi (Sind).
- `KiratRai`: Kirat Rai (Krai).
- `Lao`: Lao (Laoo).
- `Latin`: Latin (Latn).
- `Lepcha`: Lepcha (Lepc).
- `Limbu`: Limbu (Limb).
- `LinearA`: Linear A (Lina).
- `LinearB`: Linear B (Linb).
- `Lisu`: Lisu (Lisu).
- `Lycian`: Lycian (Lyci).
- `Lydian`: Lydian (Lydi).
- `Mahajani`: Mahajani (Mahj).
- `Makasar`: Makasar (Maka).
- `Malayalam`: Malayalam (Mlym).
- `Mandaic`: Mandaic (Mand).
- `Manichaean`: Manichaean (Mani).
- `Marchen`: Marchen (Marc).
- `MasaramGondi`: Masaram Gondi (Gonm).
- `Medefaidrin`: Medefaidrin (Medf).
- `MeeteiMayek`: Meetei Mayek (Mtei).
- `MendeKikakui`: Mende Kikakui (Mend).
- `MeroiticCursive`: Meroitic Cursive (Merc).
- `MeroiticHieroglyphs`: Meroitic Hieroglyphs (Mero).
- `Miao`: Miao (Plrd).
- `Modi`: Modi (Modi).
- `Mongolian`: Mongolian (Mong).
- `Mro`: Mro (Mroo).
- `Multani`: Multani (Mult).
- `Myanmar`: Myanmar (Mymr).
- `Nabataean`: Nabataean (Nbat).
- `NagMundari`: Nag Mundari (Nagm).
- `Nandinagari`: Nandinagari (Nand).
- `NewTaiLue`: New Tai Lue (Talu).
- `Newa`: Newa (Newa).
- `Nko`: Nko (Nkoo).
- `Nushu`: Nushu (Nshu).
- `NyiakengPuachueHmong`: Nyiakeng Puachue Hmong (Hmnp).
- `Ogham`: Ogham (Ogam).
- `OlChiki`: Ol Chiki (Olck).
- `OlOnal`: Ol Onal (Onao).
- `OldHungarian`: Old Hungarian (Hung).
- `OldItalic`: Old Italic (Ital).
- `OldNorthArabian`: Old North Arabian (Narb).
- `OldPermic`: Old Permic (Perm).
- `OldPersian`: Old Persian (Xpeo).
- `OldSogdian`: Old Sogdian (Sogo).
- `OldSouthArabian`: Old South Arabian (Sarb).
- `OldTurkic`: Old Turkic (Orkh).
- `OldUyghur`: Old Uyghur (Ougr).
- `Oriya`: Oriya (Orya).
- `Osage`: Osage (Osge).
- `Osmanya`: Osmanya (Osma).
- `PahawhHmong`: Pahawh Hmong (Hmng).
- `Palmyrene`: Palmyrene (Palm).
- `PauCinHau`: Pau Cin Hau (Pauc).
- `PhagsPa`: Phags Pa (Phag).
- `Phoenician`: Phoenician (Phnx).
- `ProtoCuneiform`: Proto Cuneiform (Pcun).
- `PsalterPahlavi`: Psalter Pahlavi (Phlp).
- `Rejang`: Rejang (Rjng).
- `Runic`: Runic (Runr).
- `Samaritan`: Samaritan (Samr).
- `Saurashtra`: Saurashtra (Saur).
- `Seal`: Seal (Seal).
- `Sharada`: Sharada (Shrd).
- `Shavian`: Shavian (Shaw).
- `Siddham`: Siddham (Sidd).
- `Sidetic`: Sidetic (Sidt).
- `SignWriting`: SignWriting (Sgnw).
- `Sinhala`: Sinhala (Sinh).
- `Sogdian`: Sogdian (Sogd).
- `SoraSompeng`: Sora Sompeng (Sora).
- `Soyombo`: Soyombo (Soyo).
- `Sundanese`: Sundanese (Sund).
- `Sunuwar`: Sunuwar (Sunu).
- `SylotiNagri`: Syloti Nagri (Sylo).
- `Syriac`: Syriac (Syrc).
- `Tagalog`: Tagalog (Tglg).
- `Tagbanwa`: Tagbanwa (Tagb).
- `TaiLe`: Tai Le (Tale).
- `TaiTham`: Tai Tham (Lana).
- `TaiViet`: Tai Viet (Tavt).
- `TaiYo`: Tai Yo (Tayo).
- `Takri`: Takri (Takr).
- `Tamil`: Tamil (Taml).
- `Tangsa`: Tangsa (Tnsa).
- `Tangut`: Tangut (Tang).
- `Telugu`: Telugu (Telu).
- `Thaana`: Thaana (Thaa).
- `Thai`: Thai (Thai).
- `Tibetan`: Tibetan (Tibt).
- `Tifinagh`: Tifinagh (Tfng).
- `Tirhuta`: Tirhuta (Tirh).
- `Todhri`: Todhri (Todr).
- `TolongSiki`: Tolong Siki (Tols).
- `Toto`: Toto (Toto).
- `TuluTigalari`: Tulu Tigalari (Tutg).
- `Ugaritic`: Ugaritic (Ugar).
- `Unknown`: Unknown (Zzzz).
- `Vai`: Vai (Vaii).
- `Vithkuqi`: Vithkuqi (Vith).
- `Wancho`: Wancho (Wcho).
- `WarangCiti`: Warang Citi (Wara).
- `Yezidi`: Yezidi (Yezi).
- `Yi`: Yi (Yiii).
- `ZanabazarSquare`: Zanabazar Square (Zanb).
