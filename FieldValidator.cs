using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.RegularExpressions;
using EventPlatform.Models;

namespace EventPlatform.Services;

/// <summary>Server-side validation for one dynamic form field. The browser also validates, but this is the check that counts.</summary>
public static class FieldValidator
{
    private static readonly Regex PhoneChars = new(@"^\+?[0-9\s\-()]{7,20}$", RegexOptions.Compiled);

    /// <returns>An error message, or null when valid. <paramref name="stored"/> is the cleaned value to save.</returns>
    public static string? Validate(FormField f, List<string> values, out string stored)
    {
        stored = "";
        var label = f.Label;

        if (values.Count == 0)
            return f.IsRequired ? label + " is required." : null;

        if (f.FieldType != FieldType.Checkbox && values.Count > 1)
            return label + ": please give a single answer.";

        var v = values[0];

        switch (f.FieldType)
        {
            case FieldType.Text:
            case FieldType.LongText:
            {
                var hardMax = f.FieldType == FieldType.LongText ? 2000 : 500;
                var maxLen = f.MaxValue.HasValue ? Math.Min(f.MaxValue.Value, hardMax) : hardMax;
                if (v.Length > maxLen) return label + " must be at most " + maxLen + " characters.";
                if (f.MinValue.HasValue && v.Length < f.MinValue.Value) return label + " must be at least " + f.MinValue.Value + " characters.";
                stored = v;
                return null;
            }
            case FieldType.Email:
            {
                if (v.Length > 150 || !new EmailAddressAttribute().IsValid(v)) return label + " must be a valid email address.";
                stored = v.ToLowerInvariant();
                return null;
            }
            case FieldType.Phone:
            {
                var digits = v.Count(char.IsDigit);
                if (!PhoneChars.IsMatch(v) || digits < 7 || digits > 15) return label + " must be a valid phone number.";
                stored = v;
                return null;
            }
            case FieldType.Number:
            {
                if (!decimal.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return label + " must be a number.";
                if (f.MinValue.HasValue && n < f.MinValue.Value) return label + " must be at least " + f.MinValue.Value + ".";
                if (f.MaxValue.HasValue && n > f.MaxValue.Value) return label + " must be at most " + f.MaxValue.Value + ".";
                stored = n.ToString(CultureInfo.InvariantCulture);
                return null;
            }
            case FieldType.Date:
            {
                if (!DateTime.TryParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                    return label + " must be a valid date.";
                stored = d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                return null;
            }
            case FieldType.Dropdown:
            case FieldType.Radio:
            {
                if (!f.OptionList().Contains(v)) return "Choose a valid option for " + label + ".";
                stored = v;
                return null;
            }
            case FieldType.Checkbox:
            {
                var options = f.OptionList();
                if (values.Any(x => !options.Contains(x))) return "Choose valid options for " + label + ".";
                stored = string.Join(", ", values.Distinct());
                return null;
            }
            default:
                return label + " has an unsupported type.";
        }
    }
}
