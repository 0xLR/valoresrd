using System.Text.Json;

namespace ValoresRD.Models;

// File-backed catalog replaces SQL, subscriber accounts, and visitor email logging.
public static class Utility
{
    public static List<Bond> AllBonds { get; private set; } = new();
    public static string ErrorMessage { get; set; }
    public static List<CatalogBond> Catalog { get; private set; } = new();

    public static void LoadJson(string json)
    {
        Catalog = JsonSerializer.Deserialize<List<CatalogBond>>(
            json);
        AllBonds = Catalog.Select(c => c.Bond).ToList();
    }
}

public sealed class CatalogBond
{
    public string Id { get; set; }
    public int? SourceId { get; set; }
    public double? SourceTermYears { get; set; }
    public string Issuer { get; set; }
    public string Methodology { get; set; }
    public string UnsupportedReason { get; set; }
    public OfferingTerms OfferingTerms { get; set; }
    public string CurrencySourceUrl { get; set; }
    public Bond Bond { get; set; }
}

public sealed class OfferingTerms
{
    public string ISIN { get; set; }
    public string EmissionName { get; set; }
    public int FaceValue { get; set; }
    public string Instrument { get; set; }
    public string RateType { get; set; }
    public double CouponRate { get; set; }
    public DateTime IssueDate { get; set; }
    public DateTime MaturityDate { get; set; }
    public decimal MinimumInvestment { get; set; }
    public string Audience { get; set; }
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; }
    public string Provenance { get; set; }
    public string ReceivedOn { get; set; }
    public string ReferenceUrl { get; set; }
}
