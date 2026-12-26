namespace ModularBlazor.Module.ERP.Projects.Core;

/// <summary>The checks the aggregates share.</summary>
public static class Rules
{
    public const int NameMaxLength = 200;
    public const int CompanyCodeMaxLength = 20;
    public const int CodeMaxLength = 20;

    /// <summary>The codes MasterData and HR send (a party code, an employee number), at most 30.</summary>
    public const int PartyCodeMaxLength = 30;

    /// <summary>A code as MasterData or HR sends it: trimmed and in capitals, so the same code from two events is the same code. Never refused (the owner owns the rule).</summary>
    public static string PartyCode(string? code) => (code ?? "").Trim().ToUpperInvariant();

    /// <summary>A short code people type: English letters, digits and hyphens, upper case.</summary>
    public static string Code(string? code, int maxLength = CodeMaxLength)
    {
        var text = code?.Trim().ToUpperInvariant() ?? "";
        return text.Length > 0 && text.Length <= maxLength && text.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? text
            : throw new DomainException($"A code is 1 to {maxLength} English letters, digits or hyphens.");
    }

    /// <summary>Optional text: trimmed, null when empty, refused when longer than <paramref name="max"/>.</summary>
    public static string? Text(string? text, int max, string what)
    {
        var value = text?.Trim() ?? "";
        if (value.Length == 0) return null;
        return value.Length <= max ? value : throw new DomainException($"A {what} is at most {max} characters.");
    }

    public const int ReasonMaxLength = 500;
    public const int RoleMaxLength = 100;
    public const int NoteMaxLength = 300;
    public const decimal MaxHours = 100_000m;
    public const decimal MaxRate = 1_000_000m;

    /// <summary>Hours on a task budget: zero or more, at most <see cref="MaxHours"/>, in quarter hours (the step hours are booked in).</summary>
    public static decimal Hours(decimal hours, string what)
    {
        if (hours < 0 || hours > MaxHours) throw new DomainException($"The {what} is between 0 and {MaxHours:0} hours.");
        if (hours % 0.25m != 0) throw new DomainException($"The {what} is in quarter hours (0.25, 0.5, 0.75, 1 and so on).");
        return hours;
    }

    /// <summary>An hourly rate: zero or more, at most <see cref="MaxRate"/>, rounded to two places.</summary>
    public static decimal Rate(decimal rate, string what)
    {
        if (rate < 0 || rate > MaxRate) throw new DomainException($"The {what} is between 0 and {MaxRate:0}.");
        return decimal.Round(rate, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>The English and Arabic names; one of them may be left out and takes the other.</summary>
    public static (string En, string Ar) Names(string? nameEn, string? nameAr)
    {
        var en = nameEn?.Trim() ?? "";
        var ar = nameAr?.Trim() ?? "";
        if (en.Length == 0) en = ar;
        if (ar.Length == 0) ar = en;
        if (en.Length == 0) throw new DomainException("A name is needed, in English or Arabic.");
        if (en.Length > NameMaxLength || ar.Length > NameMaxLength)
            throw new DomainException($"A name is at most {NameMaxLength} characters.");
        return (en, ar);
    }
}
