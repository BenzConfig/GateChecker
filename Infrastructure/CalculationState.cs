using System.Collections.Generic;
using System.Linq;

namespace GateChecker.Infrastructure;

public sealed record ComponentConcentration(
    int Index,
    string Name,
    string Formula,
    decimal Value,
    decimal? Minimum = null,
    decimal? Maximum = null,
    decimal? SampleValue = null,
    bool? IsValid = null,
    bool HasValue = true);

public static class CalculationState
{
    public static IReadOnlyList<ComponentConcentration> Components { get; private set; } = [];

    public static bool IsSulfurActive { get; private set; }

    public static string ActiveMethod { get; private set; } = "ГОСТ 31371.7-2020";

    public static string Unit => IsSulfurActive ? " мг/м³" : "%";

    public static void UpdateSampleValidation(int index, decimal? sampleValue, bool? isValid)
    {
        if (Components.Count == 0)
            return;

        var updated = Components
            .Select(c => c.Index == index
                ? c with { SampleValue = sampleValue, IsValid = isValid }
                : c)
            .ToArray();

        Components = updated;
    }

    public static void Update(IEnumerable<ComponentConcentration> components, bool isSulfur = false, string? method = null)
    {
        Components = components.ToArray();
        IsSulfurActive = isSulfur;

        if (!string.IsNullOrWhiteSpace(method))
        {
            ActiveMethod = method;
        }

        else
        {
            ActiveMethod = isSulfur ? "ГОСТ 53367-2009" : "ГОСТ 31371.7-2020";
        }
    }

}
