using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace GunGame.Core
{
    /// <summary>
    /// Messages between the machines. The second byte is the version, as in every message, and always stays there.
    /// Setup: the host tells everybody his numbers. Hello: the answer, so the host knows who has the plugin.
    /// News: something happened. EmptyHand: "I live, but have no weapon".
    /// </summary>
    public static class Wire
    {
        public const byte Version = 2;
        const byte NewsKind = 1, EmptyKind = 2, SetupKind = 100, HelloKind = 101;
        const float Most = 10000;

        /// In a fixed order. The order in the file is not guaranteed to be the same everywhere.
        static readonly FieldInfo[] Fields = typeof(Tuning).GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();

        public static bool SameVersion(byte[] d) => d != null && d.Length >= 2 && d[1] == Version;
        static bool Is(byte[] d, byte kind) => d != null && d.Length >= 2 && d[0] == kind;
        public static bool IsSetup(byte[] d) => Is(d, SetupKind);
        public static bool IsHello(byte[] d) => Is(d, HelloKind) && d.Length == 2;
        public static byte[] Hello() => new[] { HelloKind, Version };

        public static byte[] EmptyHand(short player) => new[] { EmptyKind, Version, (byte)player, (byte)(player >> 8) };
        public static bool TryEmptyHand(byte[] d, out short player)
        {
            player = -1;
            if (!Is(d, EmptyKind) || !SameVersion(d) || d.Length != 4) return false;
            player = BitConverter.ToInt16(d, 2);
            return true;
        }

        public static byte[] News(Happened h) =>
            new[] { NewsKind, Version, (byte)h.What, (byte)h.By, (byte)(h.By >> 8), (byte)h.Player, (byte)(h.Player >> 8), (byte)h.Level };

        public static bool TryNews(byte[] d, out Happened h)
        {
            h = default;
            if (!Is(d, NewsKind) || !SameVersion(d) || d.Length != 8) return false;
            h = new Happened { What = (What)d[2], By = BitConverter.ToInt16(d, 3), Player = BitConverter.ToInt16(d, 5), Level = d[7] };
            return Enum.IsDefined(typeof(What), h.What) && h.Level >= 1 && h.Level <= Ladder.Top;
        }

        public static byte[] Setup(Tuning t)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(SetupKind); w.Write(Version);
                foreach (var f in Fields) w.Write(Convert.ToSingle(f.GetValue(t)));
                w.Flush();
                return ms.ToArray();
            }
        }

        /// <summary>All or nothing: a broken message changes no value.</summary>
        public static bool TrySetup(byte[] d, Tuning into)
        {
            if (!IsSetup(d) || !SameVersion(d) || d.Length != 2 + 4 * Fields.Length) return false;
            var values = new float[Fields.Length];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = BitConverter.ToSingle(d, 2 + 4 * i);
                if (!(values[i] >= 0 && values[i] <= Most)) return false;           // also refuses "not a number"
            }
            for (int i = 0; i < values.Length; i++) Fields[i].SetValue(into, Fields[i].FieldType == typeof(int) ? (object)(int)values[i] : values[i]);
            return true;
        }
    }
}
