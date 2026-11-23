namespace Matrimony.Infrastructure.Security;

public static class PhoneNumbers
{
    /// <summary>
    /// Normalises to E.164 (<c>+919876543210</c>). A bare 10-digit number is treated as Indian.
    /// Returns null when the input cannot be a valid number.
    /// </summary>
    public static string? Normalize(string? input, string defaultCountryCode = "91")
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var trimmed = input.Trim();
        var digits = new string(trimmed.Where(char.IsAsciiDigit).ToArray());
        if (trimmed.StartsWith('+')) { /* already international */ }
        else if (digits.StartsWith("00", StringComparison.Ordinal)) digits = digits[2..];
        else if (digits.Length == 11 && digits[0] == '0') digits = defaultCountryCode + digits[1..];
        else if (digits.Length == 10) digits = defaultCountryCode + digits;
        return digits.Length is >= 8 and <= 15 ? "+" + digits : null;
    }

    public static string Mask(string e164) => e164.Length <= 6 ? e164 : e164[..3] + new string('•', e164.Length - 6) + e164[^3..];

    public static string MaskEmail(string email)
    {
        var at = email.IndexOf('@');
        return at <= 1 ? email : email[0] + new string('•', Math.Min(at - 1, 5)) + email[at..];
    }
}
