using EventPlatform.Data;
using EventPlatform.Models;
using EventPlatform.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPlatform.Controllers;

/// <summary>Dynamic registration form builder. Full name and email are always collected; everything else is configurable here.</summary>
public class FormBuilderController : OrgController
{
    public FormBuilderController(AppDbContext db) : base(db) { }

    [HttpGet]
    public async Task<IActionResult> Index(int id, int? editId)
    {
        var ev = await OwnedEvents.Include(e => e.FormFields).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();
        return View(BuildVm(ev, editId));
    }

    [HttpPost]
    public async Task<IActionResult> Save(int id, FieldForm form)
    {
        var ev = await OwnedEvents.Include(e => e.FormFields).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        var isChoice = form.FieldType == FieldType.Dropdown || form.FieldType == FieldType.Radio || form.FieldType == FieldType.Checkbox;
        var isRange = form.FieldType == FieldType.Text || form.FieldType == FieldType.LongText || form.FieldType == FieldType.Number;

        string? options = null;
        if (isChoice)
        {
            var list = (form.Options ?? "")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct()
                .ToList();
            if (list.Count == 0) ModelState.AddModelError("Options", "Add at least one option (one per line).");
            else if (list.Count > 50) ModelState.AddModelError("Options", "Use at most 50 options.");
            else if (list.Any(o => o.Length > 100)) ModelState.AddModelError("Options", "Each option must be 100 characters or fewer.");
            options = string.Join("\n", list);
        }

        if (isRange && form.MinValue.HasValue && form.MaxValue.HasValue && form.MinValue > form.MaxValue)
            ModelState.AddModelError("MaxValue", "Maximum must be greater than or equal to minimum.");
        if (isRange && form.FieldType != FieldType.Number && form.MinValue < 0)
            ModelState.AddModelError("MinValue", "Length can't be negative.");

        if (!ModelState.IsValid)
        {
            return View("Index", new FormBuilderVm
            {
                Ev = ev,
                Fields = ev.FormFields.OrderBy(f => f.SortOrder).ThenBy(f => f.Id).ToList(),
                Edit = form
            });
        }

        FormField field;
        if (form.Id.HasValue)
        {
            var existing = ev.FormFields.FirstOrDefault(f => f.Id == form.Id.Value);
            if (existing == null) return NotFound();
            field = existing;
        }
        else
        {
            field = new FormField { SortOrder = ev.FormFields.Count == 0 ? 0 : ev.FormFields.Max(f => f.SortOrder) + 1 };
            ev.FormFields.Add(field);
        }

        field.Label = form.Label.Trim();
        field.FieldType = form.FieldType;
        field.IsRequired = form.IsRequired;
        field.Options = options;
        field.MinValue = isRange ? form.MinValue : null;
        field.MaxValue = isRange ? form.MaxValue : null;

        await Db.SaveChangesAsync();
        TempData["Success"] = form.Id.HasValue ? "Field updated." : "Field added.";
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> AddPreset(int id, int preset)
    {
        var ev = await OwnedEvents.Include(e => e.FormFields).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();
        if (preset < 0 || preset >= FieldPresets.All.Count) return BadRequest();

        var p = FieldPresets.All[preset];
        ev.FormFields.Add(new FormField
        {
            Label = p.Label,
            FieldType = p.Type,
            IsRequired = p.Required,
            Options = p.Options,
            MinValue = p.Min,
            MaxValue = p.Max,
            SortOrder = ev.FormFields.Count == 0 ? 0 : ev.FormFields.Max(f => f.SortOrder) + 1
        });
        await Db.SaveChangesAsync();
        TempData["Success"] = p.Label + " added.";
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Move(int id, int fieldId, string dir)
    {
        var ev = await OwnedEvents.Include(e => e.FormFields).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        var list = ev.FormFields.OrderBy(f => f.SortOrder).ThenBy(f => f.Id).ToList();
        for (var i = 0; i < list.Count; i++) list[i].SortOrder = i;

        var index = list.FindIndex(f => f.Id == fieldId);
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
    public async Task<IActionResult> Delete(int id, int fieldId)
    {
        var ev = await OwnedEvents.Include(e => e.FormFields).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        var field = ev.FormFields.FirstOrDefault(f => f.Id == fieldId);
        if (field == null) return NotFound();

        Db.FormFields.Remove(field);
        await Db.SaveChangesAsync();
        TempData["Success"] = "Field removed. Existing registrations keep their saved answers.";
        return RedirectToAction(nameof(Index), new { id });
    }

    private static FormBuilderVm BuildVm(Event ev, int? editId)
    {
        var fields = ev.FormFields.OrderBy(f => f.SortOrder).ThenBy(f => f.Id).ToList();
        var edit = new FieldForm { FieldType = FieldType.Text };
        var existing = editId.HasValue ? fields.FirstOrDefault(f => f.Id == editId.Value) : null;
        if (existing != null)
        {
            edit = new FieldForm
            {
                Id = existing.Id,
                Label = existing.Label,
                FieldType = existing.FieldType,
                IsRequired = existing.IsRequired,
                Options = existing.Options,
                MinValue = existing.MinValue,
                MaxValue = existing.MaxValue
            };
        }
        return new FormBuilderVm { Ev = ev, Fields = fields, Edit = edit };
    }
}
