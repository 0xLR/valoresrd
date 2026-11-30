using System.Globalization;
using ValoresRD.Models;

namespace ValoresRD;

// Reference-tested regular bullet schedules, isolated from the unchanged legacy engine.
public static class CatalogCalculator
{
    public static CalculationResponse Calculate(CatalogBond entry, CalculationRequest request)
    {
        var b = entry.Bond;
        var method = entry.Methodology;
        if (method is not ("ICMA" or "Actual/Actual" or "Actual/365" or "Actual/360" or "ISMA-30-360"))
            return new(null, [], [], "Metodología no soportada. No se puede verificar esta valoración.");
        var frequency = b.Frequency;
        var nominal = (double)request.Nominal;
        var couponRate = b.CouponRate / 100;
        var months = (b.MaturityDate.Year-b.IssueDate.Year)*12+b.MaturityDate.Month-b.IssueDate.Month;
        var count = months / (12/frequency);
        var dates = Enumerable.Range(1, count).Select(i => b.IssueDate.AddMonths(i*(12/frequency))).ToArray();
        if (count < 1 || dates[^1] != b.MaturityDate
            || (entry.SourceTermYears.HasValue && Math.Abs(entry.SourceTermYears.Value-months/12.0)>1e-6))
            return new(null, [], [], "Falta un calendario contractual verificable para este bono.");
        var next = Array.FindIndex(dates, d => d > request.Settlement);
        var previous = next == 0 ? b.IssueDate : dates[next-1];
        var accruedDays = method == "ISMA-30-360" ? Days360(previous, request.Settlement) : (request.Settlement-previous).Days;
        var periodDays = method == "ISMA-30-360" ? 360.0/frequency : (dates[next]-previous).Days;
        var fraction = (periodDays-accruedDays)/periodDays;
        var bases = dates.Select(d => method switch {
            "Actual/360" => 360.0,
            "Actual/365" => 365.0,
            _ => AnnualBasis(d)
        }).ToArray();
        var coupons = dates.Select((d,i) => method is "ICMA" or "ISMA-30-360"
            ? nominal*couponRate/frequency
            : nominal*couponRate*(d-(i == 0 ? b.IssueDate : dates[i-1])).Days/bases[i]).ToArray();
        // The public BCRD calculator varies fixed-basis accrual by settlement year,
        // while fixed-basis coupon amounts still use 360/365. Preserve this distinction.
        var leapAccrual=DateTime.IsLeapYear(request.Settlement.Year)
            && (request.Settlement.Year != b.IssueDate.Year || b.IssueDate <= new DateTime(b.IssueDate.Year,2,28));
        var accrualBasis=method switch {
            "ISMA-30-360" => 360,
            "Actual/360" => 360+(leapAccrual ? 1 : 0),
            "Actual/365" => 365+(leapAccrual ? 1 : 0),
            _ => AnnualBasis(dates[next])
        };
        var accrued = method == "ICMA" ? nominal*couponRate*accruedDays/(frequency*periodDays)
            : nominal*couponRate*accruedDays/accrualBasis;
        var hacienda = method == "Actual/Actual" && entry.Issuer.Equals("Hacienda", StringComparison.OrdinalIgnoreCase);
        double PresentValue(double yield)
        {
            var z = 1+yield/frequency;
            return Enumerable.Range(next, count-next).Sum(i => (coupons[i]+(i == count-1 ? nominal : 0))/Math.Pow(z,i-next+fraction));
        }
        var yield = request.Value/100;
        if (request.Mode != 1)
        {
            var target = request.Mode == 2 ? nominal*request.Value/100+accrued : request.Value;
            if (!double.IsFinite(target)) return new(null, [], [], "El importe excede el rango numérico admitido.");
            var low = -0.99*frequency;
            var high = 1.0;
            while (PresentValue(high) > target && high < 1e6) high *= 2;
            if (target <= 0 || PresentValue(high) > target)
                return new(null, [], [], "No se pudo acotar el rendimiento de esta operación.");
            for (var iteration=0; iteration<200; iteration++)
            {
                var middle = (low+high)/2;
                if (PresentValue(middle)>target) low=middle; else high=middle;
            }
            yield=(low+high)/2;
            if (Math.Abs(PresentValue(yield)-target)>Math.Max(1e-7,nominal*1e-10))
                return new(null, [], [], "El cálculo no alcanzó la precisión requerida.");
        }
        var dirtyValue=PresentValue(yield);
        if (!double.IsFinite(dirtyValue) || dirtyValue<=0)
            return new(null, [], [], "El cálculo no produjo un valor presente finito y positivo.");
        var cleanPrice=(dirtyValue-accrued)/nominal;
        if (hacienda) cleanPrice=Math.Round(cleanPrice,6);
        var transaction=request.Mode == 1 ? (hacienda ? cleanPrice*nominal+accrued : dirtyValue)
            : request.Mode == 2 ? request.Value/100*nominal+accrued : request.Value;
        var result = new ValuationResult {
            Emisor=entry.Issuer, ISIN=b.ISIN, Alias=b.Alias, Moneda=b.Currency ?? "u.m.", Tipo=b.Type, Metodo=method,
            FechaInicio=b.IssueDate, FechaVencimiento=b.MaturityDate, FechaLiquidacion=request.Settlement.Date,
            TasaCupon=couponRate, Periocidad=frequency, ValorNominal=request.Nominal,
            ValorTransado=transaction, ValorCompra=transaction-accrued, PrecioLimpio=cleanPrice, PrecioSucio=transaction/nominal,
            Yield=yield, DiasAVencimiento=(b.MaturityDate-request.Settlement).Days, DiasAcumulados=accruedDays,
            CuponCorrido=accrued, RatioCupon=fraction, UsesCatalogMethod=true
        };
        var rows = new List<string[]>();
        var cumulative=0;
        double totalCash=0, totalPv=0, duration=0;
        for(var i=next;i<count;i++)
        {
            var days=(dates[i]-(i == 0 ? b.IssueDate : dates[i-1])).Days;
            cumulative+=days;
            var cash=coupons[i]+(i == count-1 ? nominal : 0);
            var exponent=i-next+fraction;
            var pv=cash/Math.Pow(1+yield/frequency,exponent);
            totalCash+=cash; totalPv+=pv; duration+=exponent/frequency*pv;
            rows.Add([(i-next+1).ToString(), dates[i].ToString("dd-MMM-yyyy",CultureInfo.InvariantCulture), days.ToString(), cumulative.ToString(), cash.ToString("N2"), pv.ToString("N2")]);
        }
        result.MacaulayDuration=duration/totalPv;
        rows.Add(["", "Total", "", "", totalCash.ToString("N2"), totalPv.ToString("N2")]);
        return new(result,["Flujo", "Fecha de Pago", "Días Cupón", "Días Acumulados", "Monto", "Valor Presente"],rows.ToArray(),null);
    }

    private static double AnnualBasis(DateTime payment)
    {
        var february = new DateTime(payment.Year,2,28);
        return (DateTime.IsLeapYear(payment.Year) && payment>february)
            || (DateTime.IsLeapYear(payment.AddMonths(-6).Year) && payment<=february) ? 366 : 365;
    }

    private static int Days360(DateTime start, DateTime end)
    {
        var first=Math.Min(start.Day,30);
        var last=first == 30 ? Math.Min(end.Day,30) : end.Day;
        return 360*(end.Year-start.Year)+30*(end.Month-start.Month)+last-first;
    }
}
