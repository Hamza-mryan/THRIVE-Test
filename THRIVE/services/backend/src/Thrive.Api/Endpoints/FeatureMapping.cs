using Thrive.Contracts;
using Thrive.Domain.Catalog;
using Thrive.Domain.Referrals;
using Thrive.Domain.Screening;
using Thrive.Application.Screening;

namespace Thrive.Api.Endpoints;

public static class FeatureMapping
{
    public static ScreeningResultResponse Result(ScreeningSession x)
    {
        if (x.InstrumentCode == DemoInstrument.Code && x.InstrumentVersion == DemoInstrument.Version && x.RawScore is not null)
            return new(x.Id, x.InstrumentCode, "Demo", x.RawScore, 6, x.InstrumentVersion,
                "تم تسجيل إجابات الجولة التجريبية. المجموع تقني فقط ولا يمثل فحصًا نفسيًا أو تشخيصًا أو مستوى خطر.",
                "The development usability responses were recorded. This technical total is not a mental-health screen, diagnosis or risk level.", x.CompletedAtUtc!.Value, true);

        var instrument = InstrumentCatalog.Find(x.InstrumentCode, x.InstrumentVersion);
        ScreeningScoreComponentResponse[] components = (x.InstrumentCode, instrument, x.HadsAnxietyScore, x.HadsDepressionScore, x.RawScore) switch
        {
            ("HADS", not null, int anxiety, int depression, _) =>
                [new("HADS-A", "القلق (HADS-A)", "Anxiety (HADS-A)", anxiety, 21), new("HADS-D", "أعراض الاكتئاب (HADS-D)", "Depressive symptoms (HADS-D)", depression, 21)],
            ("PSS-10", not null, _, _, int total) =>
                [new("PSS-10", "الضغط النفسي المُدرَك (PSS-10)", "Perceived stress (PSS-10)", total, 40)],
            _ => []
        };
        if (components.Length == 0)
            return new(x.Id, x.InstrumentCode, "UnavailableVersion", null, null, x.InstrumentVersion,
                "هذه النسخة من النتيجة غير متاحة للعرض. احتُفظ بالسجل دون إعادة احتساب أو تفسير.",
                "This result version is unavailable for display. The record was preserved without recalculation or interpretation.", x.CompletedAtUtc!.Value, false, [], true);
        return new(x.Id, x.InstrumentCode, "WorkingDraft", x.InstrumentCode == "HADS" ? null : x.RawScore, x.InstrumentCode == "HADS" ? null : 40, x.InstrumentVersion,
            "حُفظت الدرجات الخام لنسخة العمل. الصياغة العربية ترجمة عمل غير معتمدة؛ هذه النتائج للمراجعة في Test وليست تشخيصًا أو مستوى خطر، ولا تقدم تفسيرًا سريريًا.",
            "Raw working-form scores were saved. The Arabic wording is an unvalidated working translation. These Test results are for review, not a diagnosis or risk level, and provide no clinical interpretation.", x.CompletedAtUtc!.Value, false, components, true);
    }
    public static SessionResponse Session(ScreeningSession x) => new(x.Id, x.InstrumentCode, x.InstrumentVersion, x.CompletedAtUtc is null ? "InProgress" : "Completed", x.StartedAtUtc, x.CompletedAtUtc, x.Answers.Select(a => new AnswerResponse(a.ItemCode, a.Value)).ToArray(), x.CompletedAtUtc is null ? null : Result(x));
    public static ServiceResponse Service(UniversityService x) => new(x.Id, x.Level, x.NameAr, x.NameEn, x.DescriptionAr, x.DescriptionEn, x.HoursAr, x.HoursEn, x.LocationAr, x.LocationEn, x.BookingMethod, x.ContactUrl, x.IsDemo, x.Verified, x.Active, x.Phone, x.Email, x.Specialty, x.Source);
    public static ResourceResponse Resource(GuideResource x) => new(x.Id, x.Slug, x.TitleAr, x.TitleEn, x.SummaryAr, x.SummaryEn, x.BodyAr, x.BodyEn, x.Category, x.Source, x.ReviewedAtUtc, x.Version, x.IsDemo, x.Published);
    public static ReferralResponse Referral(Referral x) => new(x.Id, x.ServiceId, x.ServiceNameAr, x.ServiceNameEn, x.Level, x.Status, x.CreatedAtUtc, x.UpdatedAtUtc, x.IsDemo);
}
