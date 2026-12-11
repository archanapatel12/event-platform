using System.ComponentModel.DataAnnotations;
using EventPlatform.Services;

namespace EventPlatform.Models;

// ---------- Account ----------
public class RegisterVm
{
    [Required, StringLength(120), Display(Name = "Organization name")]
    public string Name { get; set; } = "";

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = "";

    [Required, RegularExpression(Patterns.Phone, ErrorMessage = "Enter a valid phone number."), Display(Name = "Phone")]
    public string Phone { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters."), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required, Compare(nameof(Password), ErrorMessage = "Passwords do not match."), DataType(DataType.Password), Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = "";

    [StringLength(2000)]
    public string? Description { get; set; }

    [Display(Name = "Logo")]
    public IFormFile? Logo { get; set; }
}

public class LoginVm
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

// ---------- Dashboard ----------
public class EventRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public string Category { get; set; } = "";
    public DateTime Date { get; set; }
    public EventStatus Status { get; set; }
    public int Regs { get; set; }
    public string? BannerPath { get; set; }
}

public class RecentRow
{
    public int EventId { get; set; }
    public string EventName { get; set; } = "";
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Ticket { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class DashboardVm
{
    public string OrgName { get; set; } = "";
    public int TotalEvents { get; set; }
    public int ActiveEvents { get; set; }
    public int TotalRegistrations { get; set; }
    public List<EventRow> Upcoming { get; set; } = new();
    public List<EventRow> Past { get; set; } = new();
    public List<RecentRow> Recent { get; set; } = new();
}

// ---------- Events ----------
public class EventFormVm : IValidatableObject
{
    [Required, StringLength(150), Display(Name = "Event name")]
    public string Name { get; set; } = "";

    [Required, StringLength(5000)]
    public string Description { get; set; } = "";

    [Required]
    public string Category { get; set; } = "Other";

    /// <summary>Only used when editing.</summary>
    [Display(Name = "Public URL")]
    public string? Slug { get; set; }

    public DateTime EventDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsOnline { get; set; }

    [StringLength(300)]
    public string? Venue { get; set; }

    [StringLength(300), Display(Name = "Online link")]
    public string? OnlineLink { get; set; }

    [Required, StringLength(120), Display(Name = "Organizer name")]
    public string OrganizerName { get; set; } = "";

    [Required, EmailAddress, StringLength(150), Display(Name = "Contact email")]
    public string ContactEmail { get; set; } = "";

    [RegularExpression(Patterns.Phone, ErrorMessage = "Enter a valid phone number."), Display(Name = "Contact phone")]
    public string? ContactPhone { get; set; }

    public IFormFile? BannerFile { get; set; }
    public IFormFile? LogoFile { get; set; }

    // for display when editing
    public string? BannerPath { get; set; }
    public string? LogoPath { get; set; }
    public bool IsEdit { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (EventDate.Year < 2000)
            yield return new ValidationResult("Choose the event date.", new[] { nameof(EventDate) });
        if (EndTime <= StartTime)
            yield return new ValidationResult("End time must be after the start time.", new[] { nameof(EndTime) });
        if (!IsOnline && string.IsNullOrWhiteSpace(Venue))
            yield return new ValidationResult("Venue is required for offline events.", new[] { nameof(Venue) });
        if (!string.IsNullOrWhiteSpace(OnlineLink) && !ContentParser.IsHttpUrl(OnlineLink))
            yield return new ValidationResult("Online link must start with http:// or https://", new[] { nameof(OnlineLink) });
        if (Slug != null && Slug.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(Slug, Patterns.Slug))
            yield return new ValidationResult("Use lowercase letters, numbers and single hyphens only.", new[] { nameof(Slug) });
    }
}

public record DayCount(DateTime Date, int Count);

public class CategoryRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Quantity { get; set; }
    public int Used { get; set; }
    public int Remaining { get; set; }
}

public class ManageVm
{
    public Event Ev { get; set; } = null!;
    public SeatInfo Seats { get; set; } = null!;
    public RegState State { get; set; }
    public List<CategoryRow> Categories { get; set; } = new();
    public List<DayCount> Days { get; set; } = new();
    public int SectionCount { get; set; }
    public int FieldCount { get; set; }
}

// ---------- Landing page builder ----------
public class ThemeForm
{
    public string Template { get; set; } = "classic";
    public string PrimaryColor { get; set; } = "#2B59FF";
    public string BackgroundColor { get; set; } = "#F7F8FB";
    public string FontFamily { get; set; } = "Inter";
    [StringLength(150)] public string? HeroHeading { get; set; }
    [StringLength(250)] public string? HeroSubheading { get; set; }
    [StringLength(1500)] public string? Highlights { get; set; }
    public IFormFile? BannerFile { get; set; }
    public bool RemoveBanner { get; set; }
}

public class BuilderVm
{
    public Event Ev { get; set; } = null!;
    public List<EventSection> Sections { get; set; } = new();
}

public class SectionForm
{
    [Required, StringLength(120)]
    public string Title { get; set; } = "";
    [StringLength(4000)]
    public string? Content { get; set; }
    public bool IsVisible { get; set; }
    public IFormFile? Image { get; set; }
    public bool RemoveImage { get; set; }
}

public class EditSectionVm
{
    public Event Ev { get; set; } = null!;
    public EventSection Section { get; set; } = null!;
}

// ---------- Registration form builder ----------
public class FieldForm
{
    public int? Id { get; set; }
    [Required, StringLength(100)]
    public string Label { get; set; } = "";
    public FieldType FieldType { get; set; }
    public bool IsRequired { get; set; }
    [StringLength(3000)]
    public string? Options { get; set; }
    public int? MinValue { get; set; }
    public int? MaxValue { get; set; }
}

public class FormBuilderVm
{
    public Event Ev { get; set; } = null!;
    public List<FormField> Fields { get; set; } = new();
    public FieldForm Edit { get; set; } = new();
}

// ---------- Tickets ----------
public class TicketForm
{
    public int? Id { get; set; }
    [Required, StringLength(60), Display(Name = "Category name")]
    public string Name { get; set; } = "";
    [StringLength(200)]
    public string? Description { get; set; }
    [Range(1, 100000, ErrorMessage = "Quantity must be between 1 and 100000.")]
    public int Quantity { get; set; } = 50;
}

public class TicketSettingsForm
{
    [Range(1, 1000000, ErrorMessage = "Maximum registrations must be at least 1.")]
    public int? MaxRegistrations { get; set; }
    public DateTime? RegStart { get; set; }
    public DateTime? RegEnd { get; set; }
}

public class TicketsVm
{
    public Event Ev { get; set; } = null!;
    public SeatInfo Seats { get; set; } = null!;
    public List<TicketCategory> Tickets { get; set; } = new();
    public TicketForm Edit { get; set; } = new();
}

// ---------- Participants ----------
public class ParticipantsVm
{
    public Event Ev { get; set; } = null!;
    public List<Registration> Items { get; set; } = new();
    public List<TicketCategory> Tickets { get; set; } = new();
    public string? Q { get; set; }
    public int? TicketId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int Total { get; set; }
}

// ---------- Public landing page ----------
public class LandingVm
{
    public Event Ev { get; set; } = null!;
    public List<EventSection> Sections { get; set; } = new();
    public List<FormField> Fields { get; set; } = new();
    public List<TicketCategory> Tickets { get; set; } = new();
    public SeatInfo Seats { get; set; } = new();
    public RegState State { get; set; }
    public bool IsPreview { get; set; }
    public Dictionary<string, string> Errors { get; set; } = new();
    public Dictionary<string, string[]> Values { get; set; } = new();

    public string Val(string key) => Values.TryGetValue(key, out var v) && v.Length > 0 ? v[0] : "";
    public bool Has(string key, string option) => Values.TryGetValue(key, out var v) && v.Contains(option);
    public string? Err(string key) => Errors.TryGetValue(key, out var e) ? e : null;
}

public record FieldCtx(FormField Field, LandingVm Vm);

public record SectionCtx(EventSection Section, Event Ev);
