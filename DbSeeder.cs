using EventPlatform.Models;
using EventPlatform.Services;
using Microsoft.AspNetCore.Identity;

namespace EventPlatform.Data;

public static class DbSeeder
{
    public const string DemoEmail = "demo@example.com";
    public const string DemoPassword = "Demo@12345";

    /// <summary>Creates one demo organization with a ready-to-open published event, only when the database is empty.</summary>
    public static void Seed(AppDbContext db, IPasswordHasher<Organization> hasher)
    {
        if (db.Organizations.Any()) return;

        var org = new Organization
        {
            Name = "Demo Tech Club",
            Email = DemoEmail,
            Phone = "+91 98765 43210",
            Description = "A student-run technology club that organizes workshops, hackathons and talks.",
            IsActive = true
        };
        org.PasswordHash = hasher.HashPassword(org, DemoPassword);

        var date = Clock.Today.AddDays(30);
        var ev = new Event
        {
            Organization = org,
            Name = "TechFest",
            Slug = "techfest-" + date.Year,
            Description = "A full day of talks, workshops and a mini hackathon for students and early-career developers.\nMeet engineers from product companies, build something in 4 hours and take home swag.",
            Category = "Conference",
            EventDate = date,
            StartTime = new TimeOnly(9, 30),
            EndTime = new TimeOnly(17, 30),
            IsOnline = false,
            Venue = "Main Auditorium, Delhi Technical Campus, New Delhi",
            OrganizerName = "Demo Tech Club",
            ContactEmail = "hello@democlub.example",
            ContactPhone = "+91 98765 43210",
            Status = EventStatus.Published,
            MaxRegistrations = 250,
            RegStart = Clock.Today,
            RegEnd = date.AddDays(-1).AddHours(18),
            Template = "modern",
            PrimaryColor = "#2B59FF",
            BackgroundColor = "#F7F8FB",
            FontFamily = "Space Grotesk",
            HeroHeading = "TechFest",
            HeroSubheading = "Talks, workshops and a 4-hour hackathon. Free for everyone.",
            Highlights = "6 expert talks\n4-hour hackathon\nCertificates for all\nLunch included"
        };

        ev.Sections.AddRange(new[]
        {
            new EventSection { Type = SectionType.About, Title = "About the event", SortOrder = 0,
                Content = "TechFest brings together students, developers and founders for a day of learning.\n\nExpect hands-on workshops on web development, cloud and AI, followed by a team hackathon with prizes." },
            new EventSection { Type = SectionType.Schedule, Title = "Event schedule", SortOrder = 1,
                Content = "9:30 AM | Registration & coffee | Collect your badge\n10:30 AM | Keynote | The future of software\n12:30 PM | Lunch\n1:30 PM | Hackathon kick-off | Teams of 2-4\n5:00 PM | Demos & awards" },
            new EventSection { Type = SectionType.Speakers, Title = "Speakers & guests", SortOrder = 2,
                Content = "Asha Rao | CTO, ExampleCorp | Builds data platforms at scale\nRahul Mehta | Founder, StartCo | Serial entrepreneur\nNeha Kapoor | Staff Engineer | Cloud and reliability" },
            new EventSection { Type = SectionType.Sponsors, Title = "Sponsors", SortOrder = 3,
                Content = "Acme Inc | https://acme.example\nGlobex\nInitech" },
            new EventSection { Type = SectionType.Venue, Title = "Venue details", SortOrder = 4,
                Content = "Main Auditorium, Delhi Technical Campus.\nNearest metro: Rajiv Chowk (15 min by cab). Free parking is available on campus." },
            new EventSection { Type = SectionType.FAQ, Title = "Frequently asked questions", SortOrder = 5,
                Content = "Is the event free? | Yes, registration is free.\nDo I need a laptop? | Bring one for the workshops and hackathon.\nCan I register a friend? | Each person needs their own registration." },
            new EventSection { Type = SectionType.Contact, Title = "Contact us", SortOrder = 6 }
        });

        ev.FormFields.AddRange(new[]
        {
            new FormField { Label = "Phone number", FieldType = FieldType.Phone, IsRequired = true, SortOrder = 0 },
            new FormField { Label = "College / Company", FieldType = FieldType.Text, IsRequired = false, SortOrder = 1 },
            new FormField { Label = "Year of study", FieldType = FieldType.Dropdown, IsRequired = false, SortOrder = 2,
                Options = "1st year\n2nd year\n3rd year\n4th year\nPostgraduate\nWorking professional" },
            new FormField { Label = "T-shirt size", FieldType = FieldType.Radio, IsRequired = true, SortOrder = 3, Options = "S\nM\nL\nXL" },
            new FormField { Label = "Topics you are interested in", FieldType = FieldType.Checkbox, IsRequired = false, SortOrder = 4,
                Options = "Web development\nCloud\nAI / ML\nCybersecurity" },
        });

        ev.TicketCategories.AddRange(new[]
        {
            new TicketCategory { Name = "General", Description = "Open to everyone", Quantity = 100, SortOrder = 0 },
            new TicketCategory { Name = "Student Pass", Description = "Valid college ID required at entry", Quantity = 130, SortOrder = 1 },
            new TicketCategory { Name = "VIP", Description = "Front-row seating and a networking lunch", Quantity = 20, SortOrder = 2 },
        });

        db.Events.Add(ev);
        db.SaveChanges();
    }
}
