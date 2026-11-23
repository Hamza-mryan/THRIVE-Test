using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Thrive.Application.Screening;
using Thrive.Contracts;
using Thrive.Infrastructure.Persistence;

namespace Thrive.Tests;

public sealed class WorkingInstrumentTests
{
    [Fact]
    public async Task DevelopmentCheckListsBothCompleteBilingualWorkingForms()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateInitializedClient();
        await SignInAndConsent(client);
        var definitions = await client.GetFromJsonAsync<JsonElement>("/api/v1/instruments");
        var hads = definitions.EnumerateArray().SingleOrDefault(x => x.GetProperty("code").GetString() == "HADS");
        var pss = definitions.EnumerateArray().SingleOrDefault(x => x.GetProperty("code").GetString() == "PSS-10");
        Assert.NotEqual(JsonValueKind.Undefined, hads.ValueKind);
        Assert.NotEqual(JsonValueKind.Undefined, pss.ValueKind);
        foreach (var (definition, count) in new[] { (hads, 14), (pss, 10) })
        {
            Assert.True(definition.GetProperty("isWorkingDraft").GetBoolean());
            Assert.False(definition.GetProperty("isClinicalApproved").GetBoolean());
            Assert.Equal("Unverified", definition.GetProperty("permissionsStatus").GetString());
            Assert.Equal(count, definition.GetProperty("items").GetArrayLength());
            Assert.False(string.IsNullOrWhiteSpace(definition.GetProperty("instructionsAr").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(definition.GetProperty("instructionsEn").GetString()));
            foreach (var item in definition.GetProperty("items").EnumerateArray())
            {
                Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("promptAr").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("promptEn").GetString()));
                Assert.Equal(count == 14 ? 4 : 5, item.GetProperty("options").GetArrayLength());
            }
        }
        Assert.Contains(definitions.EnumerateArray(), x => x.GetProperty("code").GetString() == "DEMO-CHECK");
    }

    [Theory]
    [InlineData("HADS", 14, 6, 13)]
    [InlineData("PSS-10", 10, 16, 0)]
    public async Task CompleteWorkingFormResumesAndReturnsTheSameServerSnapshotFromRepeatReloadAndHistory(string code, int count, int firstScore, int secondScore)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateInitializedClient();
        await SignInAndConsent(client);
        var definition = InstrumentCatalog.Find(code)!;
        var session = await Start(client, definition);
        Assert.Equal(definition.Version, session.InstrumentVersion);
        var values = code == "HADS" ? new[] { 0, 1, 2, 3, 0, 1, 2, 3, 0, 1, 2, 3, 0, 1 } : new[] { 0, 1, 2, 3, 4, 0, 1, 2, 3, 4 };
        for (var index = 0; index < count; index++)
        {
            if (index == count - 1)
                Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/api/v1/screening/sessions/{session.Id}/submit", null)).StatusCode);
            if (index == count / 2)
            {
                // A fresh authenticated client retrieves already saved original responses, including zero.
                using var resumedClient = factory.CreateClient();
                resumedClient.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;
                var resumed = (await resumedClient.GetFromJsonAsync<SessionResponse>($"/api/v1/screening/sessions/{session.Id}"))!;
                Assert.Equal(index, resumed.Answers.Length);
                Assert.Equal(0, resumed.Answers.Single(answer => answer.ItemCode == definition.Items[0].Code).Value);
                Assert.Equal("InProgress", resumed.Status);
            }
            (await client.PutAsJsonAsync($"/api/v1/screening/sessions/{session.Id}/answers/{definition.Items[index].Code}", new AnswerRequest(values[index]))).EnsureSuccessStatusCode();
        }
        // Extra client totals are deliberately untrusted and must never override server calculation.
        var submitted = await client.PostAsJsonAsync($"/api/v1/screening/sessions/{session.Id}/submit", new { rawScore = 999, hadsAnxietyScore = 999 });
        submitted.EnsureSuccessStatusCode();
        var result = (await submitted.Content.ReadFromJsonAsync<ScreeningResultResponse>())!;
        Assert.Equal("WorkingDraft", result.State);
        Assert.True(result.IsWorkingDraft);
        Assert.False(result.IsDemo);
        Assert.Equal(definition.Version, result.RuleVersion);
        if (code == "HADS")
        {
            Assert.Null(result.RawScore); Assert.Null(result.MaxScore);
            Assert.Collection(result.Components!,
                anxiety => { Assert.Equal("HADS-A", anxiety.Code); Assert.Equal(firstScore, anxiety.RawScore); Assert.Equal(21, anxiety.MaxScore); },
                depression => { Assert.Equal("HADS-D", depression.Code); Assert.Equal(secondScore, depression.RawScore); Assert.Equal(21, depression.MaxScore); });
        }
        else
        {
            Assert.Equal(firstScore, result.RawScore); Assert.Equal(40, result.MaxScore);
            var component = Assert.Single(result.Components!);
            Assert.Equal("PSS-10", component.Code); Assert.Equal(firstScore, component.RawScore); Assert.Equal(40, component.MaxScore);
        }
        var repeated = await client.PostAsync($"/api/v1/screening/sessions/{session.Id}/submit", null);
        Assert.Equal(await submitted.Content.ReadAsStringAsync(), await repeated.Content.ReadAsStringAsync());
        var reload = (await client.GetFromJsonAsync<SessionResponse>($"/api/v1/screening/sessions/{session.Id}"))!;
        var history = Assert.Single((await client.GetFromJsonAsync<SessionResponse[]>("/api/v1/me/screenings"))!);
        Assert.Equal("Completed", reload.Status);
        Assert.Equal(count, reload.Answers.Length);
        Assert.Equal(values, definition.Items.Select(item => reload.Answers.Single(answer => answer.ItemCode == item.Code).Value));
        Assert.Equal(JsonSerializer.Serialize(result), JsonSerializer.Serialize(reload.Result));
        Assert.Equal(JsonSerializer.Serialize(result), JsonSerializer.Serialize(history.Result));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/v1/screening/sessions/{session.Id}/answers/{definition.Items[0].Code}", new AnswerRequest(3))).StatusCode);
        using var scope = factory.Services.CreateScope();
        var persisted = await scope.ServiceProvider.GetRequiredService<ThriveDbContext>().ScreeningSessions.AsNoTracking().SingleAsync();
        Assert.Equal(code == "HADS" ? null : (int?)firstScore, persisted.RawScore);
        Assert.Equal(code == "HADS" ? firstScore : (int?)null, persisted.HadsAnxietyScore);
        Assert.Equal(code == "HADS" ? secondScore : (int?)null, persisted.HadsDepressionScore);
    }

    [Theory]
    [InlineData("HADS")]
    [InlineData("PSS-10")]
    public async Task MissingOrNullResponseIsNotSilentlySavedAsAnExplicitZero(string code)
    {
        using var factory = new ApiFactory(); using var client = factory.CreateInitializedClient();
        await SignInAndConsent(client);
        var definition = InstrumentCatalog.Find(code)!;
        var session = await Start(client, definition);
        var route = $"/api/v1/screening/sessions/{session.Id}/answers/{definition.Items[0].Code}";
        foreach (var invalidBody in new[] { "{}", "{\"value\":null}" })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsync(route, new StringContent(invalidBody, Encoding.UTF8, "application/json"))).StatusCode);
        var unchanged = (await client.GetFromJsonAsync<SessionResponse>($"/api/v1/screening/sessions/{session.Id}"))!;
        Assert.Empty(unchanged.Answers);
        (await client.PutAsJsonAsync(route, new AnswerRequest(0))).EnsureSuccessStatusCode();
        var saved = (await client.GetFromJsonAsync<SessionResponse>($"/api/v1/screening/sessions/{session.Id}"))!;
        Assert.Equal(0, Assert.Single(saved.Answers).Value);
    }

    [Theory]
    [InlineData("HADS")]
    [InlineData("PSS-10")]
    public async Task ExactVersionInvalidOptionsAndIncompleteResponsesAreEnforced(string code)
    {
        using var factory = new ApiFactory(); using var client = factory.CreateInitializedClient();
        await SignInAndConsent(client);
        var definition = InstrumentCatalog.Find(code)!;
        var exact = (await client.GetFromJsonAsync<Instrument>($"/api/v1/instruments/{code}/versions/{definition.Version}"))!;
        Assert.Equal(definition.Version, exact.Version);
        Assert.Equal(definition.Items.Length, exact.Items.Length);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/instruments/{code}/versions/unknown-version")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/v1/screening/sessions", new StartSessionRequest(code, "stale-version"))).StatusCode);
        var session = await Start(client, definition);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/api/v1/screening/sessions/{session.Id}/submit", null)).StatusCode);
        foreach (var invalid in new[] { -1, code == "HADS" ? 4 : 5 })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/v1/screening/sessions/{session.Id}/answers/{definition.Items[0].Code}", new AnswerRequest(invalid))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/v1/screening/sessions/{session.Id}/answers/unknown-item", new AnswerRequest(0))).StatusCode);
        (await client.PutAsJsonAsync($"/api/v1/screening/sessions/{session.Id}/answers/{definition.Items[0].Code}", new AnswerRequest(0))).EnsureSuccessStatusCode();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ThriveDbContext>();
            var stored = await db.ScreeningSessions.SingleAsync();
            stored.InstrumentVersion = "unsupported-preserved-version";
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/v1/screening/sessions/{session.Id}/answers/{definition.Items[1].Code}", new AnswerRequest(1))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/v1/screening/sessions/{session.Id}/submit", null)).StatusCode);
        var preserved = (await client.GetFromJsonAsync<SessionResponse>($"/api/v1/screening/sessions/{session.Id}"))!;
        Assert.Single(preserved.Answers); Assert.Equal(0, preserved.Answers[0].Value);
        Assert.Equal("unsupported-preserved-version", preserved.InstrumentVersion);
    }

    [Theory]
    [InlineData("HADS")]
    [InlineData("PSS-10")]
    public async Task CompletedUnsupportedVersionRemainsPreservedWithoutInventingOrRecalculatingResults(string code)
    {
        using var factory = new ApiFactory(); using var client = factory.CreateInitializedClient();
        await SignInAndConsent(client);
        var definition = InstrumentCatalog.Find(code)!;
        var session = await Start(client, definition);
        foreach (var item in definition.Items)
            (await client.PutAsJsonAsync($"/api/v1/screening/sessions/{session.Id}/answers/{item.Code}", new AnswerRequest(1))).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/v1/screening/sessions/{session.Id}/submit", null)).EnsureSuccessStatusCode();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ThriveDbContext>();
            var stored = await db.ScreeningSessions.SingleAsync();
            stored.InstrumentVersion = "archived-unavailable-version";
            await db.SaveChangesAsync();
        }
        var restored = (await client.GetFromJsonAsync<SessionResponse>($"/api/v1/screening/sessions/{session.Id}"))!;
        Assert.Equal("Completed", restored.Status);
        Assert.Equal(definition.Items.Length, restored.Answers.Length);
        Assert.Equal("UnavailableVersion", restored.Result!.State);
        Assert.Null(restored.Result.RawScore); Assert.Null(restored.Result.MaxScore);
        Assert.Empty(restored.Result.Components!);
        var repeated = await client.PostAsync($"/api/v1/screening/sessions/{session.Id}/submit", null);
        repeated.EnsureSuccessStatusCode();
        Assert.Equal("UnavailableVersion", (await repeated.Content.ReadFromJsonAsync<ScreeningResultResponse>())!.State);
        using var verifyScope = factory.Services.CreateScope();
        var preserved = await verifyScope.ServiceProvider.GetRequiredService<ThriveDbContext>().ScreeningSessions.AsNoTracking().SingleAsync();
        Assert.Equal(code == "HADS" ? null : (int?)18, preserved.RawScore);
        Assert.Equal(code == "HADS" ? 7 : (int?)null, preserved.HadsAnxietyScore);
        Assert.Equal(code == "HADS" ? 7 : (int?)null, preserved.HadsDepressionScore);
    }

    [Theory]
    [InlineData("student-b")]
    [InlineData("student-other-university")]
    [InlineData("admin")]
    public async Task WorkingSessionsDoNotBypassUserUniversityOrRoleIsolation(string otherPersona)
    {
        using var factory = new ApiFactory(); using var client = factory.CreateInitializedClient();
        await SignInAndConsent(client);
        var definition = InstrumentCatalog.Find("HADS")!;
        var session = await Start(client, definition);
        await SignIn(client, otherPersona);
        if (otherPersona != "admin") await Consent(client);
        var expected = otherPersona == "admin" ? HttpStatusCode.Forbidden : HttpStatusCode.NotFound;
        Assert.Equal(expected, (await client.GetAsync($"/api/v1/screening/sessions/{session.Id}")).StatusCode);
        Assert.Equal(expected, (await client.PutAsJsonAsync($"/api/v1/screening/sessions/{session.Id}/answers/HADS-01", new AnswerRequest(0))).StatusCode);
        Assert.Equal(expected, (await client.PostAsync($"/api/v1/screening/sessions/{session.Id}/submit", null)).StatusCode);
        if (otherPersona == "admin")
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/instruments/HADS/versions/{definition.Version}")).StatusCode);
        else
            Assert.Empty((await client.GetFromJsonAsync<SessionResponse[]>("/api/v1/me/screenings"))!);
    }

    [Fact]
    public async Task WithdrawalBlocksDefinitionStartResumeAnswerSubmitAndHistory()
    {
        using var factory = new ApiFactory(); using var client = factory.CreateInitializedClient();
        await SignIn(client, "student-a");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/instruments")).StatusCode);
        await Consent(client);
        var definition = InstrumentCatalog.Find("PSS-10")!;
        var session = await Start(client, definition);
        (await client.PostAsync("/api/v1/me/consents/withdraw", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/instruments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/instruments/PSS-10/versions/{definition.Version}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/v1/screening/sessions", new StartSessionRequest("PSS-10", definition.Version))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/screening/sessions/{session.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/v1/screening/sessions/{session.Id}/answers/PSS10-01", new AnswerRequest(0))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/api/v1/screening/sessions/{session.Id}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/me/screenings")).StatusCode);
    }

    [Theory]
    [InlineData("Development", false)]
    [InlineData("Production", true)]
    public async Task WorkingFormsRemainInaccessibleOutsideExplicitDevelopmentIdentity(string environment, bool enabled)
    {
        using var factory = new ApiFactory(enabled, environment); using var client = factory.CreateInitializedClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/instruments")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/v1/instruments/HADS/versions/{InstrumentCatalog.HadsVersion}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/screening/sessions", new StartSessionRequest("HADS", InstrumentCatalog.HadsVersion))).StatusCode);
        var login = await client.PostAsJsonAsync("/api/v1/development/session", new { persona = "student-a" });
        Assert.True(login.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.NotFound);
    }

    private static async Task<SessionResponse> Start(HttpClient client, Instrument definition)
    {
        var response = await client.PostAsJsonAsync("/api/v1/screening/sessions", new StartSessionRequest(definition.Code, definition.Version));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SessionResponse>())!;
    }

    private static async Task SignInAndConsent(HttpClient client, string persona = "student-a")
    {
        await SignIn(client, persona);
        await Consent(client);
    }

    private static async Task SignIn(HttpClient client, string persona)
    {
        var login = await client.PostAsJsonAsync("/api/v1/development/session", new { persona });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private static async Task Consent(HttpClient client)
    {
        var policy = await client.GetFromJsonAsync<JsonElement>("/api/v1/consent-policies/current");
        var consent = await client.PutAsJsonAsync("/api/v1/me/consents", new { policyVersion = policy.GetProperty("version").GetString(), serviceUse = true, researchUse = false });
        Assert.Equal(HttpStatusCode.OK, consent.StatusCode);
    }
}
