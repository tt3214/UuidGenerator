# UUID Generator: testing record

Only results that were actually observed are recorded here.

## Environment
| | |
|---|---|
| OS | Windows 11 Home 26H2 (build 26300) |
| Date | 2026-12-21 |

## Automated tests
`cd tests; dotnet run -c Release`: 24 passed, 0 failed.
- Version 4: version and variant bits on 20,000 UUIDs; all unique; each of the 122 free bits is balanced over 20,000 UUIDs (within 5 standard deviations); fixed random input gives the exact expected UUID.
- Version 7: version and variant bits; timestamp equals the clock (checked against a fixed clock); strictly increasing over 200,000 generations with the real clock, with a frozen clock, with a clock stepping back 5 seconds, and across counter overflow (random source forced to all ones); 50,000 unique.
- Formatting: all six formats of one known value (including Base64 `ASNFZ4mrze8BI0VniavN7w==`), Base64 of nil and max, wrong length refused.
- Parsing: every format round-trips (2,000 random UUIDs times 6 formats); spaces, mixed case, capital `URN:UUID:`, unpadded and URL-safe Base64; bad length, non-hex digit, wrong hyphen position, lone brace, bad Base64 padding and characters are refused with a message.
- Inspector on RFC 9562 example values: version 1 `C232AB00-9414-11EC-B3C8-9F6BDECED846` = 2022-02-22 19:22:22 UTC; version 7 `017F22E2-79B0-7CC3-98C4-DC0C0C07398F` = 2022-02-22 19:22:22.000 UTC; version 6 `1EC9414C-232A-6B00-B3C8-9F6BDECED846` = the same instant; a version 4 example; versions 3, 5, 8, undefined version; NCS, Microsoft and future variants; nil, max; Gregorian and Unix epoch edge values.
- Batch: counts 1 and 1000, formats, count 0, -1 and 1001 refused.

## Real app (2026-12-21, release exe)
- [x] Opens with 5 version 4 UUIDs. Light and dark screenshots viewed: no clipped text.
- [x] Count 1000 and Generate (driven earlier by mouse and keyboard automation, since stopped): 1000 lines, all unique.
- [x] Version 7 selected and Generate: 1000 lines, in sorted order, version digit 7.
- [x] Sample mode shows the RFC 9562 version 7 example as version 7, RFC 9562 variant, 2022-02-22 19:22:22.000 UTC.

## Not tested
- [ ] Copy and Save as TXT buttons in the real window (the clipboard was avoided on purpose; the file dialog was not driven).
- [ ] Typing into the Inspect box by hand in the real app, including the error message display (only the sample value was seen in the window; parsing and errors are covered by unit tests).
- [ ] The Format drop-down choices other than Standard, in the window.
- [ ] Windows 10. High DPI (150 % and above). Screen readers. Time zones other than the test PC's.
- [ ] All further UI flows: no more clicking or typing automation was run after it was stopped; only sample-mode screenshots were taken after that.
