# Changelog

## 1.0.0 - 2026-12-21
- First release: version 4 (random) and version 7 (time-ordered, RFC 9562) UUIDs, 1 to 1000 at a time, made offline with the Windows secure random generator.
- Six output formats: lowercase, UPPERCASE, no hyphens, braces, urn:uuid: and Base64. Copy all, or save as a TXT file.
- Inspect box: reads any of those formats and shows version, variant and, for versions 1, 6 and 7, the embedded time in local time and UTC.
- Nil and Max values shown for reference. Follows the Windows light or dark mode setting.
