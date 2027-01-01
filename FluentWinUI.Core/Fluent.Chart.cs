namespace FluentWinUI.Core;

public static partial class Fluent
{
    public static FluentElement Chart(params ReadOnlySpan<double> values) =>
        ChartFactory.Chart(values).WithCompactDefaults();

    public static FluentElement Chart(string id, params ReadOnlySpan<double> values) =>
        ChartFactory.Chart(id, values).WithCompactDefaults();
}
