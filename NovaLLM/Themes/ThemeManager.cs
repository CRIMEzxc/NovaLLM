using System.Windows;
using System.Windows.Media;

namespace Nova.Themes;

/// <summary>A color theme. For a new theme, one new line in the ThemeManager.All list is enough.</summary>
public record Theme(string Name, string Side, string Back, string Panel, string Panel2, string Line, string Focus,
    string Text, string Dim, string Hot, string Accent1, string Accent2, string Accent3, string OnAccent, string Code)
{
    public Brush Preview { get; } = MakePreview(Back, Accent1, Accent2, Accent3);

    private static RadialGradientBrush MakePreview(params string[] c)
    {
        var b = new RadialGradientBrush { GradientOrigin = new Point(.35, .35), Center = new Point(.4, .4), RadiusX = .75, RadiusY = .75 };
        b.GradientStops.Add(new GradientStop(ThemeManager.Parse(c[1]), 0));
        b.GradientStops.Add(new GradientStop(ThemeManager.Parse(c[2]), .38));
        b.GradientStops.Add(new GradientStop(ThemeManager.Parse(c[3]), .68));
        b.GradientStops.Add(new GradientStop(ThemeManager.Parse(c[0]), 1));
        b.Freeze();
        return b;
    }
}

public static class ThemeManager
{
    public static Theme[] All { get; } =
    [
        //   name          sidebar    background box        box2       border     focus      text       dim        glow       color 1    color 2    color 3    button txt code
        new("Supernova",   "#0D0916", "#120D1E", "#1C152B", "#281E3A", "#32274A", "#7A62A3", "#F8F1E7", "#A99EBC", "#FFEBC4", "#FFAE57", "#FF5277", "#8E5CFF", "#1E0B1C", "#0A0712"),
        new("Nebula",      "#0A0B16", "#0F1120", "#181B2E", "#22263E", "#2C3150", "#5F69A8", "#ECEEFA", "#9AA0C0", "#E2FAFF", "#4FD8F7", "#6C7BFF", "#C05CFF", "#080B1C", "#080914"),
        new("Aurora",      "#061110", "#091817", "#102624", "#173430", "#20453F", "#4B8E80", "#EAF7F1", "#8FB4A8", "#F0FFDD", "#A4EC72", "#2FD0A2", "#3F8DFF", "#05201A", "#040D0C"),
        new("Red giant",   "#140807", "#1B0D0B", "#2A1513", "#3A1E1B", "#4C2925", "#96554B", "#FBEDE6", "#C49F95", "#FFE6CB", "#FF8F61", "#EE3C55", "#A8327E", "#260909", "#0F0605"),
        new("Eclipse",     "#0B0B0D", "#101013", "#1A1A1E", "#26262B", "#323238", "#75757F", "#F3F3F5", "#A0A0AA", "#FFFFFF", "#F4F4F6", "#B4B4BE", "#6C6C78", "#0E0E10", "#070708"),
        new("White dwarf", "#E8EBF5", "#F3F5FB", "#FFFFFF", "#E2E6F3", "#CDD3E6", "#7F8AB5", "#161A2C", "#59617E", "#FFFFFF", "#4F74FF", "#7B46F2", "#E2508C", "#FFFFFF", "#F6F7FC")
    ];

    public static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    /// <summary>Whether the theme is light (needed for the Windows title bar).</summary>
    public static bool IsLight { get; private set; }

    public static void Apply(string name)
    {
        var t = All.FirstOrDefault(x => x.Name == name) ?? All[0];
        var back = Parse(t.Back);
        IsLight = back.R + back.G + back.B > 380;
        var r = Application.Current.Resources;

        void Put(string key, string hex)
        {
            var c = Parse(hex);
            r[key + "Color"] = c;
            r[key + "Brush"] = Frozen(new SolidColorBrush(c));
        }
        Put("Side", t.Side); Put("Back", t.Back); Put("Panel", t.Panel); Put("Panel2", t.Panel2); Put("Line", t.Line);
        Put("Focus", t.Focus); Put("Text", t.Text); Put("Dim", t.Dim); Put("Hot", t.Hot); Put("OnAccent", t.OnAccent);
        Put("Accent1", t.Accent1); Put("Accent2", t.Accent2); Put("Accent3", t.Accent3); Put("Code", t.Code);
        Put("Red", IsLight ? "#C42847" : "#FF7B8E");
        Put("Green", IsLight ? "#178A4C" : "#6EE7A0");
        Put("Amber", IsLight ? "#B36A00" : "#FFC555");
        r["AccentGradient"] = Frozen(new LinearGradientBrush(
            [new GradientStop(Parse(t.Accent1), .1), new GradientStop(Parse(t.Accent2), 1)], new Point(0, 0), new Point(1, 1)));

        foreach (var (key, hex) in new[] { ("Cloud2Brush", t.Accent2), ("Cloud3Brush", t.Accent3) })
        {
            var c = Parse(hex);
            r[key] = Frozen(new RadialGradientBrush(
                [new GradientStop(c, 0), new GradientStop(Color.FromArgb(90, c.R, c.G, c.B), .5), new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1)]));
        }

        foreach (Window w in Application.Current.Windows) Services.TitleBar.Style(w);
    }

    private static Brush Frozen(Brush b) { b.Freeze(); return b; }
}
