using System; using System.Collections.Generic; using Godot;
namespace HeliSim;

/// <summary>Paint schemes: the canopy artwork is repainted colour by colour, so shading and lettering stay.</summary>
public static class HeliPaint
{
    /// <summary>The artwork's own four colours per helicopter, as given in blender/build_heli.py: base, first, second, dark.</summary>
    static Color[] Own(string id) => id switch
    {
        "trex450" => P(.90f, .91f, .92f, .01f, .12f, .55f, .35f, .75f, .03f, .012f, .014f, .02f), "trex250" => P(.95f, .60f, .01f, .01f, .13f, .55f, .92f, .93f, .94f, .012f, .014f, .02f), "trex500" => P(.90f, .91f, .92f, .10f, .72f, .03f, .02f, .30f, .03f, .012f, .014f, .02f),
        "trex600" => P(.72f, .012f, .015f, .92f, .93f, .94f, .95f, .55f, .02f, .012f, .014f, .02f), "trex800" => P(.020f, .023f, .030f, .96f, .62f, .01f, .90f, .91f, .92f, .006f, .007f, .010f), _ => P(.86f, .87f, .88f, .95f, .16f, .02f, 1f, .55f, .02f, .012f, .014f, .02f)
    };
    static Color[] P(params float[] v) { var c = new Color[4]; for (int i = 0; i < 4; i++) c[i] = new Color(v[i * 3], v[i * 3 + 1], v[i * 3 + 2]); return c; }
    public static readonly string[] Schemes = { "factory", "ember", "ocean", "lime", "magenta", "sand", "stealth", "sky", "violet" };
    static Color[] New(string s) => s switch
    {
        "ember" => P(.030f, .030f, .034f, .90f, .06f, .01f, 1f, .50f, .02f, .008f, .008f, .010f), "ocean" => P(.01f, .10f, .30f, .02f, .55f, .62f, .92f, .94f, .95f, .006f, .010f, .02f), "lime" => P(.42f, .80f, .02f, .02f, .03f, .03f, .92f, .93f, .92f, .008f, .010f, .008f), "magenta" => P(.90f, .90f, .92f, .80f, .01f, .25f, .10f, .02f, .30f, .012f, .010f, .02f),
        "sand" => P(.52f, .38f, .20f, .16f, .10f, .05f, .80f, .74f, .60f, .02f, .016f, .012f), "stealth" => P(.045f, .048f, .055f, .10f, .105f, .115f, .30f, .31f, .33f, .008f, .008f, .010f), "sky" => P(.90f, .91f, .92f, .12f, .45f, .88f, .02f, .10f, .40f, .012f, .014f, .02f), "violet" => P(.09f, .02f, .32f, .55f, .10f, .85f, .95f, .80f, .10f, .010f, .008f, .02f), _ => P(1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0)
    };
    public static readonly string[] LightSets = { "factory", "red and white", "blue and green", "gold", "ice", "all pink" };
    public static (Color, Color)? Leds(string s) => s switch { "red and white" => (new(1f, .04f, .03f), new(.9f, .92f, 1f)), "blue and green" => (new(.04f, .25f, 1f), new(.06f, 1f, .20f)), "gold" => (new(1f, .62f, .06f), new(1f, .30f, .02f)), "ice" => (new(.75f, .88f, 1f), new(.10f, .55f, 1f)), "all pink" => (new(1f, .06f, .45f), new(1f, .25f, .70f)), _ => null };
    public static string Name(string s) => s == "factory" ? "As sold" : char.ToUpper(s[0]) + s[1..];
    public static string Step(string[] all, string now, int d) => all[((Math.Max(0, Array.IndexOf(all, now)) + d) % all.Length + all.Length) % all.Length];
    public static Color? Trim(string scheme) => Array.IndexOf(Schemes, scheme) <= 0 ? null : New(scheme)[1]; public static Color? Tip(string scheme) => Array.IndexOf(Schemes, scheme) <= 0 ? null : New(scheme)[scheme == "stealth" ? 2 : 1].Lerp(New(scheme)[2], scheme is "ember" ? .5f : 0);

    static readonly Dictionary<string, ImageTexture> done = new();
    /// <summary>Every pixel lies between two of the old colours; put it at the same place between the new ones.</summary>
    public static Texture2D Repaint(Texture2D art, string heli, string scheme)
    {
        string key = $"{heli}|{scheme}|{art.GetWidth()}"; if (done.TryGetValue(key, out var t)) return t; if (Array.IndexOf(Schemes, scheme) <= 0) return art;
        var img = art.GetImage(); if (img.IsCompressed()) img.Decompress(); img.ClearMipmaps(); img.Convert(Image.Format.Rgb8); var d = img.GetData(); Color[] a = Own(heli), b = New(scheme); var lin = new float[256]; for (int i = 0; i < 256; i++) lin[i] = new Color(i / 255f, 0, 0).SrgbToLinear().R; var srgb = new byte[1025]; for (int i = 0; i <= 1024; i++) srgb[i] = (byte)Math.Round(new Color(i / 1024f, 0, 0).LinearToSrgb().R * 255);
        int width = img.GetWidth(), height = img.GetHeight(); var cache = new Dictionary<int, int>();
        for (int p = 0; p < width * height; p++)
        {
            int o = p * 3, k = d[o] << 16 | d[o + 1] << 8 | d[o + 2]; if (!cache.TryGetValue(k, out int n))
            {
                float r = lin[d[o]], g = lin[d[o + 1]], bl = lin[d[o + 2]], best = 1e9f; Color c = default; for (int i = 0; i < 4; i++) for (int j = i + 1; j < 4; j++) { float dr = a[j].R - a[i].R, dg = a[j].G - a[i].G, db = a[j].B - a[i].B, u = Math.Clamp(((r - a[i].R) * dr + (g - a[i].G) * dg + (bl - a[i].B) * db) / (dr * dr + dg * dg + db * db), 0, 1), er = r - a[i].R - dr * u, eg = g - a[i].G - dg * u, eb = bl - a[i].B - db * u, e = er * er + eg * eg + eb * eb; if (e < best) { best = e; c = b[i].Lerp(b[j], u); } }
                n = srgb[(int)(Math.Clamp(c.R, 0, 1) * 1024)] << 16 | srgb[(int)(Math.Clamp(c.G, 0, 1) * 1024)] << 8 | srgb[(int)(Math.Clamp(c.B, 0, 1) * 1024)]; cache[k] = n;
            }
            d[o] = (byte)(n >> 16); d[o + 1] = (byte)(n >> 8); d[o + 2] = (byte)n;
        }
        img.SetData(width, height, false, Image.Format.Rgb8, d); img.GenerateMipmaps(); return done[key] = ImageTexture.CreateFromImage(img);
    }
}
