using System.Security.Claims;
using EventPlatform.Data;
using EventPlatform.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPlatform.Controllers;

/// <summary>
/// Base class for every organizer-only controller.
/// ACCESS CONTROL: all event lookups go through <see cref="OwnedEvents"/>, which always filters by the
/// logged-in organization's id. Asking for another organization's event simply returns "not found".
/// </summary>
[Authorize]
public abstract class OrgController : Controller
{
    protected readonly AppDbContext Db;

    protected OrgController(AppDbContext db)
    {
        Db = db;
    }

    protected int OrgId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    protected IQueryable<Event> OwnedEvents
    {
        get
        {
            var orgId = OrgId;
            return Db.Events.Where(e => e.OrganizationId == orgId);
        }
    }

    protected Task<Event?> FindOwnedAsync(int id) => OwnedEvents.FirstOrDefaultAsync(e => e.Id == id);
}
