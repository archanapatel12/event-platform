using EventPlatform.Data;
using EventPlatform.Models;

namespace EventPlatform.Services;

public static class LandingBuilder
{
    /// <summary>Builds the view model shared by the public page and the organizer's preview. Event must be loaded with WithAll().</summary>
    public static async Task<LandingVm> BuildAsync(AppDbContext db, Event ev, bool preview)
    {
        var seats = await SeatCalculator.LoadAsync(db, ev);
        return new LandingVm
        {
            Ev = ev,
            Seats = seats,
            IsPreview = preview,
            Sections = ev.Sections.OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToList(),
            Fields = ev.FormFields.OrderBy(f => f.SortOrder).ThenBy(f => f.Id).ToList(),
            Tickets = ev.TicketCategories.OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToList(),
            State = RegistrationRules.GetState(ev, seats, Clock.Now)
        };
    }
}
