using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Dodgeball.Core
{
    /// <summary>
    /// The host tells everybody his numbers, because all machines have to compute the same flight. Everybody answers with Hello,
    /// so the host knows who has the plugin. The second byte is the version, as in every message, and always stays there.
    /// </summary>
    public static class Setup
    {
        const byte SetupKind = 100, HelloKind = 101;
        const float Most = 10000;

        /// In a fixed order. The order in the file is not guaranteed to be the same everywhere.
        static readonly FieldInfo[] Fields = typeof(Tuning).GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();

        public static byte[] Hello() => new[] { HelloKind, Wire.Version };

        public static byte[] Write(Tuning t)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(SetupKind); w.Write(Wire.Version);
                foreach (var f in Fields) w.Write(Convert.ToSingle(f.GetValue(t)));
                w.Flush();
                return ms.ToArray();
            }
        }

        public static bool IsSetup(byte[] d) => d != null && d.Length >= 2 && d[0] == SetupKind;
        public static bool IsHello(byte[] d) => d != null && d.Length == 2 && d[0] == HelloKind;
        public static bool SameVersion(byte[] d) => d != null && d.Length >= 2 && d[1] == Wire.Version;

        /// <summary>All or nothing: a broken message changes no value.</summary>
        public static bool TryRead(byte[] d, Tuning into)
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
