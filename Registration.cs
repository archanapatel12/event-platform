using EventPlatform.Data;
using EventPlatform.Models;
using Microsoft.EntityFrameworkCore;

namespace EventPlatform.Services;

public enum RegState { Open, NotPublished, NotStarted, Ended, Closed, SoldOut, Cancelled, NotReady }

public class SeatInfo
{
    public Dictionary<int, int> Used { get; set; } = new();
    public Dictionary<int, int> Remaining { get; set; } = new();
    public int TotalRegistrations { get; set; }
    public int? MaxRegistrations { get; set; }
    public int TotalRemaining { get; set; }
}

public static class SeatCalculator
{
    /// <summary>Counts registrations and works out remaining seats per category and overall. Needs ev.TicketCategories loaded.</summary>
    public static async Task<SeatInfo> LoadAsync(AppDbContext db, Event ev)
    {
        var counts = await db.Registrations
            .Where(r => r.EventId == ev.Id)
            .GroupBy(r => r.TicketCategoryId)
            .Select(g => new { CategoryId = g.Key, Count = g.Count() })
            .ToListAsync();

        var used = counts.ToDictionary(x => x.CategoryId, x => x.Count);
        var total = used.Values.Sum();
        int? overall = ev.MaxRegistrations.HasValue ? Math.Max(0, ev.MaxRegistrations.Value - total) : null;

        var remaining = new Dictionary<int, int>();
        foreach (var t in ev.TicketCategories)
        {
            used.TryGetValue(t.Id, out var u);
            var left = Math.Max(0, t.Quantity - u);
            if (overall.HasValue) left = Math.Min(left, overall.Value);
            remaining[t.Id] = left;
        }

        var sum = remaining.Values.Sum();
        return new SeatInfo
        {
            Used = used,
            Remaining = remaining,
            TotalRegistrations = total,
            MaxRegistrations = ev.MaxRegistrations,
            TotalRemaining = overall.HasValue ? Math.Min(sum, overall.Value) : sum
        };
    }
}

public static class RegistrationRules
{
    /// <summary>Single source of truth for "can people register right now?". Used by the public page and by the POST handler.</summary>
    public static RegState GetState(Event ev, SeatInfo seats, DateTime now)
    {
        if (ev.Status == EventStatus.Cancelled) return RegState.Cancelled;
        if (ev.Status == EventStatus.Draft) return RegState.NotPublished;
        if (ev.Status == EventStatus.Closed) return RegState.Closed;
        if (ev.TicketCategories.Count == 0) return RegState.NotReady;
        if (ev.RegStart.HasValue && now < ev.RegStart.Value) return RegState.NotStarted;
        if (ev.RegEnd.HasValue && now > ev.RegEnd.Value) return RegState.Ended;
        if (seats.TotalRemaining <= 0) return RegState.SoldOut;
        return RegState.Open;
    }

    public static string Message(RegState state, Event ev) => state switch
    {
        RegState.NotStarted => ev.RegStart.HasValue
            ? "Registration opens on " + ev.RegStart.Value.ToString("d MMM yyyy, h:mm tt") + "."
            : "Registration has not opened yet.",
        RegState.Ended => "Registration for this event has ended.",
        RegState.Closed => "Registration for this event is closed.",
        RegState.SoldOut => "This event is sold out.",
        RegState.Cancelled => "This event has been cancelled.",
        RegState.NotReady => "Registration is not available yet.",
        RegState.NotPublished => "This page is not published yet.",
        _ => ""
    };
}
