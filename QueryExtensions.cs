using EventPlatform.Models;
using Microsoft.EntityFrameworkCore;

namespace EventPlatform.Services;

public static class QueryExtensions
{
    /// <summary>Loads everything needed to render an event's landing page.</summary>
    public static IQueryable<Event> WithAll(this IQueryable<Event> query) =>
        query.Include(e => e.Sections)
             .Include(e => e.FormFields)
             .Include(e => e.TicketCategories)
             .AsSplitQuery();
}
