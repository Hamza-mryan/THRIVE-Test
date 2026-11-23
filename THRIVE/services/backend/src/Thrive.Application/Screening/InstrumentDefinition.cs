namespace Thrive.Application.Screening;

public sealed record InstrumentOption(int Value, string LabelAr, string LabelEn);
public sealed record InstrumentItem(string Code, string PromptAr, string PromptEn, InstrumentOption[] Options);
public sealed record Instrument(string Code, string TitleAr, string TitleEn, string Version, bool IsDemo, InstrumentItem[] Items)
{
    public string DescriptionAr { get; init; } = "";
    public string DescriptionEn { get; init; } = "";
    public string InstructionsAr { get; init; } = "";
    public string InstructionsEn { get; init; } = "";
    public bool IsWorkingDraft { get; init; }
    public bool IsClinicalApproved { get; init; }
    public string PermissionsStatus { get; init; } = "Unverified";
}
