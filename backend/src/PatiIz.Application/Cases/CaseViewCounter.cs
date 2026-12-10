namespace PatiIz.Application.Cases;

/// <summary>
/// İlanın görüntülenme sayısı. Vaka satırından ayrı tutulur: sayaç artışı vakanın xmin sürümünü değiştirmez,
/// böylece sahip düzenleme yaparken ziyaretler 409 çakışmasına yol açmaz. Artış tek SQL upsert'üdür.
/// </summary>
public sealed class CaseViewCounter
{
    private CaseViewCounter() { } // EF Core

    public Guid CaseId { get; private set; }
    public long Views { get; private set; }
}
