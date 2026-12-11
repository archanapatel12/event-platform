using System.Globalization;
using System.Text;
using EventPlatform.Data;
using Microsoft.EntityFrameworkCore;

namespace EventPlatform.Services;

public static class Slugs
{
    public static string Slugify(string? input)
    {
        var sb = new StringBuilder();
        var lastWasDash = false;
        foreach (var ch in (input ?? "").Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))
            {
                sb.Append(ch);
                lastWasDash = false;
            }
            else if (!lastWasDash && sb.Length > 0)
            {
                sb.Append('-');
                lastWasDash = true;
            }
        }
        var slug = sb.ToString().Trim('-');
        if (slug.Length > 60) slug = slug.Substring(0, 60).Trim('-');
        return slug.Length == 0 ? "event" : slug;
    }

    public static async Task<string> UniqueAsync(AppDbContext db, string baseText, int? ignoreEventId = null)
    {
        var baseSlug = Slugify(baseText);
        var candidate = baseSlug;
        var n = 2;
        while (await db.Events.AnyAsync(e => e.Slug == candidate && e.Id != ignoreEventId))
        {
            candidate = baseSlug + "-" + n;
            n++;
        }
        return candidate;
    }
}
