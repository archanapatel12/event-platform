namespace EventPlatform.Models;

public static class Patterns
{
    public const string Phone = @"^\+?[0-9][0-9\s\-]{6,18}$";
    public const string Slug = @"^[a-z0-9]+(?:-[a-z0-9]+)*$";
    public const string HexColor = @"^#[0-9a-fA-F]{6}$";
}
