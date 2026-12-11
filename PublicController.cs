using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Security.Cryptography;
using EventPlatform.Data;
using EventPlatform.Models;
using EventPlatform.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace EventPlatform.Controllers;

/// <summary>Everything a visitor can do without logging in.</summary>
[AllowAnonymous]
public class PublicController : Controller
{
    private readonly AppDbContext _db;
    private readonly EmailService _email;

    public PublicController(AppDbContext db, EmailService email)
    {
        _db = db;
        _email = email;
    }

    [HttpGet("/event/{slug}")]
    public async Task<IActionResult> Landing(string slug)
    {
        var ev = await LoadPublicEventAsync(slug);
        if (ev == null) return NotFound();
        var vm = await LandingBuilder.BuildAsync(_db, ev, preview: false);
        return View(vm);
    }

    [HttpPost("/event/{slug}/register")]
    public async Task<IActionResult> Register(string slug)
    {
        var ev = await LoadPublicEventAsync(slug);
        if (ev == null) return NotFound();

        var vm = await LandingBuilder.BuildAsync(_db, ev, preview: false);
        var form = Request.Form;
        foreach (var key in form.Keys)
            vm.Values[key] = form[key].Select(v => v ?? "").ToArray();

        if (vm.State != RegState.Open)
        {
            vm.Errors["form"] = RegistrationRules.Message(vm.State, ev);
            return View("Landing", vm);
        }

        // ---- validate built-in fields ----
        var name = form["name"].ToString().Trim();
        var email = form["email"].ToString().Trim().ToLowerInvariant();
        if (name.Length < 2 || name.Length > 100) vm.Errors["name"] = "Enter your full name (2 to 100 characters).";
        if (email.Length == 0 || email.Length > 150 || !new EmailAddressAttribute().IsValid(email)) vm.Errors["email"] = "Enter a valid email address.";

        TicketCategory? ticket = null;
        if (int.TryParse(form["ticket"].ToString(), out var ticketId))
            ticket = vm.Tickets.FirstOrDefault(t => t.Id == ticketId);
        if (ticket == null) vm.Errors["ticket"] = "Choose a ticket category.";
        else if (vm.Seats.Remaining.GetValueOrDefault(ticket.Id) <= 0) vm.Errors["ticket"] = "That ticket category is sold out.";

        // ---- validate dynamic fields ----
        var answers = new List<AnswerItem>();
        string? phone = null;
        foreach (var f in vm.Fields)
        {
            var key = "f_" + f.Id;
            var values = form[key].Select(v => (v ?? "").Trim()).Where(v => v.Length > 0).ToList();
            var error = FieldValidator.Validate(f, values, out var stored);
            if (error != null) { vm.Errors[key] = error; continue; }
            if (stored.Length == 0) continue;
            answers.Add(new AnswerItem { FieldId = f.Id, Label = f.Label, Value = stored });
            if (f.FieldType == FieldType.Phone && phone == null) phone = stored;
        }

        if (vm.Errors.Count > 0) return View("Landing", vm);

        // ---- save inside a transaction; lock the event row so two people can't take the last seat ----
        await using var tx = await _db.Database.BeginTransactionAsync();
        await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Events\" WHERE \"Id\" = {ev.Id} FOR UPDATE");
        await _db.Entry(ev).ReloadAsync();

        var seats = await SeatCalculator.LoadAsync(_db, ev);
        var state = RegistrationRules.GetState(ev, seats, Clock.Now);
        if (state != RegState.Open)
        {
            vm.Errors["form"] = RegistrationRules.Message(state, ev);
            vm.Seats = seats;
            vm.State = state;
            return View("Landing", vm);
        }
        if (seats.Remaining.GetValueOrDefault(ticket!.Id) <= 0)
        {
            vm.Errors["ticket"] = "Sorry, that ticket category just sold out. Please choose another.";
            vm.Seats = seats;
            return View("Landing", vm);
        }
        if (await _db.Registrations.AnyAsync(r => r.EventId == ev.Id && r.Email == email))
        {
            vm.Errors["email"] = "This email is already registered for the event.";
            return View("Landing", vm);
        }

        var code = await NewCodeAsync();
        var registration = new Registration
        {
            EventId = ev.Id,
            TicketCategoryId = ticket.Id,
            Code = code,
            Name = name,
            Email = email,
            Phone = phone,
            CreatedAt = Clock.Now
        };
        registration.SetAnswers(answers);
        _db.Registrations.Add(registration);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        SendConfirmationEmail(ev, ticket, registration);
        return RedirectToAction(nameof(Confirmation), new { slug = ev.Slug, code });
    }

    [HttpGet("/event/{slug}/confirmation/{code}")]
    public async Task<IActionResult> Confirmation(string slug, string code)
    {
        var reg = await _db.Registrations
            .Include(r => r.Event)
            .Include(r => r.TicketCategory)
            .FirstOrDefaultAsync(r => r.Code == code && r.Event.Slug == slug);
        if (reg == null) return NotFound();
        return View(reg);
    }

    [HttpGet("/ticket/{code}")]
    public async Task<IActionResult> Ticket(string code)
    {
        var reg = await _db.Registrations
            .Include(r => r.Event)
            .Include(r => r.TicketCategory)
            .FirstOrDefaultAsync(r => r.Code == code);
        if (reg == null) return NotFound();
        return View(reg);
    }

    [HttpGet("/ticket/{code}/qr.png")]
    public async Task<IActionResult> Qr(string code)
    {
        if (!await _db.Registrations.AnyAsync(r => r.Code == code)) return NotFound();

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(code, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data).GetGraphic(10);
        Response.Headers["Cache-Control"] = "public, max-age=86400";
        return File(png, "image/png");
    }

    // ---------- helpers ----------
    /// <summary>Drafts are never public; deactivated organizations' events are hidden too.</summary>
    private Task<Event?> LoadPublicEventAsync(string slug) =>
        _db.Events.WithAll()
            .FirstOrDefaultAsync(e => e.Slug == slug && e.Status != EventStatus.Draft && e.Organization.IsActive);

    private async Task<string> NewCodeAsync()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // 32 chars, no I/O/0/1 to avoid confusion
        while (true)
        {
            var bytes = RandomNumberGenerator.GetBytes(8);
            var chars = bytes.Select(b => alphabet[b % alphabet.Length]).ToArray();
            var code = "EVT-" + new string(chars);
            if (!await _db.Registrations.AnyAsync(r => r.Code == code)) return code;
        }
    }

    private void SendConfirmationEmail(Event ev, TicketCategory ticket, Registration reg)
    {
        string E(string? s) => WebUtility.HtmlEncode(s ?? "");
        var ticketUrl = Url.Action("Ticket", "Public", new { code = reg.Code }, Request.Scheme);
        var when = ev.EventDate.ToString("dddd, d MMMM yyyy") + ", " + ev.StartTime.ToString("h:mm tt") + " to " + ev.EndTime.ToString("h:mm tt");
        var html =
            "<div style=\"font-family:Arial,sans-serif;max-width:520px\">" +
            "<h2>You're registered!</h2>" +
            "<p>Hi " + E(reg.Name) + ", your spot for <b>" + E(ev.Name) + "</b> is confirmed.</p>" +
            "<table cellpadding=\"6\" style=\"border-collapse:collapse\">" +
            "<tr><td><b>Registration ID</b></td><td>" + E(reg.Code) + "</td></tr>" +
            "<tr><td><b>Ticket</b></td><td>" + E(ticket.Name) + "</td></tr>" +
            "<tr><td><b>When</b></td><td>" + E(when) + "</td></tr>" +
            "<tr><td><b>Where</b></td><td>" + E(ev.LocationText) + "</td></tr>" +
            "</table>" +
            "<p><a href=\"" + E(ticketUrl) + "\">View or print your ticket (with QR code)</a></p>" +
            "<p style=\"color:#666\">Questions? Contact " + E(ev.OrganizerName) + " at " + E(ev.ContactEmail) + ".</p>" +
            "</div>";
        _email.Queue(reg.Email, "You're registered: " + ev.Name, html);
    }
}
