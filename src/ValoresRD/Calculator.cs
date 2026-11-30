using System.Data;
using CalcBond;
using ValoresRD.Models;

namespace ValoresRD;

// The shared adapter is called directly in WebAssembly and in the regression checks.
public static class Calculator
{
    public static CalculationResponse Calculate(CalculationRequest request)
    {
        var entry = Utility.Catalog.SingleOrDefault(b => b.Id == request.Id);
        if (entry == null) return Failure("Selecciona un bono del catálogo.");
        if (entry.UnsupportedReason != null) return Failure(entry.UnsupportedReason);
        var bond = entry.Bond;
        if (request.Settlement.Date <= bond.IssueDate || request.Settlement.Date >= bond.MaturityDate)
            return Failure("La fecha debe ser posterior a la emisión y anterior al vencimiento.");
        if (request.Nominal <= 0 || request.Nominal % bond.Denomination != 0 || request.Mode is < 1 or > 3 ||
            !double.IsFinite(request.Value) || request.Value <= 0 || (request.Mode == 1 && request.Value > 100))
            return Failure("Usa valores positivos, tasa hasta 100% y nominal en múltiplos de la denominación.");
        if (entry.Methodology != null) return CatalogCalculator.Calculate(entry, request);
        var result = new Bono
        {
            Emisor = entry.Issuer, ISIN = bond.ISIN, Alias = bond.Alias, Moneda = bond.Currency,
            Tipo = bond.Type, FechaInicio = bond.IssueDate, FechaVencimiento = bond.MaturityDate,
            TasaCupon = bond.CouponRate / 100, Periocidad = bond.Frequency, Denominacion = bond.Denomination,
            // XML method 3 predates this engine; its Hacienda implementation is method 4.
            Calctype = bond.CalculationMethod == 3 ? 4 : bond.CalculationMethod,
            FechaLiquidacion = request.Settlement.Date, ValorNominal = request.Nominal
        };
        try
        {
            if (request.Mode == 1) { result.CalcularPorYield(request.Value / 100); Bono.SetBCPrecioLimpio(result); }
            if (request.Mode == 2) result.CalcularPorPrecioLimpio(request.Value / 100);
            if (request.Mode == 3) result.CalcularPorValorTransado(request.Value);
            if (result.ErrorExists()) return Failure(result.GetErrorMessage());
            if (!double.IsFinite(result.Yield) || !double.IsFinite(result.PrecioLimpio) || !double.IsFinite(result.ValorTransado))
                return Failure("El motor histórico no pudo resolver esta combinación de valores.");
            result.GenerateDataTable();
            result.SetMacaulayDuration();
            var table = result.GetPaymentsTable();
            return new(ValuationResult.FromLegacy(result), table.Columns.Cast<DataColumn>().Select(c => c.ColumnName).ToArray(),
                table.Rows.Cast<DataRow>().Select(r => r.ItemArray.Select(v => v?.ToString()).ToArray()).ToArray(), null);
        }
        catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException or ArithmeticException)
        {
            return Failure("El motor histórico no pudo calcular esta combinación de valores.");
        }
    }

    private static CalculationResponse Failure(string message) => new(null, [], [], message);
}

public sealed record CalculationRequest(string Id, DateTime Settlement, int Nominal, int Mode, double Value);
public sealed record CalculationResponse(ValuationResult Result, string[] Columns, string[][] Payments, string Error);
