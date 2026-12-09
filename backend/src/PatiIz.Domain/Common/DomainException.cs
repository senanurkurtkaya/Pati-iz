namespace PatiIz.Domain.Common;

/// <summary>Bir iş kuralı ihlal edildiğinde fırlatılır. API katmanında 400 olarak eşlenir.</summary>
public class DomainRuleException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>Vaka artık açık değilken yeni ihbar veya açık vaka gerektiren işlem denendi. 409 olarak eşlenir.</summary>
public sealed class CaseNotOpenException()
    : Exception("Bu vaka kapatıldığı için yeni ihbar kabul etmiyor.");
