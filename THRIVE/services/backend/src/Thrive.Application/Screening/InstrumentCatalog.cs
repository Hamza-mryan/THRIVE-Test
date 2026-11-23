using System.Text.Json;
using Thrive.Domain.Screening;

namespace Thrive.Application.Screening;

public static class InstrumentCatalog
{
    public const string HadsVersion = "hads-working-ar-en-2026-11-21-v1";
    public const string Pss10Version = "pss10-working-ar-en-2026-11-21-v1";
    public static IReadOnlyList<Instrument> Current { get; } = Array.AsReadOnly(Load());

    public static Instrument? Find(string code, string? version = null) =>
        Current.SingleOrDefault(instrument => instrument.Code == code && (version is null || instrument.Version == version));

    public static ScreeningScoringRule RuleFor(Instrument instrument) => (instrument.Code, instrument.Version) switch
    {
        (DemoInstrument.Code, DemoInstrument.Version) => ScreeningScoringRule.UsabilityDemo,
        ("HADS", HadsVersion) => ScreeningScoringRule.HadsWorking,
        ("PSS-10", Pss10Version) => ScreeningScoringRule.Pss10Working,
        _ => throw new InvalidOperationException("No scoring rule is registered for this instrument version.")
    };

    private static Instrument[] Load()
    {
        using var stream = typeof(InstrumentCatalog).Assembly.GetManifestResourceStream("Thrive.Application.Screening.WorkingInstrumentForms.json")
            ?? throw new InvalidOperationException("Working instrument source is missing.");
        using var document = JsonDocument.Parse(stream);
        var forms = document.RootElement.GetProperty("forms").Deserialize<Instrument[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("Working instrument source is invalid.");
        if (forms.Length != 2 || forms.Any(form => !form.IsWorkingDraft || form.IsClinicalApproved || form.PermissionsStatus != "Unverified")
            || !forms.Any(form => form.Code == "HADS" && form.Version == HadsVersion && form.Items.Length == 14)
            || !forms.Any(form => form.Code == "PSS-10" && form.Version == Pss10Version && form.Items.Length == 10))
            throw new InvalidOperationException("Working instrument metadata is inconsistent.");
        return [.. forms, DemoInstrument.Definition];
    }
}
