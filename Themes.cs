using System.Globalization;
using System.Text.RegularExpressions;
using EventPlatform.Models;

namespace EventPlatform.Services;

public static class Themes
{
    public static readonly Dictionary<string, (string Url, string Css)> Fonts = new()
    {
        ["Inter"] = ("https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&display=swap", "'Inter', system-ui, sans-serif"),
        ["Poppins"] = ("https://fonts.googleapis.com/css2?family=Poppins:wght@400;500;600;700&display=swap", "'Poppins', system-ui, sans-serif"),
        ["Space Grotesk"] = ("https://fonts.googleapis.com/css2?family=Space+Grotesk:wght@400;500;700&display=swap", "'Space Grotesk', system-ui, sans-serif"),
        ["Merriweather"] = ("https://fonts.googleapis.com/css2?family=Merriweather:wght@400;700&display=swap", "'Merriweather', Georgia, serif"),
        ["Playfair Display"] = ("https://fonts.googleapis.com/css2?family=Playfair+Display:wght@400;600;700&display=swap", "'Playfair Display', Georgia, serif"),
        ["Roboto Mono"] = ("https://fonts.googleapis.com/css2?family=Roboto+Mono:wght@400;500;700&display=swap", "'Roboto Mono', ui-monospace, monospace"),
    };

    public static readonly string[] Templates = { "classic", "modern" };

    public static readonly string[] Categories =
    {
        "Conference", "Workshop", "Hackathon", "Webinar", "Meetup", "Seminar", "Cultural", "Sports", "Networking", "Other"
    };

    public static (string Url, string Css) Font(string? name) =>
        name != null && Fonts.TryGetValue(name, out var f) ? f : Fonts["Inter"];

    public static bool IsHex(string? value) => value != null && Regex.IsMatch(value, "^#[0-9a-fA-F]{6}$");

    /// <summary>Only returns values that passed the hex check, so user input can never inject CSS.</summary>
    public static string Color(string? value, string fallback) => IsHex(value) ? value! : fallback;

    /// <summary>CSS custom properties for an event page. Every value is validated or whitelisted, so it is safe to print raw.</summary>
    public static string CssVars(Event ev)
    {
        var primary = Color(ev.PrimaryColor, "#2B59FF");
        var background = Color(ev.BackgroundColor, "#F7F8FB");
        return "--ev-primary:" + primary + ";--ev-primary-text:" + OnColor(primary) +
               ";--ev-bg:" + background + ";--ev-text:" + OnColor(background) +
               ";--ev-font:" + Font(ev.FontFamily).Css + ";";
    }

    /// <summary>Black or white text, whichever is readable on the given background.</summary>
    public static string OnColor(string hex)
    {
        if (!IsHex(hex)) return "#ffffff";
        var r = int.Parse(hex.Substring(1, 2), NumberStyles.HexNumber);
        var g = int.Parse(hex.Substring(3, 2), NumberStyles.HexNumber);
        var b = int.Parse(hex.Substring(5, 2), NumberStyles.HexNumber);
        var luminance = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
        return luminance > 0.62 ? "#111827" : "#ffffff";
    }
}

public static class ContentParser
{
    /// <summary>Splits multi-line content into rows of exactly <paramref name="cols"/> trimmed cells separated by '|'.</summary>
    public static List<string[]> Rows(string? content, int cols)
    {
        var rows = new List<string[]>();
        if (string.IsNullOrWhiteSpace(content)) return rows;
        foreach (var raw in content.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            var parts = line.Split('|', cols).Select(p => p.Trim()).ToList();
            while (parts.Count < cols) parts.Add("");
            rows.Add(parts.ToArray());
        }
        return rows;
    }

    public static List<string> Lines(string? content) =>
        string.IsNullOrWhiteSpace(content)
            ? new List<string>()
            : content.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();

    public static bool IsHttpUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}

public static class SectionInfo
{
    public static string DefaultTitle(SectionType type) => type switch
    {
        SectionType.About => "About the event",
        SectionType.Schedule => "Event schedule",
        SectionType.Speakers => "Speakers & guests",
        SectionType.Sponsors => "Sponsors",
        SectionType.Venue => "Venue details",
        SectionType.FAQ => "Frequently asked questions",
        SectionType.Contact => "Contact us",
        _ => type.ToString()
    };

    public static string Help(SectionType type) => type switch
    {
        SectionType.About => "Tell people what the event is about. Line breaks are kept.",
        SectionType.Schedule => "One session per line: time | title | details (details optional).",
        SectionType.Speakers => "One person per line: name | role | short bio (role and bio optional).",
        SectionType.Sponsors => "One sponsor per line: name | website (website optional, must start with https://).",
        SectionType.Venue => "Address, directions, parking or joining instructions. Leave empty to show the venue from the event details.",
        SectionType.FAQ => "One question per line: question | answer.",
        SectionType.Contact => "Leave empty to show the organizer name, email and phone from the event details.",
        _ => ""
    };

    public static string Placeholder(SectionType type) => type switch
    {
        SectionType.Schedule => "10:00 AM | Registration & coffee | Collect your badge\n11:00 AM | Keynote | Opening talk",
        SectionType.Speakers => "Asha Rao | CTO, ExampleCorp | Builds data platforms\nRahul Mehta | Founder, StartCo",
        SectionType.Sponsors => "Acme Inc | https://acme.example\nGlobex",
        SectionType.FAQ => "Is food provided? | Yes, lunch and snacks are included.\nCan I transfer my ticket? | Please contact the organizer.",
        _ => ""
    };
}

public record FieldPreset(string Label, FieldType Type, string? Options = null, int? Min = null, int? Max = null, bool Required = false);

public static class FieldPresets
{
    public static readonly List<FieldPreset> All = new()
    {
        new("Phone number", FieldType.Phone, null, null, null, true),
        new("College / University", FieldType.Text),
        new("Course / Branch", FieldType.Text),
        new("Year of study", FieldType.Dropdown, "1st year\n2nd year\n3rd year\n4th year\nPostgraduate\nOther"),
        new("Company", FieldType.Text),
        new("Designation", FieldType.Text),
        new("Age", FieldType.Number, null, 5, 120),
        new("Gender", FieldType.Radio, "Female\nMale\nOther\nPrefer not to say"),
        new("Address", FieldType.LongText),
    };
}
