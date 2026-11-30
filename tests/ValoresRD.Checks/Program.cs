using System.Globalization;
using System.Security.Cryptography;
using ValoresRD;
using ValoresRD.Models;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Utility.LoadJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data/bonds.json")));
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
