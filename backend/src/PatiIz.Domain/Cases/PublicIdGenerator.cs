using System.Security.Cryptography;

namespace PatiIz.Domain.Cases;

/// <summary>
/// Paylaşım bağlantısında kullanılan rastgele, tahmin edilemez kimlik üretir.
/// 14 karakter × log2(56) ≈ 81 bit entropi; karışabilecek karakterler (0/O, 1/l/I) çıkarıldı.
/// Benzersizlik veritabanındaki unique index ile de korunur.
/// </summary>
public static class PublicIdGenerator
{
    public const int Length = 14;
    private const string Alphabet = "23456789abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ";

    public static string New() => RandomNumberGenerator.GetString(Alphabet, Length);

    public static bool IsWellFormed(string? value) =>
        value is { Length: Length } && value.All(c => Alphabet.Contains(c));
}
