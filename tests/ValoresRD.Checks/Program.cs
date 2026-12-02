using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using ValoresRD;
using ValoresRD.Models;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Utility.LoadJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures/legacy-bonds.json")));
Assert(Utility.Catalog.Count == 70, "Expected 70 bonds");
Assert(Utility.Catalog.Select(c => c.Id).Distinct().Count() == 70, "Duplicate catalog IDs");

foreach (var culture in new[] { "en-US", "es-DO" })
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
    foreach (var entry in Utility.Catalog)
    {
        var request = new CalculationRequest(entry.Id, entry.Bond.IssueDate.AddDays(30), 1000000, 1, 10);
        var calculated = Calculator.Calculate(request);
        Assert(calculated.Error == null, $"{entry.Id}: {calculated.Error}");
        var result = calculated.Result;
        Assert(double.IsFinite(result.PrecioLimpio) && result.PrecioLimpio > 0, $"Invalid price: {entry.Id}");
        Assert(calculated.Payments.Length > 1 && calculated.Columns.Length == 6, $"Missing payments: {entry.Id}");
        foreach (var row in calculated.Payments) Assert(row.Length == 6, "Invalid table shape");
        foreach (var (mode, value) in new[] { (2, result.PrecioLimpio * 100), (3, result.ValorTransado) })
        {
            var reverse = Calculator.Calculate(request with { Mode = mode, Value = value });
            Assert(reverse.Error == null && Math.Abs(reverse.Result.Yield - 0.1) < 0.0001,
                $"Round trip failed: {entry.Id}, mode {mode}, culture {culture}");
        }
    }
    Console.WriteLine($"PASS {Utility.Catalog.Count} bonds, all three modes and payment tables ({culture})");
}

var first = Utility.Catalog[0];
var valid = new CalculationRequest(first.Id, first.Bond.IssueDate.AddDays(30), 1000000, 1, 10);
foreach (var invalid in new[] {
    valid with { Id = "missing" }, valid with { Settlement = first.Bond.MaturityDate },
    valid with { Settlement = first.Bond.IssueDate }, valid with { Nominal = 10001 },
    valid with { Nominal = 0 }, valid with { Mode = 4 }, valid with { Value = double.NaN },
    valid with { Value = 0 }, valid with { Value = 101 }
}) Assert(Calculator.Calculate(invalid).Error != null, "Invalid input accepted");

// Independent recorded output from the pre-WebAssembly application and README screenshots.
var sample = Calculator.Calculate(new("bc-DO1002247224", new DateTime(2010, 7, 22), 100000, 1, 10));
Assert(sample.Error == null && Math.Abs(sample.Result.PrecioLimpio - 1.1980585711) < 1e-10, "Historical price changed");
Assert(Math.Abs(sample.Result.ValorTransado - 119844.21328) < 0.01, "Historical transaction amount changed");

var enginePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/ValoresRD/CalcBond.cs"));
var source = File.ReadAllText(enginePath).Replace("\r\n", "\n");
var hash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(source)));
Assert(hash == "C134E8D61AA4072DC72599205D3E20003CCD083E65500881D3F5C284EF46D32B", "Legacy engine changed");
Console.WriteLine("PASS invalid inputs, recorded pre-WASM output, original engine hash");

Utility.LoadJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Data/newer_bonds.json")));
Assert(Utility.Catalog.Count == 235 && Utility.Catalog.Select(c=>c.Id).Distinct().Count() == 235,"New catalog count or source IDs changed");
Assert(Utility.Catalog.Count(c=>c.UnsupportedReason != null) == 14,"Unverified records must remain withheld");
using var verifiedCurrencySource=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Data/verified-bond-currencies.json")));
var verifiedCurrencies=verifiedCurrencySource.RootElement.EnumerateArray().ToDictionary(row=>row.GetProperty("ISIN").GetString());
Assert(verifiedCurrencies.Count == 25,"Expected 25 individually sourced currencies");
using var originalSource=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Data/bcrd-source.json")));
var sourceRecords=originalSource.RootElement.GetProperty("result").EnumerateArray().ToDictionary(row=>row.GetProperty("id").GetInt32());
using var suppliedTerms=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Data/bcrd-offering-terms.json")));
var offeringRecords=suppliedTerms.RootElement.EnumerateArray().ToDictionary(row=>row.GetProperty("ISIN").GetString());
Assert(offeringRecords.Count == 19 && Utility.Catalog.Count(c=>c.OfferingTerms != null) == 19,"Expected 19 supplied ISIN matches");
Assert(sourceRecords.Count == Utility.Catalog.Count,"Source records were lost during normalization");
foreach(var entry in Utility.Catalog)
{
    Assert(entry.SourceId.HasValue && sourceRecords.ContainsKey(entry.SourceId.Value),"Source ID lost");
    var row=sourceRecords[entry.SourceId.Value];
    Assert(entry.Bond.ISIN == row.GetProperty("isinCode").GetString() && entry.Bond.Alias == row.GetProperty("nemotecnicCode").GetString(),"Source identity changed");
    Assert(entry.Bond.IssueDate == row.GetProperty("issueDate").GetDateTime().Date && entry.Bond.MaturityDate == row.GetProperty("dueDate").GetDateTime().Date,"Source dates changed");
    Assert(entry.Bond.CouponRate == row.GetProperty("couponInterestRate").GetDouble() && entry.Bond.Frequency == row.GetProperty("periodicity").GetInt32(),"Source coupon changed");
    Assert(entry.Methodology == row.GetProperty("metodologyName").GetString(),"Methodology changed");
    Assert(entry.SourceTermYears == row.GetProperty("years").GetDouble(),"Stated term was lost");
    if(entry.OfferingTerms is { } terms)
    {
        Assert(offeringRecords.TryGetValue(entry.Bond.ISIN,out var evidence),"Offering terms have no supplied evidence");
        Assert(entry.Issuer == "BCRD" && terms.ISIN == entry.Bond.ISIN && terms.IssueDate == entry.Bond.IssueDate && terms.MaturityDate == entry.Bond.MaturityDate && terms.CouponRate == entry.Bond.CouponRate,"Conflicting offering match");
        Assert(entry.Bond.Currency == evidence.GetProperty("Currency").GetString() && entry.Bond.Denomination == evidence.GetProperty("FaceValue").GetInt32(),"Currency or denomination mismatch");
        Assert(terms.MinimumInvestment == evidence.GetProperty("MinimumInvestment").GetDecimal() && terms.TotalAmount == evidence.GetProperty("TotalAmount").GetDecimal(),"Offering amount lost");
        Assert(terms.Provenance == "User-supplied table" && terms.ReceivedOn == "2026-12-02","Source provenance lost");
        var smallPosition=new CalculationRequest(entry.Id,entry.Bond.IssueDate.AddDays(31),10000,1,10);
        Assert(Calculator.Calculate(smallPosition).Error == null,"Offer minimum must not prohibit valuing an existing smaller position");
        Assert(Calculator.Calculate(smallPosition with {Nominal=10001}).Error != null,"Unit face-value step was not enforced");
    }
    else
    {
        var confirmedUsd = new[] { "CEPM", "EGE ITABO", "ENADOM", "HAINA INVESTMENT", "REMIX" }.Contains(entry.Issuer);
        var unknownCurrency = new[] { "FID BONA CAPITAL", "FID. LARIMAR", "GlobalLink", "RD VIAL", "TIDOM" }.Contains(entry.Issuer);
        var expectedCurrency = entry.Issuer == "Hacienda" ? (entry.Bond.Alias.Contains("MHUS", StringComparison.OrdinalIgnoreCase) ? "USD" : "DOP") : confirmedUsd ? "USD" : unknownCurrency ? null : "DOP";
        if(verifiedCurrencies.TryGetValue(entry.Bond.ISIN,out var verifiedCurrency)) {
            expectedCurrency=verifiedCurrency.GetProperty("Currency").GetString();
            Assert(entry.Issuer == verifiedCurrency.GetProperty("Issuer").GetString(),"Verified issuer mismatch");
            if(verifiedCurrency.GetProperty("RequiresPrincipalSchedule").GetBoolean()) Assert(entry.UnsupportedReason?.Contains("amortizaciones") == true,"Unsupported principal schedule was enabled");
        }
        Assert(entry.Bond.Currency == expectedCurrency && entry.Bond.Denomination == 1,"Currency mapping or unspecified denomination changed");
    }
}
Assert(Utility.Catalog.Count(c=>c.Bond.Currency == "DOP") == 193 && Utility.Catalog.Count(c=>c.Bond.Currency == "USD") == 24 && Utility.Catalog.Count(c=>c.Bond.Currency == null) == 18,"Expected 193 DOP, 24 USD and 18 unspecified currencies");
Console.WriteLine("PASS 235 source records and 19 supplied offering matches; currency, face value, minimum investment and provenance checked");
using var references = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures/bcrd-reference.json")));
var verified=0;
foreach(var reference in references.RootElement.EnumerateArray())
{
    var id="bcrd-"+reference.GetProperty("SourceId").GetInt32();
    var entry=Utility.Catalog.Single(c=>c.Id == id);
    var request=new CalculationRequest(id,DateTime.Parse(reference.GetProperty("Settlement").GetString(),CultureInfo.InvariantCulture),reference.GetProperty("Nominal").GetInt32(),1,reference.GetProperty("YieldPercent").GetDouble());
    var calculated=Calculator.Calculate(request);
    if(entry.UnsupportedReason != null) { Assert(calculated.Error != null,"Irregular schedule was accepted"); continue; }
    Assert(calculated.Error == null,$"New calculation failed: {id}: {calculated.Error}");
    var expected=reference.GetProperty("Result");
    double Number(string property) => double.Parse(expected.GetProperty(property).GetString(),NumberStyles.Number,CultureInfo.GetCultureInfo("en-US"));
    var r=calculated.Result;
    Assert(Math.Abs(r.PrecioLimpio*100-Number("cleanPrice"))<1e-7,$"BCRD clean price mismatch: {id} {request.Settlement:yyyy-MM-dd}: {r.PrecioLimpio*100-Number("cleanPrice")}");
    Assert(Math.Abs(r.CuponCorrido-Number("runCoupon"))<=0.00501,$"BCRD accrued interest mismatch: {id}");
    Assert(Math.Abs(r.ValorTransado-Number("presentValue"))<=0.01,$"BCRD transaction value mismatch: {id}: {r.ValorTransado-Number("presentValue")}");
    Assert(Math.Abs(r.RatioCupon-Number("couponRation"))<=0.0000051,$"BCRD fraction mismatch: {id}");
    var flows=expected.GetProperty("tableValues").EnumerateArray().Where(row=>!row.GetProperty("expiredCoupon").GetBoolean()).ToArray();
    foreach(var row in flows) Assert(row.GetProperty("dueDate").GetDateTime().Date<=entry.Bond.MaturityDate,"Reference has an after-maturity payment on a supported schedule");
    Assert(calculated.Payments.Length-1 == flows.Select(row=>row.GetProperty("dueDate").GetString()).Distinct().Count(),$"BCRD payment dates mismatch: {id}");
    foreach(var group in flows.GroupBy(row=>row.GetProperty("dueDate").GetDateTime().Date))
    {
        var actualRow=calculated.Payments.Single(row=>row[1] != "Total" && DateTime.ParseExact(row[1],"dd-MMM-yyyy",CultureInfo.InvariantCulture) == group.Key);
        double Sum(string key) => group.Sum(row=>double.Parse(row.GetProperty(key).GetString(),NumberStyles.Number,CultureInfo.GetCultureInfo("en-US")));
        Assert(Math.Abs(double.Parse(actualRow[4],CultureInfo.CurrentCulture)-Sum("couponAmount"))<=0.011,$"BCRD cash flow mismatch: {id} {group.Key:yyyy-MM-dd}");
        // Hacienda reports its first discounted coupon net of accrued interest.
        var reportedPv=Sum("presentValue");
        if(entry.Issuer == "Hacienda" && group.Key == flows[0].GetProperty("dueDate").GetDateTime().Date) reportedPv+=r.CuponCorrido;
        Assert(Math.Abs(double.Parse(actualRow[5],CultureInfo.CurrentCulture)-reportedPv)<=0.011,$"BCRD PV row mismatch: {id} {group.Key:yyyy-MM-dd}");
    }
    verified++;
}
Console.WriteLine($"PASS {verified} BCRD price/accrual/value/fraction/payment schedule comparisons; irregular references rejected");

using var inverseReferences=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures/bcrd-inverse-reference.json")));
foreach(var sampleReference in inverseReferences.RootElement.EnumerateArray())
{
    var request=new CalculationRequest("bcrd-"+sampleReference.GetProperty("SourceId").GetInt32(),DateTime.Parse(sampleReference.GetProperty("Settlement").GetString(),CultureInfo.InvariantCulture),100000,2,
        double.Parse(sampleReference.GetProperty("CleanPricePercent").GetString(),CultureInfo.InvariantCulture));
    var actual=Calculator.Calculate(request);
    var expectedYield=double.Parse(sampleReference.GetProperty("ExpectedYieldPercent").GetString(),CultureInfo.InvariantCulture);
    Assert(actual.Error == null && Math.Abs(actual.Result.Yield*100-expectedYield)<=0.00001,$"BCRD inverse yield mismatch: {request.Id}");
}
Console.WriteLine("PASS five official price-to-yield comparisons");

foreach(var culture in new[]{"en-US","es-DO"})
{
    CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo(culture);
    foreach(var entry in Utility.Catalog)
    {
        var request=new CalculationRequest(entry.Id,entry.Bond.IssueDate.AddDays(31),100000,1,10);
        var response=Calculator.Calculate(request);
        if(entry.UnsupportedReason != null) { Assert(response.Error != null,"Unverified schedule was accepted"); continue; }
        Assert(response.Error == null && double.IsFinite(response.Result.MacaulayDuration),$"New catalog failure: {entry.Id}");
        foreach(var (mode,value) in new[]{(2,response.Result.PrecioLimpio*100),(3,response.Result.ValorTransado)})
        {
            var inverse=Calculator.Calculate(request with {Mode=mode,Value=value});
            Assert(inverse.Error == null && Math.Abs(inverse.Result.Yield-.1)<.0001,$"New catalog round trip failed: {entry.Id}");
        }
        var lastCoupon=Calculator.Calculate(request with {Settlement=entry.Bond.MaturityDate.AddDays(-1)});
        Assert(lastCoupon.Error == null && double.IsFinite(lastCoupon.Result.PrecioLimpio),$"Final coupon failed: {entry.Id}");
    }
    Console.WriteLine($"PASS 221 eligible regular catalog records, all modes and final-coupon cases ({culture}); fourteen blocked");
}
