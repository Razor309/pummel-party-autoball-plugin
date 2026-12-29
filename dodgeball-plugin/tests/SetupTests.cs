using System;
using System.Linq;
using System.Reflection;
using Dodgeball.Core;

/// Camera and settings: what the plugin needs, but can be checked without the game.
static partial class Tests
{
    /// How high something at p appears, -1 is the lower and 1 the upper edge of the picture.
    static float OnScreen(Vec3 cam, Vec3 aim, Vec3 p)
    {
        var right = new Vec3(aim.Z, 0, -aim.X).NormalizedOr(V(1, 0, 0)); var up = new Vec3(aim.Y * right.Z, aim.Z * right.X - aim.X * right.Z, -aim.Y * right.X); var way = p - cam;
        return Vec3.Dot(way, up) / Vec3.Dot(way, aim) / (float)Math.Tan(T.CameraView / 2 * Math.PI / 180);
    }

    static void CameraPicture()
    {
        var a = Shoulder.Aim(90, 0); Near(a.X, 1, 0.001f, "Blick nach Osten"); a = Shoulder.Aim(0, 0); Near(a.Z, 1, 0.001f, "Blick nach Norden"); a = Shoulder.Aim(0, -80); Check(a.Y > 0.95f, "negativer Winkel schaut nach oben"); Near(a.Length, 1, 0.001f, "Laenge der Blickrichtung");
        var feet = V(0, 0, 0); a = Shoulder.Aim(30, 0); var cam = Shoulder.Place(feet, a, Hall, T);
        float head = OnScreen(cam, a, V(0, 1.75f, 0)), foot = OnScreen(cam, a, feet);
        Near((head - foot) / 2, 178f / 1080, 0.01f, "Figur im Bild (V1: 178 von 1080)"); Check(head < 0 && head > -0.1f, "Fadenkreuz nicht knapp ueber dem Kopf: " + head);
        foreach (float yaw in new[] { 0f, 133, 250 }) foreach (float pitch in new[] { -85f, -30, 0, 20 }) { a = Shoulder.Aim(yaw, pitch); cam = Shoulder.Place(feet, a, Hall, T); var middle = V(0, T.CameraHeight, 0) - cam; Check(middle.Length < 0.01f || Vec3.Dot(middle.NormalizedOr(a), a) > 0.999f, "Kamera schaut nicht in Zielrichtung"); }
    }

    static void CameraInside()
    {
        var rnd = new Random(4); float least = 99;
        for (int i = 0; i < 20000; i++)
        {
            double w = rnd.NextDouble() * 2 * Math.PI; float r = 19.4f * (float)rnd.NextDouble(); var feet = V(r * (float)Math.Cos(w), (float)rnd.NextDouble() * 2, r * (float)Math.Sin(w));
            var cam = Shoulder.Place(feet, Shoulder.Aim(rnd.Next(360), rnd.Next(-85, 86)), Hall, T); Check(Hall.Inside(cam, -0.25f), $"Kamera in der Wand: Figur {feet}, Kamera {cam}"); if (r < 1 && cam.Y > 1) least = Math.Min(least, (cam - feet).Length);
        }
        // At the start of a round the figures fall in through portals from far above.
        foreach (float y in new[] { 9f, 11, 13, 30 }) foreach (float pitch in new[] { -60f, 0, 60 }) { var high = Shoulder.Place(V(15, y, 0), Shoulder.Aim(270, pitch), Hall, T); Check(Hall.Inside(high, -0.25f), $"Kamera ueber der Decke: Figur in {y}, Kamera {high}"); }
        var a = Shoulder.Aim(90, 0); Near((Shoulder.Place(V(-18, 0, 0), a, Hall, T) - V(-18, T.CameraHeight, 0)).Length, 2.7f, 0.1f, "Ruecken zur Wand"); Near((Shoulder.Place(V(0, 0, 0), a, Hall, T) - V(0, T.CameraHeight, 0)).Length, T.CameraDistance, 0.01f, "Abstand in der Mitte");
    }

    static FieldInfo[] Values => typeof(Tuning).GetFields(BindingFlags.Public | BindingFlags.Instance);

    static void SetupMessage()
    {
        var host = new Tuning(); float x = 0.5f; foreach (var f in Values) { x += 0.25f; if (f.FieldType == typeof(int)) f.SetValue(host, (int)x + 2); else f.SetValue(host, x); }
        var guest = new Tuning(); var d = Setup.Write(host);
        Check(Setup.IsSetup(d) && !Setup.IsHello(d) && Setup.SameVersion(d), "Einstellungen nicht erkannt"); Check(Setup.TryRead(d, guest), "Einstellungen nicht lesbar");
        foreach (var f in Values) Check(Equals(f.GetValue(host), f.GetValue(guest)), f.Name + " kommt nicht an"); Check(Values.Length > 25, "Werte fehlen"); Check(d.Length < 400, "Nachricht zu gross: " + d.Length);
        var h = Setup.Hello(); Check(Setup.IsHello(h) && !Setup.IsSetup(h) && Setup.SameVersion(h), "Gruss nicht erkannt"); Check(!Wire.TryRead(d, out _) && !Wire.TryRead(h, out _), "wird mit einer Raketenmeldung verwechselt");
        var note = Wire.Write(new Note { Kind = Msg.Ping }); Check(!Setup.IsSetup(note) && !Setup.IsHello(note), "Raketenmeldung wird mit Einstellungen verwechselt");
    }

    static void SetupBroken()
    {
        var before = new Tuning(); var t = new Tuning(); var good = Setup.Write(before);
        void Refuse(byte[] d, string what) { Check(!Setup.TryRead(d, t), what + " angenommen"); foreach (var f in Values) Check(Equals(f.GetValue(before), f.GetValue(t)), what + " aendert " + f.Name); }
        Refuse(null, "nichts"); Refuse(new byte[0], "leer"); Refuse(good.Take(good.Length - 1).ToArray(), "zu kurz"); Refuse(good.Concat(new byte[1]).ToArray(), "zu lang");
        var old = (byte[])good.Clone(); old[1]++; Refuse(old, "andere Version"); Check(Setup.IsSetup(old) && !Setup.SameVersion(old), "andere Version nicht erkannt");
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, -1f, 1e6f }) for (int i = 0; i < Values.Length; i++) { var d = (byte[])good.Clone(); BitConverter.GetBytes(bad).CopyTo(d, 2 + 4 * i); Refuse(d, "Wert " + bad); }
    }
}
