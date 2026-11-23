namespace Thrive.Domain.Screening;

public enum ScreeningScoringRule
{
    UsabilityDemo,
    HadsWorking,
    Pss10Working
}

public sealed record ScreeningScores(int? RawScore, int? HadsAnxietyScore, int? HadsDepressionScore);

public static class ScreeningScoring
{
    private static readonly string[] DemoItems = ["navigation", "consent", "support"];
    private static readonly string[] HadsAnxietyItems = ["HADS-01", "HADS-03", "HADS-05", "HADS-07", "HADS-09", "HADS-11", "HADS-13"];
    private static readonly string[] HadsDepressionItems = ["HADS-02", "HADS-04", "HADS-06", "HADS-08", "HADS-10", "HADS-12", "HADS-14"];
    private static readonly string[] PssItems = Enumerable.Range(1, 10).Select(number => $"PSS10-{number:00}").ToArray();
    private static readonly HashSet<string> ReversedPssItems = new(["PSS10-04", "PSS10-05", "PSS10-07", "PSS10-08"], StringComparer.Ordinal);

    public static ScreeningScores Calculate(ScreeningScoringRule rule, IReadOnlyDictionary<string, int> answers)
    {
        var (items, maximum) = rule switch
        {
            ScreeningScoringRule.UsabilityDemo => (DemoItems, 2),
            ScreeningScoringRule.HadsWorking => (HadsAnxietyItems.Concat(HadsDepressionItems).ToArray(), 3),
            ScreeningScoringRule.Pss10Working => (PssItems, 4),
            _ => throw new ArgumentOutOfRangeException(nameof(rule))
        };
        if (answers.Count != items.Length || items.Any(code => !answers.TryGetValue(code, out var value) || value < 0 || value > maximum))
            throw new ArgumentException("A complete set of valid responses is required.", nameof(answers));

        return rule switch
        {
            ScreeningScoringRule.HadsWorking => new(null, HadsAnxietyItems.Sum(code => answers[code]), HadsDepressionItems.Sum(code => answers[code])),
            ScreeningScoringRule.Pss10Working => new(PssItems.Sum(code => ReversedPssItems.Contains(code) ? 4 - answers[code] : answers[code]), null, null),
            _ => new(DemoItems.Sum(code => answers[code]), null, null)
        };
    }
}
