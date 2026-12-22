using System;

namespace UuidGenerator.Core
{
    public static class Batch
    {
        public static string[] Make(UuidVersion version, int count, UuidFormat format, Action<byte[]> fill, Uuid7Generator v7)
        {
            if (count < 1 || count > Uuid.MaxCount) throw new ArgumentOutOfRangeException("count", "Count must be 1 to " + Uuid.MaxCount + ".");
            var lines = new string[count];
            for (var i = 0; i < count; i++)
                lines[i] = Uuid.Format(version == UuidVersion.V7 ? v7.Next() : Uuid.NewV4(fill), format);
            return lines;
        }
    }
}
