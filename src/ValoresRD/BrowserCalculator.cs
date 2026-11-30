using Microsoft.JSInterop;

namespace ValoresRD;

public static class BrowserCalculator
{
    [JSInvokable]
    public static CalculationResponse Calculate(CalculationRequest request) => Calculator.Calculate(request);
}
