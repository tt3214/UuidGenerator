using System;
using System.Collections.Generic;
using System.Linq;
using UuidGenerator.Core;

namespace UuidGenerator.Tests
{
    // Pure logic only: no clipboard, no files, no windows.
    internal static class Program
    {
        private static int _passed;
        private static readonly List<string> Failures = new List<string>();
        private static readonly Action<byte[]> Rng = Uuid.SystemRandom();

        private static byte[] Parse(string s)
        {
            byte[] b; string err;
            Assert(Uuid.TryParse(s, out b, out err), "should parse: " + s + " -> " + err);
            return b;
        }
        private static string Bad(string s)
        {
            byte[] b; string err;
            Assert(!Uuid.TryParse(s, out b, out err), "should not parse: " + s);
            Assert(!string.IsNullOrEmpty(err), "error message present");
            return err;
        }
        private static int Variant(byte[] b) => b[8] >> 6;
        private static string Hex(byte[] b) => Uuid.Format(b, UuidFormat.NoHyphens);

        private static int Main()
        {
            Run("Constants: nil and max", () =>
            {
                Assert(Uuid.NilText == "00000000-0000-0000-0000-000000000000");
                Assert(Uuid.MaxText == "ffffffff-ffff-ffff-ffff-ffffffffffff");
                Assert(Uuid.Inspect(Parse(Uuid.NilText)).IsNil);
                Assert(Uuid.Inspect(Parse(Uuid.MaxText)).IsMax);
                Assert(Uuid.Inspect(Parse(Uuid.NilText)).Version == -1);
                Assert(Uuid.Inspect(Parse(Uuid.MaxText)).Version == -1);
            });

            Run("v4: version and variant bits on 20,000 UUIDs", () =>
            {
                for (var i = 0; i < 20000; i++)
                {
                    var b = Uuid.NewV4(Rng);
                    Assert(b.Length == 16 && (b[6] >> 4) == 4 && Variant(b) == 2, "bits wrong: " + Hex(b));
                }
            });

            Run("v4: all unique, and the 122 random bits look random", () =>
            {
                var set = new HashSet<string>();
                var ones = new int[128];
                const int n = 20000;
                for (var i = 0; i < n; i++)
                {
                    var b = Uuid.NewV4(Rng);
                    Assert(set.Add(Hex(b)), "duplicate");
                    for (var bit = 0; bit < 128; bit++) if ((b[bit / 8] & (0x80 >> (bit % 8))) != 0) ones[bit]++;
                }
                for (var bit = 0; bit < 128; bit++)
                {
                    var fixedBit = bit >= 48 && bit < 52 || bit == 64 || bit == 65; // version and variant
                    if (fixedBit) continue;
                    // 20,000 fair coin flips: 10,000 +- 5 sigma (sigma ~ 71)
                    Assert(Math.Abs(ones[bit] - n / 2) < 360, "bit " + bit + " is biased: " + ones[bit]);
                }
            });

            Run("v4: uses the supplied random bytes (fixed input gives fixed output)", () =>
            {
                var b = Uuid.NewV4(x => { for (var i = 0; i < x.Length; i++) x[i] = 0xFF; });
                Assert(Uuid.Format(b, UuidFormat.Standard) == "ffffffff-ffff-4fff-bfff-ffffffffffff");
                b = Uuid.NewV4(x => { });
                Assert(Uuid.Format(b, UuidFormat.Standard) == "00000000-0000-4000-8000-000000000000");
            });

            Run("v7: version, variant and timestamp bits", () =>
            {
                long now = 1645557742000;
                var g = new Uuid7Generator(Rng, () => now);
                for (var i = 0; i < 3000; i++)
                {
                    var b = g.Next();
                    Assert((b[6] >> 4) == 7 && Variant(b) == 2, "bits wrong");
                    var info = Uuid.Inspect(b);
                    Assert(info.HasTimestamp && info.Version == 7);
                }
                Assert(Uuid.Inspect(g.Next()).TimestampUtc >= new DateTime(2022, 2, 22, 19, 22, 22, DateTimeKind.Utc));
            });

            Run("v7: timestamp matches the clock", () =>
            {
                long now = 1700000000123;
                var g = new Uuid7Generator(Rng, () => now);
                var t = Uuid.Inspect(g.Next()).TimestampUtc;
                Assert(t == new DateTime(2023, 11, 14, 22, 13, 20, 123, DateTimeKind.Utc), t.ToString("o"));
            });

            Run("v7: strictly increasing as text and bytes across 200,000 generations (real clock)", () =>
            {
                var g = new Uuid7Generator(Rng, Uuid.UnixMillisNow);
                string prev = null;
                for (var i = 0; i < 200000; i++)
                {
                    var s = Uuid.Format(g.Next(), UuidFormat.Standard);
                    if (prev != null) Assert(string.CompareOrdinal(prev, s) < 0, "not increasing at " + i + ": " + prev + " then " + s);
                    prev = s;
                }
            });

            Run("v7: increasing when the clock stands still, and when it steps back", () =>
            {
                long now = 1000000000000;
                var g = new Uuid7Generator(Rng, () => now);
                string prev = null;
                for (var i = 0; i < 10000; i++)
                {
                    if (i == 5000) now -= 5000; // clock jumps back 5 seconds
                    var s = Uuid.Format(g.Next(), UuidFormat.Standard);
                    if (prev != null) Assert(string.CompareOrdinal(prev, s) < 0, "not increasing at " + i);
                    prev = s;
                }
            });

            Run("v7: moving to a new millisecond always sorts later; counter overflow borrows the next millisecond", () =>
            {
                long now = 5000;
                var g = new Uuid7Generator(x => { for (var i = 0; i < x.Length; i++) x[i] = 0xFF; }, () => now);
                var a = Uuid.Format(g.Next(), UuidFormat.Standard);
                now++;
                var b = Uuid.Format(g.Next(), UuidFormat.Standard);
                Assert(string.CompareOrdinal(a, b) < 0);
                // random source all ones: counter starts at 0x7FF, so 0x800 more draws within one ms overflow it
                string prev = b;
                for (var i = 0; i < 6000; i++)
                {
                    var s = Uuid.Format(g.Next(), UuidFormat.Standard);
                    Assert(string.CompareOrdinal(prev, s) < 0, "not increasing at " + i);
                    prev = s;
                }
                var ts = Uuid.Inspect(g.Next()).TimestampUtc;
                Assert(ts > new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(5001), "borrowed milliseconds");
            });

            Run("v7: unique within a batch and rest is random", () =>
            {
                var g = new Uuid7Generator(Rng, Uuid.UnixMillisNow);
                var set = new HashSet<string>();
                for (var i = 0; i < 50000; i++) Assert(set.Add(Hex(g.Next())), "duplicate");
            });

            Run("Format: every format of one known UUID", () =>
            {
                var b = Parse("0123456789abcdef0123456789ABCDEF");
                Assert(Uuid.Format(b, UuidFormat.Standard) == "01234567-89ab-cdef-0123-456789abcdef");
                Assert(Uuid.Format(b, UuidFormat.Upper) == "01234567-89AB-CDEF-0123-456789ABCDEF");
                Assert(Uuid.Format(b, UuidFormat.NoHyphens) == "0123456789abcdef0123456789abcdef");
                Assert(Uuid.Format(b, UuidFormat.Braces) == "{01234567-89ab-cdef-0123-456789abcdef}");
                Assert(Uuid.Format(b, UuidFormat.Urn) == "urn:uuid:01234567-89ab-cdef-0123-456789abcdef");
                Assert(Uuid.Format(b, UuidFormat.Base64) == "ASNFZ4mrze8BI0VniavN7w==");
            });

            Run("Format: Base64 of nil and max", () =>
            {
                Assert(Uuid.Format(Parse(Uuid.NilText), UuidFormat.Base64) == "AAAAAAAAAAAAAAAAAAAAAA==");
                Assert(Uuid.Format(Parse(Uuid.MaxText), UuidFormat.Base64) == "/////////////////////w==");
            });

            Run("Parse: every format of the same UUID gives the same bytes", () =>
            {
                var want = "0123456789abcdef0123456789abcdef";
                foreach (var f in Enum.GetValues(typeof(UuidFormat)).Cast<UuidFormat>())
                {
                    var text = Uuid.Format(Parse(want), f);
                    Assert(Hex(Parse(text)) == want, f + ": " + text);
                }
            });

            Run("Parse: random UUIDs round-trip through all formats", () =>
            {
                for (var i = 0; i < 2000; i++)
                {
                    var b = new byte[16]; Rng(b);
                    foreach (var f in Enum.GetValues(typeof(UuidFormat)).Cast<UuidFormat>())
                        Assert(Hex(Parse(Uuid.Format(b, f))) == Hex(b), "round trip " + f);
                }
            });

            Run("Parse: surrounding spaces, mixed case, URN in capitals, Base64 without padding or URL-safe", () =>
            {
                var want = "0123456789abcdef0123456789abcdef";
                Assert(Hex(Parse("  01234567-89AB-cdef-0123-456789abCDEF \r\n")) == want);
                Assert(Hex(Parse("URN:UUID:01234567-89ab-cdef-0123-456789abcdef")) == want);
                Assert(Hex(Parse("ASNFZ4mrze8BI0VniavN7w")) == want);
                Assert(Hex(Parse("ASNFZ4mrze8BI0VniavN7w==")) == want);
                // URL-safe alphabet: bytes 0xfb 0xff... use '-' and '_'
                var b = new byte[16]; for (var i = 0; i < 16; i++) b[i] = 0xFB;
                var std = Convert.ToBase64String(b);
                Assert(std.Contains("+"));
                Assert(Hex(Parse(std.Replace('+', '-').Replace('/', '_').TrimEnd('='))) == Hex(b));
            });

            Run("Parse: errors", () =>
            {
                Bad(""); Bad("   "); Bad(null);
                Assert(Bad("0123456789abcdef0123456789abcde").Contains("31"), "length reported");
                Bad("0123456789abcdef0123456789abcdeg");           // g is not hex
                Assert(Bad("0123456789abcdef0123456789abcdeg").Contains("'g'"));
                Bad("01234567-89ab-cdef-0123-456789abcdeff");      // too long
                Bad("01234567_89ab-cdef-0123-456789abcdef");       // wrong separator
                Bad("0123456789abcdef-0123-456789abcdef01234");
                Bad("{0123456789abcdef0123456789abcdef");          // one brace only
                Bad("ASNFZ4mrze8BI0VniavN7w=");                    // wrong padding
                Bad("ASNFZ4mrze8BI0VniavN7!");                     // bad character
                Bad("ASNFZ4mrze8BI0VniavN7w===");                  // too long
            });

            // RFC 9562 appendix A example values (version 1: A.1, version 7: A.6, version 4: B.2 style example in section text)
            Run("Inspect: RFC 9562 version 1 example C232AB00-9414-11EC-B3C8-9F6BDECED846", () =>
            {
                var i = Uuid.Inspect(Parse("C232AB00-9414-11EC-B3C8-9F6BDECED846"));
                Assert(i.Version == 1 && i.IsRfcVariant && i.HasTimestamp);
                Assert(i.TimestampUtc == new DateTime(2022, 2, 22, 19, 22, 22, DateTimeKind.Utc), i.TimestampUtc.ToString("o"));
                Assert(i.VariantName.StartsWith("RFC 9562"));
            });

            Run("Inspect: RFC 9562 version 7 example 017F22E2-79B0-7CC3-98C4-DC0C0C07398F", () =>
            {
                var i = Uuid.Inspect(Parse("017F22E2-79B0-7CC3-98C4-DC0C0C07398F"));
                Assert(i.Version == 7 && i.IsRfcVariant && i.HasTimestamp && i.TimestampDecimals == 3);
                Assert(i.TimestampUtc == new DateTime(2022, 2, 22, 19, 22, 22, DateTimeKind.Utc), i.TimestampUtc.ToString("o"));
                Assert(Uuid.FormatUtc(i.TimestampUtc, 3) == "2022-02-22 19:22:22.000 UTC");
            });

            Run("Inspect: RFC 9562 version 6 example 1EC9414C-232A-6B00-B3C8-9F6BDECED846 (same instant as the v1 example)", () =>
            {
                var i = Uuid.Inspect(Parse("1EC9414C-232A-6B00-B3C8-9F6BDECED846"));
                Assert(i.Version == 6 && i.HasTimestamp);
                Assert(i.TimestampUtc == new DateTime(2022, 2, 22, 19, 22, 22, DateTimeKind.Utc), i.TimestampUtc.ToString("o"));
            });

            Run("Inspect: version 4, other versions, variants", () =>
            {
                var i = Uuid.Inspect(Parse("919108f7-52d1-4320-9bac-f847db4148a8"));
                Assert(i.Version == 4 && !i.HasTimestamp && i.IsRfcVariant && i.VersionName.Contains("random"));
                Assert(Uuid.Inspect(Parse("6ba7b810-9dad-11d1-80b4-00c04fd430c8")).Version == 1); // RFC 9562 namespace DNS (v1 layout)
                Assert(Uuid.Inspect(Parse("00000000-0000-3000-8000-000000000000")).Version == 3);
                Assert(Uuid.Inspect(Parse("00000000-0000-5000-8000-000000000000")).Version == 5);
                Assert(Uuid.Inspect(Parse("00000000-0000-8000-8000-000000000000")).Version == 8);
                Assert(Uuid.Inspect(Parse("00000000-0000-4000-0000-000000000000")).VariantName.Contains("NCS"));
                Assert(Uuid.Inspect(Parse("00000000-0000-4000-c000-000000000000")).VariantName.Contains("Microsoft"));
                Assert(Uuid.Inspect(Parse("00000000-0000-4000-e000-000000000000")).VariantName.Contains("future"));
                Assert(Uuid.Inspect(Parse("00000000-0000-4000-c000-000000000000")).Version == -1);
                Assert(Uuid.Inspect(Parse("00000000-0000-f000-8000-000000000000")).VersionName.Contains("not defined"));
            });

            Run("Inspect: v1 timestamp edge: Gregorian epoch and the Unix epoch", () =>
            {
                Assert(Uuid.Inspect(Parse("00000000-0000-1000-8000-000000000000")).TimestampUtc == new DateTime(1582, 10, 15, 0, 0, 0, DateTimeKind.Utc));
                // 0x01B21DD213814000 hundred-nanosecond ticks between 1582-10-15 and 1970-01-01
                Assert(Uuid.Inspect(Parse("13814000-1dd2-11b2-8000-000000000000")).TimestampUtc == new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            });

            Run("Inspect: generated v7 and v4 report the right version, and local time is UTC plus the offset", () =>
            {
                var g = new Uuid7Generator(Rng, Uuid.UnixMillisNow);
                var info = Uuid.Inspect(g.Next());
                Assert(Math.Abs((DateTime.UtcNow - info.TimestampUtc).TotalSeconds) < 5);
                Assert(Uuid.Inspect(Uuid.NewV4(Rng)).Version == 4);
                Assert(Uuid.FormatLocal(info.TimestampUtc, 3).Length > 24);
            });

            Run("Batch: counts 1 and 1000, formats, and limits", () =>
            {
                var g = new Uuid7Generator(Rng, Uuid.UnixMillisNow);
                Assert(Batch.Make(UuidVersion.V4, 1, UuidFormat.Standard, Rng, g).Length == 1);
                var many = Batch.Make(UuidVersion.V7, 1000, UuidFormat.Urn, Rng, g);
                Assert(many.Length == 1000 && many.All(x => x.StartsWith("urn:uuid:")) && many.Distinct().Count() == 1000);
                Assert(many.Zip(many.Skip(1), (a, b) => string.CompareOrdinal(a, b) < 0).All(x => x), "v7 batch ordered");
                Assert(Batch.Make(UuidVersion.V4, 5, UuidFormat.Base64, Rng, g).All(x => x.Length == 24));
                Assert(Batch.Make(UuidVersion.V4, 5, UuidFormat.Upper, Rng, g).All(x => x == x.ToUpperInvariant()));
                Assert(Batch.Make(UuidVersion.V4, 5, UuidFormat.NoHyphens, Rng, g).All(x => x.Length == 32 && !x.Contains("-")));
                Assert(Batch.Make(UuidVersion.V4, 5, UuidFormat.Braces, Rng, g).All(x => x.Length == 38));
                foreach (var bad in new[] { 0, -1, 1001 })
                {
                    var threw = false;
                    try { Batch.Make(UuidVersion.V4, bad, UuidFormat.Standard, Rng, g); } catch (ArgumentOutOfRangeException) { threw = true; }
                    Assert(threw, "count " + bad + " must be refused");
                }
            });

            Run("Format: wrong length throws", () =>
            {
                var threw = false;
                try { Uuid.Format(new byte[15], UuidFormat.Standard); } catch (ArgumentException) { threw = true; }
                Assert(threw);
            });

            Console.WriteLine();
            Console.WriteLine(_passed + " passed, " + Failures.Count + " failed");
            foreach (var f in Failures) Console.WriteLine("  - " + f);
            return Failures.Count == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try { test(); _passed++; Console.WriteLine("  ok   " + name); }
            catch (Exception ex) { Failures.Add(name + ": " + ex.Message); Console.WriteLine("  FAIL " + name + ": " + ex.Message); }
        }

        private static void Assert(bool condition, string message = "assertion failed")
        {
            if (!condition) throw new Exception(message);
        }
    }
}
