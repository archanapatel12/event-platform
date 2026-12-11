using EventPlatform.Data;
using EventPlatform.Models;
using EventPlatform.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPlatform.Controllers;

public class DashboardController : OrgController
{
    public DashboardController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index()
    {
        var orgId = OrgId;
        var today = Clock.Today;

        var vm = new DashboardVm { OrgName = User.Identity?.Name ?? "" };

        vm.TotalEvents = await OwnedEvents.CountAsync();
        // "Active" = published and not finished yet
        vm.ActiveEvents = await OwnedEvents.CountAsync(e => e.Status == EventStatus.Published && e.EventDate >= today);
        vm.TotalRegistrations = await Db.Registrations.CountAsync(r => r.Event.OrganizationId == orgId);

        vm.Upcoming = await OwnedEvents
            .Where(e => e.EventDate >= today && e.Status != EventStatus.Cancelled)
            .OrderBy(e => e.EventDate)
            .Take(6)
            .Select(e => new EventRow
            {
                Id = e.Id, Name = e.Name, Slug = e.Slug, Category = e.Category, Date = e.EventDate,
                Status = e.Status, BannerPath = e.BannerPath, Regs = e.Registrations.Count()
            })
            .ToListAsync();

        vm.Past = await OwnedEvents
            .Where(e => e.EventDate < today)
            .OrderByDescending(e => e.EventDate)
            .Take(6)
            .Select(e => new EventRow
            {
                Id = e.Id, Name = e.Name, Slug = e.Slug, Category = e.Category, Date = e.EventDate,
                Status = e.Status, BannerPath = e.BannerPath, Regs = e.Registrations.Count()
            })
            .ToListAsync();

        vm.Recent = await Db.Registrations
            .Where(r => r.Event.OrganizationId == orgId)
            .OrderByDescending(r => r.CreatedAt)
            .Take(8)
            .Select(r => new RecentRow
            {
                EventId = r.EventId, EventName = r.Event.Name, Name = r.Name, Email = r.Email,
                Ticket = r.TicketCategory.Name, CreatedAt = r.CreatedAt
            })
            .ToListAsync();

        return View(vm);
    }
}
