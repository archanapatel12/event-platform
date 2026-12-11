using System.Text;
using EventPlatform.Data;
using EventPlatform.Models;
using EventPlatform.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPlatform.Controllers;

public class ParticipantsController : OrgController
{
    private const int PageSize = 25;

    public ParticipantsController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index(int id, string? q, int? ticketId, DateTime? from, DateTime? to, int page = 1)
    {
        var ev = await OwnedEvents.Include(e => e.TicketCategories).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        var query = Filter(id, q, ticketId, from, to);
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Min(Math.Max(1, page), totalPages);

        var items = await query
            .Include(r => r.TicketCategory)
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        return View(new ParticipantsVm
        {
            Ev = ev,
            Items = items,
            Tickets = ev.TicketCategories.OrderBy(t => t.SortOrder).ToList(),
            Q = q, TicketId = ticketId, From = from, To = to,
            Page = page, TotalPages = totalPages, Total = total
        });
    }

    public async Task<IActionResult> Details(int id)
    {
        var orgId = OrgId;
        var reg = await Db.Registrations
            .Include(r => r.Event)
            .Include(r => r.TicketCategory)
            .FirstOrDefaultAsync(r => r.Id == id && r.Event.OrganizationId == orgId);
        if (reg == null) return NotFound();
        return View(reg);
    }

    public async Task<IActionResult> Export(int id, string? q, int? ticketId, DateTime? from, DateTime? to)
    {
        var ev = await OwnedEvents.Include(e => e.FormFields).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        var regs = await Filter(id, q, ticketId, from, to)
            .Include(r => r.TicketCategory)
            .OrderBy(r => r.CreatedAt)
            .ToListAsync();

        // Columns: fixed ones, then the current form fields in order, then labels of any removed fields that still have data.
        var labels = ev.FormFields.OrderBy(f => f.SortOrder).ThenBy(f => f.Id).Select(f => f.Label).ToList();
        foreach (var r in regs)
            foreach (var a in r.GetAnswers())
                if (!labels.Contains(a.Label)) labels.Add(a.Label);

        var sb = new StringBuilder();
        var header = new List<string> { "Registration ID", "Name", "Email", "Phone", "Ticket category", "Registered at" };
        header.AddRange(labels);
        sb.AppendLine(string.Join(",", header.Select(Csv)));

        foreach (var r in regs)
        {
            var answers = r.GetAnswers();
            var row = new List<string>
            {
                r.Code, r.Name, r.Email, r.Phone ?? "", r.TicketCategory.Name, r.CreatedAt.ToString("yyyy-MM-dd HH:mm")
            };
            foreach (var label in labels)
                row.Add(string.Join("; ", answers.Where(a => a.Label == label).Select(a => a.Value)));
            sb.AppendLine(string.Join(",", row.Select(Csv)));
        }

        var bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray(); // BOM so Excel reads UTF-8
        var fileName = ev.Slug + "-participants-" + Clock.Now.ToString("yyyyMMdd-HHmm") + ".csv";
        return File(bytes, "text/csv", fileName);
    }

    private IQueryable<Registration> Filter(int eventId, string? q, int? ticketId, DateTime? from, DateTime? to)
    {
        var query = Db.Registrations.Where(r => r.EventId == eventId);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var like = "%" + EscapeLike(q.Trim()) + "%";
            query = query.Where(r =>
                EF.Functions.ILike(r.Name, like) ||
                EF.Functions.ILike(r.Email, like) ||
                (r.Phone != null && EF.Functions.ILike(r.Phone, like)) ||
                EF.Functions.ILike(r.Code, like));
        }
        if (ticketId.HasValue) query = query.Where(r => r.TicketCategoryId == ticketId.Value);
        if (from.HasValue) { var f = from.Value.Date; query = query.Where(r => r.CreatedAt >= f); }
        if (to.HasValue) { var t = to.Value.Date.AddDays(1); query = query.Where(r => r.CreatedAt < t); }
        return query;
    }

    private static string EscapeLike(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    /// <summary>CSV-escapes a cell and neutralises spreadsheet formulas (=, +, -, @) so exported data can't run code in Excel.</summary>
    private static string Csv(string? value)
    {
        var s = value ?? "";
        if (s.Length > 0 && (s[0] == '=' || s[0] == '+' || s[0] == '-' || s[0] == '@' || s[0] == '\t' || s[0] == '\r'))
            s = "'" + s;
        if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0)
            s = "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }
}
