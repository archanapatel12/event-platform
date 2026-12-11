using EventPlatform.Data;
using EventPlatform.Models;
using EventPlatform.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPlatform.Controllers;

public class EventsController : OrgController
{
    private readonly FileStorage _files;

    public EventsController(AppDbContext db, FileStorage files) : base(db)
    {
        _files = files;
    }

    public async Task<IActionResult> Index()
    {
        var rows = await OwnedEvents
            .OrderByDescending(e => e.EventDate)
            .Select(e => new EventRow
            {
                Id = e.Id, Name = e.Name, Slug = e.Slug, Category = e.Category, Date = e.EventDate,
                Status = e.Status, BannerPath = e.BannerPath, Regs = e.Registrations.Count()
            })
            .ToListAsync();
        return View(rows);
    }

    // ---------- Create ----------
    [HttpGet]
    public IActionResult Create()
    {
        return View(new EventFormVm
        {
            EventDate = Clock.Today.AddDays(14),
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(17, 0)
        });
    }

    [HttpPost]
    public async Task<IActionResult> Create(EventFormVm vm)
    {
        if (vm.EventDate.Year >= 2000 && vm.EventDate.Date < Clock.Today)
            ModelState.AddModelError(nameof(vm.EventDate), "The event date can't be in the past.");

        if (!ModelState.IsValid) return View(vm);

        var banner = await _files.SaveImageAsync(vm.BannerFile);
        var logo = await _files.SaveImageAsync(vm.LogoFile);
        if (banner.Error != null) ModelState.AddModelError(nameof(vm.BannerFile), banner.Error);
        if (logo.Error != null) ModelState.AddModelError(nameof(vm.LogoFile), logo.Error);
        if (!ModelState.IsValid)
        {
            _files.Delete(banner.Path);
            _files.Delete(logo.Path);
            return View(vm);
        }

        var ev = new Event
        {
            OrganizationId = OrgId,
            BannerPath = banner.Path,
            LogoPath = logo.Path,
            Status = EventStatus.Draft,
            Slug = await Slugs.UniqueAsync(Db, vm.Name + "-" + vm.EventDate.Year)
        };
        Apply(ev, vm);

        // Sensible starting point so the organizer can publish quickly.
        ev.Sections.Add(new EventSection { Type = SectionType.About, Title = SectionInfo.DefaultTitle(SectionType.About), Content = ev.Description, SortOrder = 0 });
        ev.Sections.Add(new EventSection { Type = SectionType.Venue, Title = SectionInfo.DefaultTitle(SectionType.Venue), SortOrder = 1 });
        ev.Sections.Add(new EventSection { Type = SectionType.Contact, Title = SectionInfo.DefaultTitle(SectionType.Contact), SortOrder = 2 });
        ev.FormFields.Add(new FormField { Label = "Phone number", FieldType = FieldType.Phone, IsRequired = true, SortOrder = 0 });
        ev.FormFields.Add(new FormField { Label = "College / Company", FieldType = FieldType.Text, IsRequired = false, SortOrder = 1 });
        ev.TicketCategories.Add(new TicketCategory { Name = "General", Description = "General admission", Quantity = 100, SortOrder = 0 });

        Db.Events.Add(ev);
        await Db.SaveChangesAsync();

        TempData["Success"] = "Event created. Now design the page, set up the form and tickets, then publish.";
        return RedirectToAction(nameof(Manage), new { id = ev.Id });
    }

    // ---------- Edit ----------
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var ev = await FindOwnedAsync(id);
        if (ev == null) return NotFound();
        return View(ToForm(ev));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, EventFormVm vm)
    {
        var ev = await FindOwnedAsync(id);
        if (ev == null) return NotFound();

        vm.IsEdit = true;
        vm.BannerPath = ev.BannerPath;
        vm.LogoPath = ev.LogoPath;

        var newSlug = (vm.Slug ?? "").Trim().ToLowerInvariant();
        if (newSlug.Length == 0) newSlug = ev.Slug;
        if (ModelState.IsValid && newSlug != ev.Slug && await Db.Events.AnyAsync(e => e.Slug == newSlug && e.Id != ev.Id))
            ModelState.AddModelError(nameof(vm.Slug), "That URL is already taken. Try another.");

        if (!ModelState.IsValid) return View(vm);

        var banner = await _files.SaveImageAsync(vm.BannerFile);
        var logo = await _files.SaveImageAsync(vm.LogoFile);
        if (banner.Error != null) ModelState.AddModelError(nameof(vm.BannerFile), banner.Error);
        if (logo.Error != null) ModelState.AddModelError(nameof(vm.LogoFile), logo.Error);
        if (!ModelState.IsValid)
        {
            _files.Delete(banner.Path);
            _files.Delete(logo.Path);
            return View(vm);
        }

        Apply(ev, vm);
        ev.Slug = newSlug;
        string? oldBanner = null, oldLogo = null;
        if (banner.Path != null) { oldBanner = ev.BannerPath; ev.BannerPath = banner.Path; }
        if (logo.Path != null) { oldLogo = ev.LogoPath; ev.LogoPath = logo.Path; }

        await Db.SaveChangesAsync();
        _files.Delete(oldBanner);
        _files.Delete(oldLogo);

        TempData["Success"] = "Event details saved.";
        return RedirectToAction(nameof(Manage), new { id });
    }

    // ---------- Manage (event hub + stats) ----------
    public async Task<IActionResult> Manage(int id)
    {
        var ev = await OwnedEvents.WithAll().FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        var seats = await SeatCalculator.LoadAsync(Db, ev);

        var start = Clock.Today.AddDays(-13);
        var stamps = await Db.Registrations
            .Where(r => r.EventId == id && r.CreatedAt >= start)
            .Select(r => r.CreatedAt)
            .ToListAsync();
        var days = Enumerable.Range(0, 14)
            .Select(i => start.AddDays(i))
            .Select(d => new DayCount(d, stamps.Count(s => s.Date == d)))
            .ToList();

        var vm = new ManageVm
        {
            Ev = ev,
            Seats = seats,
            State = RegistrationRules.GetState(ev, seats, Clock.Now),
            Days = days,
            SectionCount = ev.Sections.Count,
            FieldCount = ev.FormFields.Count,
            Categories = ev.TicketCategories.OrderBy(t => t.SortOrder).ThenBy(t => t.Id).Select(t => new CategoryRow
            {
                Id = t.Id,
                Name = t.Name,
                Quantity = t.Quantity,
                Used = seats.Used.GetValueOrDefault(t.Id),
                Remaining = seats.Remaining.GetValueOrDefault(t.Id)
            }).ToList()
        };
        return View(vm);
    }

    // ---------- Publish / unpublish / close / cancel ----------
    [HttpPost]
    public async Task<IActionResult> SetStatus(int id, string op)
    {
        var ev = await OwnedEvents.Include(e => e.TicketCategories).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        switch (op)
        {
            case "publish":
                if (ev.TicketCategories.Count == 0)
                {
                    TempData["Error"] = "Add at least one ticket category before publishing.";
                    return RedirectToAction(nameof(Manage), new { id });
                }
                ev.Status = EventStatus.Published;
                TempData["Success"] = "Event published. Anyone with the link can now register.";
                break;
            case "unpublish":
                ev.Status = EventStatus.Draft;
                TempData["Success"] = "Event unpublished. The public page is now hidden.";
                break;
            case "close":
                if (ev.Status == EventStatus.Published) ev.Status = EventStatus.Closed;
                TempData["Success"] = "Registrations closed. The page stays visible.";
                break;
            case "reopen":
                if (ev.Status == EventStatus.Closed) ev.Status = EventStatus.Published;
                else if (ev.Status == EventStatus.Cancelled) ev.Status = EventStatus.Draft;
                TempData["Success"] = "Event reopened.";
                break;
            case "cancel":
                ev.Status = EventStatus.Cancelled;
                TempData["Success"] = "Event cancelled. The page now shows a cancelled notice.";
                break;
            default:
                return BadRequest();
        }

        await Db.SaveChangesAsync();
        return RedirectToAction(nameof(Manage), new { id });
    }

    // ---------- Delete ----------
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var ev = await OwnedEvents.Include(e => e.Sections).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        var filesToRemove = new List<string?> { ev.BannerPath, ev.LogoPath };
        filesToRemove.AddRange(ev.Sections.Select(s => s.ImagePath));

        Db.Events.Remove(ev); // sections, fields, tickets and registrations are removed by cascade
        await Db.SaveChangesAsync();
        foreach (var f in filesToRemove) _files.Delete(f);

        TempData["Success"] = "Event deleted.";
        return RedirectToAction("Index", "Dashboard");
    }

    // ---------- helpers ----------
    private static void Apply(Event ev, EventFormVm vm)
    {
        ev.Name = vm.Name.Trim();
        ev.Description = vm.Description.Trim();
        ev.Category = Themes.Categories.Contains(vm.Category) ? vm.Category : "Other";
        ev.EventDate = vm.EventDate.Date;
        ev.StartTime = vm.StartTime;
        ev.EndTime = vm.EndTime;
        ev.IsOnline = vm.IsOnline;
        ev.Venue = string.IsNullOrWhiteSpace(vm.Venue) ? null : vm.Venue.Trim();
        ev.OnlineLink = string.IsNullOrWhiteSpace(vm.OnlineLink) ? null : vm.OnlineLink.Trim();
        ev.OrganizerName = vm.OrganizerName.Trim();
        ev.ContactEmail = vm.ContactEmail.Trim();
        ev.ContactPhone = string.IsNullOrWhiteSpace(vm.ContactPhone) ? null : vm.ContactPhone.Trim();
    }

    private static EventFormVm ToForm(Event ev) => new()
    {
        Name = ev.Name,
        Description = ev.Description,
        Category = ev.Category,
        Slug = ev.Slug,
        EventDate = ev.EventDate,
        StartTime = ev.StartTime,
        EndTime = ev.EndTime,
        IsOnline = ev.IsOnline,
        Venue = ev.Venue,
        OnlineLink = ev.OnlineLink,
        OrganizerName = ev.OrganizerName,
        ContactEmail = ev.ContactEmail,
        ContactPhone = ev.ContactPhone,
        BannerPath = ev.BannerPath,
        LogoPath = ev.LogoPath,
        IsEdit = true
    };
}
