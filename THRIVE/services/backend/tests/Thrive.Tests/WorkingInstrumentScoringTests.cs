using Thrive.Domain.Screening;

namespace Thrive.Tests;

public sealed class WorkingInstrumentScoringTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 21)]
    public void HadsHasTwoIndependentSubscalesAndNoCombinedTotal(int value, int expected)
    {
        var result = ScreeningScoring.Calculate(ScreeningScoringRule.HadsWorking,
            Responses("HADS", Enumerable.Repeat(value, 14).ToArray()));
        Assert.Null(result.RawScore);
        Assert.Equal(expected, result.HadsAnxietyScore);
        Assert.Equal(expected, result.HadsDepressionScore);
    }

    [Fact]
    public void HadsUsesAlreadyKeyedValuesWithoutASecondReversal()
    {
        var result = ScreeningScoring.Calculate(ScreeningScoringRule.HadsWorking,
            Responses("HADS", [0, 1, 2, 3, 0, 1, 2, 3, 0, 1, 2, 3, 0, 1]));
        Assert.Equal(6, result.HadsAnxietyScore);
        Assert.Equal(13, result.HadsDepressionScore);
        Assert.Null(result.RawScore);
    }

    [Theory]
    [InlineData(0, 16)]
    [InlineData(2, 20)]
    [InlineData(4, 24)]
    public void PssReversesFourOriginalResponsesExactlyOnce(int originalValue, int expected)
    {
        var result = ScreeningScoring.Calculate(ScreeningScoringRule.Pss10Working,
            Responses("PSS10", Enumerable.Repeat(originalValue, 10).ToArray()));
        Assert.Equal(expected, result.RawScore);
        Assert.Null(result.HadsAnxietyScore);
        Assert.Null(result.HadsDepressionScore);
    }

    [Theory]
    [InlineData(new int[] { 0, 0, 0, 4, 4, 0, 4, 4, 0, 0 }, 0)]
    [InlineData(new int[] { 4, 4, 4, 0, 0, 4, 0, 0, 4, 4 }, 40)]
    [InlineData(new int[] { 0, 1, 2, 3, 4, 0, 1, 2, 3, 4 }, 16)]
    public void PssMatchesMinMaxAndMixedHandCalculatedVectors(int[] originals, int expected) =>
        Assert.Equal(expected, ScreeningScoring.Calculate(ScreeningScoringRule.Pss10Working, Responses("PSS10", originals)).RawScore);

    [Theory]
    [InlineData(ScreeningScoringRule.HadsWorking, "HADS", 14, 3)]
    [InlineData(ScreeningScoringRule.Pss10Working, "PSS10", 10, 4)]
    public void IncompleteExtraUnknownAndOutOfRangeResponsesAreRejected(ScreeningScoringRule rule, string prefix, int count, int maximum)
    {
        var valid = Responses(prefix, Enumerable.Repeat(0, count).ToArray());
        var missing = new Dictionary<string, int>(valid);
        missing.Remove($"{prefix}-01");
        Assert.Throws<ArgumentException>(() => ScreeningScoring.Calculate(rule, missing));
        var extra = new Dictionary<string, int>(valid) { ["unknown"] = 0 };
        Assert.Throws<ArgumentException>(() => ScreeningScoring.Calculate(rule, extra));
        missing["unknown"] = 0;
        Assert.Throws<ArgumentException>(() => ScreeningScoring.Calculate(rule, missing));
        foreach (var bad in new[] { -1, maximum + 1 })
        {
            var invalid = new Dictionary<string, int>(valid) { [$"{prefix}-01"] = bad };
            Assert.Throws<ArgumentException>(() => ScreeningScoring.Calculate(rule, invalid));
        }
    }

    private static Dictionary<string, int> Responses(string prefix, int[] values) =>
        values.Select((value, index) => new KeyValuePair<string, int>($"{prefix}-{index + 1:00}", value)).ToDictionary();
}
