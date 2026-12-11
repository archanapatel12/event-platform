using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using EventPlatform.Services;

namespace EventPlatform.Models;

public enum EventStatus { Draft, Published, Closed, Cancelled }
public enum SectionType { About, Schedule, Speakers, Sponsors, Venue, FAQ, Contact }
public enum FieldType { Text, LongText, Email, Phone, Number, Dropdown, Radio, Checkbox, Date }

public class Organization
{
    public int Id { get; set; }
    [MaxLength(120)] public string Name { get; set; } = "";
    [MaxLength(150)] public string Email { get; set; } = "";
    [MaxLength(20)] public string Phone { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string? LogoPath { get; set; }
    [MaxLength(2000)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = Clock.Now;
    public List<Event> Events { get; set; } = new();
}

public class Event
{
    public int Id { get; set; }
    public int OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    // Basic details
    [MaxLength(150)] public string Name { get; set; } = "";
    [MaxLength(80)] public string Slug { get; set; } = "";
    [MaxLength(5000)] public string Description { get; set; } = "";
    [MaxLength(50)] public string Category { get; set; } = "Other";
    public DateTime EventDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsOnline { get; set; }
    [MaxLength(300)] public string? Venue { get; set; }
    [MaxLength(300)] public string? OnlineLink { get; set; }
    [MaxLength(120)] public string OrganizerName { get; set; } = "";
    [MaxLength(150)] public string ContactEmail { get; set; } = "";
    [MaxLength(20)] public string? ContactPhone { get; set; }
    public string? BannerPath { get; set; }
    public string? LogoPath { get; set; }

    // Publishing & registration window
    public EventStatus Status { get; set; } = EventStatus.Draft;
    public int? MaxRegistrations { get; set; }
    public DateTime? RegStart { get; set; }
    public DateTime? RegEnd { get; set; }

    // Landing page appearance
    [MaxLength(20)] public string Template { get; set; } = "classic";
    [MaxLength(9)] public string PrimaryColor { get; set; } = "#2B59FF";
    [MaxLength(9)] public string BackgroundColor { get; set; } = "#F7F8FB";
    [MaxLength(40)] public string FontFamily { get; set; } = "Inter";
    [MaxLength(150)] public string? HeroHeading { get; set; }
    [MaxLength(250)] public string? HeroSubheading { get; set; }
    [MaxLength(1500)] public string? Highlights { get; set; }

    public DateTime CreatedAt { get; set; } = Clock.Now;

    public List<EventSection> Sections { get; set; } = new();
    public List<FormField> FormFields { get; set; } = new();
    public List<TicketCategory> TicketCategories { get; set; } = new();
    public List<Registration> Registrations { get; set; } = new();

    public string LocationText => IsOnline ? "Online" : (Venue ?? "");
}

public class EventSection
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public Event Event { get; set; } = null!;
    public SectionType Type { get; set; }
    [MaxLength(120)] public string Title { get; set; } = "";
    [MaxLength(4000)] public string? Content { get; set; }
    public string? ImagePath { get; set; }
    public bool IsVisible { get; set; } = true;
    public int SortOrder { get; set; }
}

public class FormField
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public Event Event { get; set; } = null!;
    [MaxLength(100)] public string Label { get; set; } = "";
    public FieldType FieldType { get; set; }
    public bool IsRequired { get; set; }
    /// <summary>Choices for dropdown / radio / checkbox, one per line.</summary>
    [MaxLength(3000)] public string? Options { get; set; }
    /// <summary>Text: min length. Number: min value.</summary>
    public int? MinValue { get; set; }
    /// <summary>Text: max length. Number: max value.</summary>
    public int? MaxValue { get; set; }
    public int SortOrder { get; set; }

    public List<string> OptionList() =>
        string.IsNullOrWhiteSpace(Options)
            ? new List<string>()
            : Options.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    public bool IsChoice => FieldType == FieldType.Dropdown || FieldType == FieldType.Radio || FieldType == FieldType.Checkbox;
}

public class TicketCategory
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public Event Event { get; set; } = null!;
    [MaxLength(60)] public string Name { get; set; } = "";
    [MaxLength(200)] public string? Description { get; set; }
    public int Quantity { get; set; }
    public int SortOrder { get; set; }
    public List<Registration> Registrations { get; set; } = new();
}

public class AnswerItem
{
    public int FieldId { get; set; }
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
}

public class Registration
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public Event Event { get; set; } = null!;
    public int TicketCategoryId { get; set; }
    public TicketCategory TicketCategory { get; set; } = null!;

    /// <summary>Public unique registration ID, e.g. EVT-7K2M9QXA</summary>
    [MaxLength(20)] public string Code { get; set; } = "";
    [MaxLength(100)] public string Name { get; set; } = "";
    [MaxLength(150)] public string Email { get; set; } = "";
    [MaxLength(30)] public string? Phone { get; set; }
    /// <summary>All dynamic-form answers as JSON (stored in a jsonb column). Labels are snapshotted so old registrations stay readable if the form changes.</summary>
    public string AnswersJson { get; set; } = "[]";
    public DateTime CreatedAt { get; set; } = Clock.Now;

    public List<AnswerItem> GetAnswers()
    {
        try { return JsonSerializer.Deserialize<List<AnswerItem>>(AnswersJson) ?? new List<AnswerItem>(); }
        catch (JsonException) { return new List<AnswerItem>(); }
    }

    public void SetAnswers(List<AnswerItem> answers) => AnswersJson = JsonSerializer.Serialize(answers);
}
