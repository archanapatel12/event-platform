using EventPlatform.Data;
using EventPlatform.Models;
using EventPlatform.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPlatform.Controllers;

/// <summary>Landing page builder: theme, sections (add / edit / remove / reorder) and preview.</summary>
public class BuilderController : OrgController
{
    private readonly FileStorage _files;

    public BuilderController(AppDbContext db, FileStorage files) : base(db)
    {
        _files = files;
    }

    public async Task<IActionResult> Index(int id)
    {
        var ev = await OwnedEvents.Include(e => e.Sections).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();
        return View(new BuilderVm { Ev = ev, Sections = ev.Sections.OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToList() });
    }

    [HttpPost]
    public async Task<IActionResult> SaveTheme(int id, ThemeForm form)
    {
        var ev = await OwnedEvents.Include(e => e.Sections).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        if (!Themes.Templates.Contains(form.Template)) ModelState.AddModelError("Template", "Choose a valid template.");
        if (!Themes.IsHex(form.PrimaryColor)) ModelState.AddModelError("PrimaryColor", "Primary colour must look like #2B59FF.");
        if (!Themes.IsHex(form.BackgroundColor)) ModelState.AddModelError("BackgroundColor", "Background colour must look like #F7F8FB.");
        if (!Themes.Fonts.ContainsKey(form.FontFamily ?? "")) ModelState.AddModelError("FontFamily", "Choose a font from the list.");

        string? newBanner = null;
        if (ModelState.IsValid)
        {
            var banner = await _files.SaveImageAsync(form.BannerFile);
            if (banner.Error != null) ModelState.AddModelError("BannerFile", banner.Error);
            newBanner = banner.Path;
        }

        if (!ModelState.IsValid)
        {
            _files.Delete(newBanner);
            return View("Index", new BuilderVm { Ev = ev, Sections = ev.Sections.OrderBy(s => s.SortOrder).ToList() });
        }

        ev.Template = form.Template;
        ev.PrimaryColor = form.PrimaryColor;
        ev.BackgroundColor = form.BackgroundColor;
        ev.FontFamily = form.FontFamily!;
        ev.HeroHeading = string.IsNullOrWhiteSpace(form.HeroHeading) ? null : form.HeroHeading.Trim();
        ev.HeroSubheading = string.IsNullOrWhiteSpace(form.HeroSubheading) ? null : form.HeroSubheading.Trim();
        ev.Highlights = string.IsNullOrWhiteSpace(form.Highlights) ? null : form.Highlights.Trim();

        string? oldBanner = null;
        if (newBanner != null) { oldBanner = ev.BannerPath; ev.BannerPath = newBanner; }
        else if (form.RemoveBanner) { oldBanner = ev.BannerPath; ev.BannerPath = null; }

        await Db.SaveChangesAsync();
        _files.Delete(oldBanner);

        TempData["Success"] = "Page appearance saved.";
        return RedirectToAction(nameof(Index), new { id });
    }

    // ---------- Sections ----------
    [HttpPost]
    public async Task<IActionResult> AddSection(int id, SectionType type)
    {
        var ev = await OwnedEvents.Include(e => e.Sections).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();
        if (!Enum.IsDefined(typeof(SectionType), type)) return BadRequest();

        var section = new EventSection
        {
            Type = type,
            Title = SectionInfo.DefaultTitle(type),
            SortOrder = ev.Sections.Count == 0 ? 0 : ev.Sections.Max(s => s.SortOrder) + 1
        };
        ev.Sections.Add(section);
        await Db.SaveChangesAsync();
        return RedirectToAction(nameof(EditSection), new { id, sectionId = section.Id });
    }

    [HttpGet]
    public async Task<IActionResult> EditSection(int id, int sectionId)
    {
        var section = await FindSectionAsync(id, sectionId);
        if (section == null) return NotFound();
        return View(new EditSectionVm { Ev = section.Event, Section = section });
    }

    [HttpPost]
    public async Task<IActionResult> EditSection(int id, int sectionId, SectionForm form)
    {
        var section = await FindSectionAsync(id, sectionId);
        if (section == null) return NotFound();

        string? newImage = null;
        if (ModelState.IsValid)
        {
            var image = await _files.SaveImageAsync(form.Image);
            if (image.Error != null) ModelState.AddModelError("Image", image.Error);
            newImage = image.Path;
        }

        if (!ModelState.IsValid)
        {
            _files.Delete(newImage);
            return View(new EditSectionVm { Ev = section.Event, Section = section });
        }

        section.Title = form.Title.Trim();
        section.Content = string.IsNullOrWhiteSpace(form.Content) ? null : form.Content.Trim();
        section.IsVisible = form.IsVisible;

        string? oldImage = null;
        if (newImage != null) { oldImage = section.ImagePath; section.ImagePath = newImage; }
        else if (form.RemoveImage) { oldImage = section.ImagePath; section.ImagePath = null; }

        await Db.SaveChangesAsync();
        _files.Delete(oldImage);

        TempData["Success"] = "Section saved.";
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> MoveSection(int id, int sectionId, string dir)
    {
        var ev = await OwnedEvents.Include(e => e.Sections).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        var list = ev.Sections.OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToList();
        for (var i = 0; i < list.Count; i++) list[i].SortOrder = i; // normalise

        var index = list.FindIndex(s => s.Id == sectionId);
        if (index < 0) return NotFound();

        var target = dir == "up" ? index - 1 : index + 1;
        if (target >= 0 && target < list.Count)
        {
            var a = list[index].SortOrder;
            list[index].SortOrder = list[target].SortOrder;
            list[target].SortOrder = a;
        }

        await Db.SaveChangesAsync();
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteSection(int id, int sectionId)
    {
        var section = await FindSectionAsync(id, sectionId);
        if (section == null) return NotFound();

        var image = section.ImagePath;
        Db.EventSections.Remove(section);
        await Db.SaveChangesAsync();
        _files.Delete(image);

        TempData["Success"] = "Section removed.";
        return RedirectToAction(nameof(Index), new { id });
    }

    // ---------- Preview ----------
    public async Task<IActionResult> Preview(int id)
    {
        var ev = await OwnedEvents.WithAll().FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();
        var vm = await LandingBuilder.BuildAsync(Db, ev, preview: true);
        return View("~/Views/Public/Landing.cshtml", vm);
    }

    private Task<EventSection?> FindSectionAsync(int eventId, int sectionId)
    {
        var orgId = OrgId;
        return Db.EventSections
            .Include(s => s.Event)
            .FirstOrDefaultAsync(s => s.Id == sectionId && s.EventId == eventId && s.Event.OrganizationId == orgId);
    }
}
