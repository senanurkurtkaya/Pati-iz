using System.Text.RegularExpressions;
using PatiIz.Domain.Common;

namespace PatiIz.Domain.Cases;

/// <summary>İlan sahibinin herkese açık iletişim bilgisinin doğrulanması ve tek biçime getirilmesi.</summary>
public static partial class ContactInfo
{
    /// <summary>
    /// Telefonu E.164 biçimine getirir. Türkiye numaraları "0532 123 45 67", "532 123 45 67" ya da
    /// "+90 532 123 45 67" yazılabilir; yabancı numaralar + ile başlamalıdır.
    /// </summary>
    public static string? NormalizePhone(string? phone)
    {
        phone = phone?.Trim();
        if (string.IsNullOrEmpty(phone)) return null;
        if (!AllowedPhoneChars().IsMatch(phone)) throw InvalidPhone();

        var international = phone.StartsWith('+');
        var digits = new string(phone.Where(char.IsAsciiDigit).ToArray());
        string e164;
        if (international) e164 = "+" + digits;
        else if (digits.Length == 11 && digits.StartsWith('0')) e164 = "+90" + digits[1..];
        else if (digits.Length == 10 && !digits.StartsWith('0')) e164 = "+90" + digits;
        else if (digits.Length == 12 && digits.StartsWith("90")) e164 = "+" + digits;
        else throw InvalidPhone();

        // + ve 8–15 rakam; Türkiye numarası tam 10 rakamlı ulusal kısım.
        if (e164.Length is < 9 or > SearchCase.ContactPhoneMaxLength) throw InvalidPhone();
        if (e164.StartsWith("+90") && e164.Length != 13) throw InvalidPhone();
        return e164;
    }

    public static string? NormalizeEmail(string? email)
    {
        email = email?.Trim();
        if (string.IsNullOrEmpty(email)) return null;
        if (email.Length > SearchCase.ContactEmailMaxLength || !SimpleEmail().IsMatch(email))
            throw new DomainRuleException("case.contactEmail", "Geçerli bir e-posta adresi yazın.");
        return email;
    }

    private static DomainRuleException InvalidPhone() =>
        new("case.contactPhone", "Geçerli bir telefon numarası yazın (ör. 0532 123 45 67).");

    [GeneratedRegex(@"^\+?[0-9 ()\-.]{7,24}$")]
    private static partial Regex AllowedPhoneChars();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex SimpleEmail();
}

/// <summary>
/// Semt araması için metin sadeleştirme: Türkçe karakterler ASCII karşılıklarına, harfler küçüğe.
/// Migration'daki SQL karşılığı: lower(translate(area_name, from, to))
/// (bkz. <see cref="SqlTranslateFrom"/> / <see cref="SqlTranslateTo"/>).
/// </summary>
public static class AreaSearch
{
    public const string SqlTranslateFrom = "İIıŞşĞğÜüÖöÇçÂâÎîÛû";
    public const string SqlTranslateTo = "iiissgguuooccaaiiuu";

    public static string Normalize(string value)
    {
        var chars = value.Trim().ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var at = SqlTranslateFrom.IndexOf(chars[i]);
            chars[i] = at >= 0 ? SqlTranslateTo[at] : char.ToLowerInvariant(chars[i]);
        }
        return new string(chars);
    }
}
