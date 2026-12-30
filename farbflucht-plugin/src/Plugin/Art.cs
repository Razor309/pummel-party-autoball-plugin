using System;
using System.Linq;
using System.Threading;
using Farbflucht.Core;
using UnityEngine;

namespace Farbflucht
{
    /// <summary>The computed pictures as textures. Computed once in the background after the start of the game, kept until it ends.
    /// If that fails, Get gives null and everything is drawn in plain colours: the race works without them.</summary>
    static class Art
    {
        public enum Pic { Bar, Field = Bar + 4, Sky = Field + 4, Far, Near, Skull, Cup, Star, Count }

        static readonly Picture[] Pictures = new Picture[(int)Pic.Count];
        static readonly Texture2D[] Textures = new Texture2D[(int)Pic.Count];
        static Thread _thread;

        public static void Prepare()
        {
            if (_thread != null) return;
            _thread = new Thread(() =>
            {
                try { for (int i = 0; i < Pictures.Length; i++) Pictures[i] = Compute((Pic)i); }
                catch (Exception e) { Plugin.Log.LogWarning("Bilder nicht berechnet, es bleibt bei glatten Farben: " + e); }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal };
            _thread.Start();
        }

        internal static Picture Compute(Pic p)
        {
            if (p < Pic.Field) return Core.Pictures.Bar(p - Pic.Bar);
            if (p < Pic.Sky) return Core.Pictures.Field(p - Pic.Field);
            switch (p)
            {
                case Pic.Sky: return Core.Pictures.SkyPicture();
                case Pic.Far: return Core.Pictures.FarPicture();
                case Pic.Near: return Core.Pictures.NearPicture();
                case Pic.Skull: return Core.Pictures.Skull();
                case Pic.Cup: return Core.Pictures.Cup();
                default: return Core.Pictures.Star();
            }
        }

        public static Texture2D Get(Pic pic, int hue = 0)
        {
            int i = (int)pic + hue; if (Textures[i] != null) return Textures[i];
            Prepare(); _thread.Join(); var p = Pictures[i]; if (p == null) return null;
            var px = new Color32[p.Width * p.Height]; for (int k = 0; k < px.Length; k++) px[k] = new Color32(p.Data[4 * k], p.Data[4 * k + 1], p.Data[4 * k + 2], p.Data[4 * k + 3]);
            bool turns = i < (int)Pic.Sky, sideways = i < (int)Pic.Skull;
            var t = new Texture2D(p.Width, p.Height, TextureFormat.RGBA32, true)
            {
                name = "Farbflucht " + pic + hue, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Trilinear, anisoLevel = 1,
                wrapModeU = sideways ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, wrapModeV = turns ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
            };
            t.SetPixels32(px); t.Apply(true, true); Pictures[i] = null;
            return Textures[i] = t;
        }
    }
}
