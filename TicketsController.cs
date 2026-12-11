using EventPlatform.Data;
using EventPlatform.Models;
using EventPlatform.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPlatform.Controllers;

/// <summary>Ticket categories, capacity and the registration window.</summary>
public class TicketsController : OrgController
{
    public TicketsController(AppDbContext db) : base(db) { }

    [HttpGet]
    public async Task<IActionResult> Index(int id, int? editId)
    {
        var ev = await OwnedEvents.Include(e => e.TicketCategories).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();
        return View(await BuildVmAsync(ev, editId));
    }

    [HttpPost]
    public async Task<IActionResult> SaveSettings(int id, TicketSettingsForm form)
    {
        var ev = await OwnedEvents.Include(e => e.TicketCategories).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        var seats = await SeatCalculator.LoadAsync(Db, ev);
        if (form.MaxRegistrations.HasValue && form.MaxRegistrations.Value < seats.TotalRegistrations)
            ModelState.AddModelError("MaxRegistrations", "There are already " + seats.TotalRegistrations + " registrations. The limit can't be lower.");
        if (form.RegStart.HasValue && form.RegEnd.HasValue && form.RegEnd <= form.RegStart)
            ModelState.AddModelError("RegEnd", "Registration end must be after the start.");
        var eventEnd = ev.EventDate.Date.Add(ev.EndTime.ToTimeSpan());
        if (form.RegEnd.HasValue && form.RegEnd.Value > eventEnd)
            ModelState.AddModelError("RegEnd", "Registration can't end after the event ends (" + eventEnd.ToString("d MMM yyyy, h:mm tt") + ").");

        if (!ModelState.IsValid) return View("Index", await BuildVmAsync(ev, null));

        ev.MaxRegistrations = form.MaxRegistrations;
        ev.RegStart = form.RegStart;
        ev.RegEnd = form.RegEnd;
        await Db.SaveChangesAsync();

        TempData["Success"] = "Registration limits saved.";
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> SaveCategory(int id, TicketForm form)
    {
        var ev = await OwnedEvents.Include(e => e.TicketCategories).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        var name = (form.Name ?? "").Trim();
        if (ev.TicketCategories.Any(t => t.Id != form.Id && string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)))
            ModelState.AddModelError("Name", "You already have a category with this name.");

        TicketCategory? existing = null;
        if (form.Id.HasValue)
        {
            existing = ev.TicketCategories.FirstOrDefault(t => t.Id == form.Id.Value);
            if (existing == null) return NotFound();

            var used = await Db.Registrations.CountAsync(r => r.TicketCategoryId == existing.Id);
            if (form.Quantity < used)
                ModelState.AddModelError("Quantity", used + " people already registered for this category. Quantity can't be lower.");
        }

        if (!ModelState.IsValid)
        {
            var vm = await BuildVmAsync(ev, null);
            vm.Edit = form;
            return View("Index", vm);
        }

        if (existing == null)
        {
            ev.TicketCategories.Add(new TicketCategory
            {
                Name = name,
                Description = string.IsNullOrWhiteSpace(form.Description) ? null : form.Description.Trim(),
                Quantity = form.Quantity,
                SortOrder = ev.TicketCategories.Count == 0 ? 0 : ev.TicketCategories.Max(t => t.SortOrder) + 1
            });
        }
        else
        {
            existing.Name = name;
            existing.Description = string.IsNullOrWhiteSpace(form.Description) ? null : form.Description.Trim();
            existing.Quantity = form.Quantity;
        }

        await Db.SaveChangesAsync();
        TempData["Success"] = existing == null ? "Ticket category added." : "Ticket category updated.";
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteCategory(int id, int ticketId)
    {
        var ev = await OwnedEvents.Include(e => e.TicketCategories).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        var ticket = ev.TicketCategories.FirstOrDefault(t => t.Id == ticketId);
        if (ticket == null) return NotFound();

        if (await Db.Registrations.AnyAsync(r => r.TicketCategoryId == ticketId))
        {
            TempData["Error"] = "This category already has registrations, so it can't be deleted. Set its quantity to match instead.";
            return RedirectToAction(nameof(Index), new { id });
        }

        Db.TicketCategories.Remove(ticket);
        await Db.SaveChangesAsync();
        TempData["Success"] = "Ticket category removed.";
        return RedirectToAction(nameof(Index), new { id });
    }

    private async Task<TicketsVm> BuildVmAsync(Event ev, int? editId)
    {
        var seats = await SeatCalculator.LoadAsync(Db, ev);
        var tickets = ev.TicketCategories.OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToList();
        var edit = new TicketForm();
        var existing = editId.HasValue ? tickets.FirstOrDefault(t => t.Id == editId.Value) : null;
        if (existing != null)
            edit = new TicketForm { Id = existing.Id, Name = existing.Name, Description = existing.Description, Quantity = existing.Quantity };
        return new TicketsVm { Ev = ev, Seats = seats, Tickets = tickets, Edit = edit };
    }
}
