Test fonts from https://github.com/googlefonts/color-fonts (commit e830e042b0e93fd5b0197a7fe9f0398f6d87f467),
Apache License 2.0 (LICENSE in this directory), unchanged:

- `test_glyphs-glyf_colr_1.ttf` ("COLRv1 Static Test Glyphs", `fonts/`): one glyph per COLR version 1 feature (every
  paint, gradient extend mode and composite mode), used to compare the Linux colour glyph painter with cairo.
- `noto_handwriting-sbix.ttf` (`fonts/`): Noto Emoji's writing hand as an sbix PNG strike.

Embedded in the test assembly (Fuju.Linux.Tests.csproj) and written to a temporary file when a test opens them.
