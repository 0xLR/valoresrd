using CalcBond;

namespace ValoresRD;

public sealed class ValuationResult
{
    public string Emisor { get; set; }
    public string ISIN { get; set; }
    public string Alias { get; set; }
    public string Moneda { get; set; }
    public string Tipo { get; set; }
    public string Metodo { get; set; }
    public DateTime FechaInicio { get; set; }
    public DateTime FechaVencimiento { get; set; }
    public DateTime FechaLiquidacion { get; set; }
    public double TasaCupon { get; set; }
    public int Periocidad { get; set; }
    public long ValorNominal { get; set; }
    public double ValorTransado { get; set; }
    public double ValorCompra { get; set; }
    public double PrecioLimpio { get; set; }
    public double PrecioSucio { get; set; }
    public double Yield { get; set; }
    public int DiasAVencimiento { get; set; }
    public int DiasAcumulados { get; set; }
    public double CuponCorrido { get; set; }
    public double RatioCupon { get; set; }
    public double MacaulayDuration { get; set; }
    public bool UsesCatalogMethod { get; set; }

    public static ValuationResult FromLegacy(Bono r) => new()
    {
        Emisor=r.Emisor, ISIN=r.ISIN, Alias=r.Alias, Moneda=r.Moneda, Tipo=r.Tipo, Metodo=r.Metodo,
        FechaInicio=r.FechaInicio, FechaVencimiento=r.FechaVencimiento, FechaLiquidacion=r.FechaLiquidacion,
        TasaCupon=r.TasaCupon, Periocidad=r.Periocidad, ValorNominal=r.ValorNominal, ValorTransado=r.ValorTransado,
        ValorCompra=r.ValorCompra, PrecioLimpio=r.PrecioLimpio, PrecioSucio=r.PrecioSucio, Yield=r.Yield,
        DiasAVencimiento=r.DiasAVencimiento, DiasAcumulados=r.DiasAcumulados, CuponCorrido=r.CuponCorrido,
        RatioCupon=r.RatioCupon, MacaulayDuration=r.MacaulayDuration
    };
}
