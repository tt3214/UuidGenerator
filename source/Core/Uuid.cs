using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace UuidGenerator.Core
{
    public enum UuidFormat { Standard, Upper, NoHyphens, Braces, Urn, Base64 }

    public enum UuidVersion { V4, V7 }

    public sealed class UuidInfo
    {
        public bool IsNil, IsMax;
        public int Version;            // -1 when the variant has no version field
        public string VersionName;
        public string VariantName;
        public bool IsRfcVariant;
        public bool HasTimestamp;
        public DateTime TimestampUtc;  // valid when HasTimestamp
        public int TimestampDecimals;  // 3 for v7 (milliseconds), 7 for v1 and v6 (100 ns)
    }

    /// <summary>Creates, formats, parses and inspects 128-bit UUIDs (RFC 9562).</summary>
    public static class Uuid
    {
        public const int MaxCount = 1000;
        public const string NilText = "00000000-0000-0000-0000-000000000000";
        public const string MaxText = "ffffffff-ffff-ffff-ffff-ffffffffffff";

        private static readonly DateTime UnixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime GregorianEpoch = new DateTime(1582, 10, 15, 0, 0, 0, DateTimeKind.Utc);

        public static Action<byte[]> SystemRandom()
        {
            var rng = RandomNumberGenerator.Create();
            return b => { lock (rng) rng.GetBytes(b); };
        }

        public static long UnixMillisNow() => (long)(DateTime.UtcNow - UnixEpoch).TotalMilliseconds;

        /// <summary>Version 4: 122 random bits.</summary>
        public static byte[] NewV4(Action<byte[]> fill)
        {
            var b = new byte[16];
            fill(b);
            b[6] = (byte)((b[6] & 0x0F) | 0x40);
            b[8] = (byte)((b[8] & 0x3F) | 0x80);
            return b;
        }

        // ── formatting ──

        public static string Format(byte[] b, UuidFormat f)
        {
            if (b == null || b.Length != 16) throw new ArgumentException("A UUID is exactly 16 bytes.");
            if (f == UuidFormat.Base64) return Convert.ToBase64String(b);
            var hex = new StringBuilder(36);
            for (var i = 0; i < 16; i++)
            {
                if (f != UuidFormat.NoHyphens && (i == 4 || i == 6 || i == 8 || i == 10)) hex.Append('-');
                hex.Append(b[i].ToString("x2", CultureInfo.InvariantCulture));
            }
            var s = hex.ToString();
            switch (f)
            {
                case UuidFormat.Upper: return s.ToUpperInvariant();
                case UuidFormat.Braces: return "{" + s + "}";
                case UuidFormat.Urn: return "urn:uuid:" + s;
                default: return s;
            }
        }

        // ── parsing ──

        /// <summary>Accepts standard (any case), no hyphens, {braces}, urn:uuid:, and Base64 (22 or 24 characters, also URL-safe).</summary>
        public static bool TryParse(string text, out byte[] bytes, out string error)
        {
            bytes = null;
            error = null;
            var s = (text ?? "").Trim();
            if (s.Length == 0) { error = "Nothing to inspect yet."; return false; }

            if (s.StartsWith("urn:uuid:", StringComparison.OrdinalIgnoreCase)) s = s.Substring(9);
            else if (s.Length >= 2 && s[0] == '{' && s[s.Length - 1] == '}') s = s.Substring(1, s.Length - 2);

            if (s.Length == 36)
            {
                if (s[8] != '-' || s[13] != '-' || s[18] != '-' || s[23] != '-')
                { error = "A UUID with hyphens has them after characters 8, 13, 18 and 23."; return false; }
                s = s.Replace("-", "");
            }
            if (s.Length == 32) return TryHex(s, out bytes, out error);
            if (s.Length == 22 || s.Length == 24) return TryBase64(s, out bytes, out error);
            error = "That is " + s.Length + " characters. A UUID is 36 (with hyphens), 32 (without) or 22 to 24 (Base64).";
            return false;
        }

        private static bool TryHex(string s, out byte[] bytes, out string error)
        {
            bytes = null;
            error = null;
            var b = new byte[16];
            for (var i = 0; i < 32; i++)
            {
                var v = HexValue(s[i]);
                if (v < 0) { error = "Character '" + s[i] + "' is not a hexadecimal digit (0-9, a-f)."; return false; }
                b[i / 2] = (byte)(i % 2 == 0 ? v << 4 : b[i / 2] | v);
            }
            bytes = b;
            return true;
        }

        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        private static bool TryBase64(string s, out byte[] bytes, out string error)
        {
            bytes = null;
            error = null;
            var core = s.TrimEnd('=');
            if (core.Length != 22 || s.Length - core.Length != (s.Length == 24 ? 2 : 0))
            { error = "Base64 for 16 bytes is 22 characters, or 24 with == at the end."; return false; }
            foreach (var c in core)
                if (!(c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '+' || c == '/' || c == '-' || c == '_'))
                { error = "Character '" + c + "' is not allowed in Base64."; return false; }
            try { bytes = Convert.FromBase64String(core.Replace('-', '+').Replace('_', '/') + "=="); }
            catch (FormatException) { error = "That is not valid Base64."; return false; }
            return true;
        }

        // ── inspecting ──

        public static UuidInfo Inspect(byte[] b)
        {
            if (b == null || b.Length != 16) throw new ArgumentException("A UUID is exactly 16 bytes.");
            var info = new UuidInfo { Version = -1 };
            var allZero = true;
            var allOnes = true;
            foreach (var x in b) { if (x != 0) allZero = false; if (x != 0xFF) allOnes = false; }
            info.IsNil = allZero;
            info.IsMax = allOnes;

            int v8 = b[8];
            if ((v8 & 0x80) == 0) info.VariantName = "Reserved (NCS, backward compatibility)";
            else if ((v8 & 0xC0) == 0x80) { info.VariantName = "RFC 9562 (standard)"; info.IsRfcVariant = true; }
            else if ((v8 & 0xE0) == 0xC0) info.VariantName = "Reserved (Microsoft, backward compatibility)";
            else info.VariantName = "Reserved (future definition)";

            if (allZero) { info.VersionName = "Nil UUID (all zero bits)"; return info; }
            if (allOnes) { info.VersionName = "Max UUID (all one bits)"; return info; }
            if (!info.IsRfcVariant) { info.VersionName = "No version (not an RFC 9562 UUID)"; return info; }

            info.Version = b[6] >> 4;
            switch (info.Version)
            {
                case 1: info.VersionName = "Version 1 (time-based, Gregorian clock)"; break;
                case 2: info.VersionName = "Version 2 (DCE security)"; break;
                case 3: info.VersionName = "Version 3 (name-based, MD5)"; break;
                case 4: info.VersionName = "Version 4 (random)"; break;
                case 5: info.VersionName = "Version 5 (name-based, SHA-1)"; break;
                case 6: info.VersionName = "Version 6 (time-based, reordered)"; break;
                case 7: info.VersionName = "Version 7 (Unix time, sortable)"; break;
                case 8: info.VersionName = "Version 8 (custom)"; break;
                default: info.VersionName = "Version " + info.Version + " (not defined)"; break;
            }

            if (info.Version == 7)
            {
                long ms = 0;
                for (var i = 0; i < 6; i++) ms = (ms << 8) | b[i];
                info.HasTimestamp = true;
                info.TimestampDecimals = 3;
                info.TimestampUtc = UnixEpoch.AddMilliseconds(ms);
            }
            else if (info.Version == 1 || info.Version == 6)
            {
                long low = ((long)b[0] << 24) | ((long)b[1] << 16) | ((long)b[2] << 8) | b[3];
                long mid = ((long)b[4] << 8) | b[5];
                long hi = (((long)b[6] & 0x0F) << 8) | b[7];
                long ticks = info.Version == 1
                    ? (hi << 48) | (mid << 32) | low
                    : (low << 28) | (mid << 12) | hi;
                info.HasTimestamp = true;
                info.TimestampDecimals = 7;
                info.TimestampUtc = GregorianEpoch.AddTicks(ticks); // UUID time counts 100 ns, the same as .NET ticks
            }
            return info;
        }

        public static string FormatUtc(DateTime utc, int decimals) =>
            utc.ToString("yyyy-MM-dd HH:mm:ss" + (decimals > 0 ? "." + new string('f', decimals) : ""), CultureInfo.InvariantCulture) + " UTC";

        public static string FormatLocal(DateTime utc, int decimals) =>
            utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss" + (decimals > 0 ? "." + new string('f', decimals) : "") + " zzz", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Version 7 UUIDs: 48-bit Unix milliseconds, then a 12-bit counter, then 62 random bits (RFC 9562 method 1).
    /// Within one millisecond (or if the clock stands still or steps back) the counter goes up, so every UUID this
    /// object makes sorts after the one before it.
    /// </summary>
    public sealed class Uuid7Generator
    {
        private readonly Action<byte[]> _fill;
        private readonly Func<long> _nowMs;
        private readonly object _lock = new object();
        private long _ms = -1;
        private int _counter;

        public Uuid7Generator(Action<byte[]> fill, Func<long> nowMs) { _fill = fill; _nowMs = nowMs; }

        public byte[] Next()
        {
            var b = new byte[16];
            lock (_lock)
            {
                var now = _nowMs();
                if (now > _ms) { _ms = now; _counter = FreshCounter(); }
                else
                {
                    _counter++;
                    if (_counter > 0xFFF) { _ms++; _counter = FreshCounter(); } // counter full: borrow the next millisecond
                }
                _fill(b);
                for (var i = 0; i < 6; i++) b[i] = (byte)(_ms >> (8 * (5 - i)));
                b[6] = (byte)(0x70 | (_counter >> 8));
                b[7] = (byte)(_counter & 0xFF);
                b[8] = (byte)((b[8] & 0x3F) | 0x80);
            }
            return b;
        }

        // Start below half the range so a burst inside one millisecond has room to count up.
        private int FreshCounter()
        {
            var r = new byte[2];
            _fill(r);
            return ((r[0] << 8) | r[1]) & 0x7FF;
        }
    }
}
