using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ysa14.Business.Helpers;
using Ysa14.Business.Services;
using Ysa14.WebApi.Host.Authorization;
using Xunit;

namespace Ysa14.Tests.Support;

/// <summary>
/// A fact that needs the Dev database. Set YSA14_TEST_DB to its connection string (Windows auth, for example
/// Server=DESKTOP-GAHBRKG;Database=SOS_YSA14SP;Integrated Security=True;TrustServerCertificate=True) to run it.
/// Never point it at Prod: the tests write rows and then delete them.
/// </summary>
public sealed class DbFactAttribute : FactAttribute
{
    public DbFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(ApiFixture.ConnectionString))
            Skip = "Set YSA14_TEST_DB to the Dev database connection string to run the integration tests.";
        else if (ApiFixture.ConnectionString.Contains("SOLITMDB001", StringComparison.OrdinalIgnoreCase))
            Skip = "YSA14_TEST_DB points at Prod. The integration tests only run against Dev.";
    }
}

/// <summary>
/// Runs the real API in memory against the Dev database, with the real Cloudflare Access handler checking tokens
/// signed by a test key. Every row a test creates is tracked and deleted at the end.
/// </summary>
public class ApiFixture : WebApplicationFactory<Program>
{
    public static string? ConnectionString => Environment.GetEnvironmentVariable("YSA14_TEST_DB");

    public AccessTokens Tokens { get; } = new();
    public string AdminEmail { get; } = $"ysa14-test-admin-{Guid.NewGuid():N}@example.test";
    public string MemberEmail { get; } = $"ysa14-test-member-{Guid.NewGuid():N}@example.test";
    public string SuperAdminEmail { get; } = $"ysa14-test-super-{Guid.NewGuid():N}@example.test";
    public string ManagedEmail { get; } = $"ysa14-test-managed-{Guid.NewGuid():N}@example.test";
    /// <summary>A SuperAdmin with YSA.AppUsers.CanReadNotes: reads the bishop's private notes.</summary>
    public string BishopEmail { get; } = $"ysa14-test-bishop-{Guid.NewGuid():N}@example.test";

    /// <summary>Access:RequireListed for this API: only emails with an active YSA.AppUsers row may use it.</summary>
    protected virtual bool RequireListed => false;

    private readonly List<string> _proxies = [];
    private bool _adminSeeded;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = ConnectionString,
            ["Access:TeamDomain"] = AccessTokens.TeamDomain,
            ["Access:Audience"] = AccessTokens.Audience,
            ["Access:DevEmail"] = "",
            ["Access:RequireListed"] = RequireListed ? "true" : "false",
            // The public request page: on, and open far ahead so the tests can use dates in 2099.
            ["Booking:PublicKey"] = PublicKey,
            ["Booking:MaxDaysAhead"] = "40000",
            ["Booking:MaxPending"] = "100000",
            // The scheduled jobs' key (the Worker's JOB_KEY).
            ["Jobs:Key"] = JobKey,
        }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IAccessKeyStore>();
            services.AddSingleton<IAccessKeyStore>(new TestKeyStore(Tokens));
            // WhatsApp never really sends from the tests: this records what would have gone out.
            services.RemoveAll<IWhatsAppSender>();
            services.AddSingleton<IWhatsAppSender>(WhatsApp);
        });
    }

    /// <summary>A client signed in as <paramref name="email"/>; writes carry the app header unless told not to.</summary>
    public HttpClient ClientFor(string? email, bool appHeader = true)
    {
        EnsureAdmin();
        var client = CreateClient();
        if (email is not null) client.DefaultRequestHeaders.Add(CloudflareAccessHandler.TokenHeader, Tokens.Create(email));
        if (appHeader) client.DefaultRequestHeaders.Add("X-Requested-With", "ysa14");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    /// <summary>The key the Worker's schedule sends to /api/jobs.</summary>
    public string JobKey { get; } = $"test-job-key-{Guid.NewGuid():N}";

    /// <summary>The WhatsApp messages the API "sent".</summary>
    public FakeWhatsApp WhatsApp { get; } = new();

    /// <summary>The Worker's schedule: no sign-in, the job key (unless told not to) and the app header.</summary>
    public HttpClient JobClient(bool key = true)
    {
        EnsureAdmin();
        var client = CreateClient();
        if (key) client.DefaultRequestHeaders.Add("X-Ysa14-Job-Key", JobKey);
        client.DefaultRequestHeaders.Add("X-Requested-With", "ysa14");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    /// <summary>The key the Worker sends to the public request page's endpoints.</summary>
    public string PublicKey { get; } = $"test-public-key-{Guid.NewGuid():N}";

    /// <summary>
    /// A visitor of the public request page, as the Worker forwards it: no sign-in, the public key and the app header,
    /// and its own address (each test uses a new one, so the per-visitor rate limits never mix).
    /// </summary>
    public HttpClient PublicClient(bool key = true, string? ip = null)
    {
        EnsureAdmin();
        var client = CreateClient();
        if (key) client.DefaultRequestHeaders.Add("X-Ysa14-Public-Key", PublicKey);
        client.DefaultRequestHeaders.Add("X-Ysa14-Client-IP", ip ?? $"203.0.113.{Random.Shared.Next(1, 255)}-{Guid.NewGuid():N}");
        client.DefaultRequestHeaders.Add("X-Requested-With", "ysa14");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    /// <summary>A new proxy, remembered for cleanup.</summary>
    public string NewProxy(string prefix)
    {
        var p = ProxyIds.New(prefix);
        lock (_proxies) _proxies.Add(p);
        return p;
    }

    public void Track(string proxy)
    {
        lock (_proxies) _proxies.Add(proxy);
    }

    private readonly List<string> _nodes = [];
    private readonly List<string> _days = [];
    private readonly List<string> _tokens = [];
    private readonly List<string> _providerEmails = [];

    /// <summary>
    /// The email of a doctor or dentist this test class signed up on the public page (the API makes its proxy), deleted
    /// at the end with what hangs off it. Only this class's own: another class's cleanup must never take it away mid-test.
    /// </summary>
    public string TrackProviderEmail(string email)
    {
        lock (_providerEmails) _providerEmails.Add(email);
        return email;
    }

    /// <summary>
    /// A day change (yyyy-MM-dd, in 2099) this test class made, deleted at the end. Only this class's own: the test
    /// classes run in parallel, and one class's cleanup must never take away another's hours while it runs.
    /// </summary>
    public string TrackDay(string date)
    {
        lock (_days) _days.Add(date);
        return date;
    }

    /// <summary>A request made on the public page (its proxy comes from the API), by its status link token.</summary>
    public string TrackToken(string token)
    {
        lock (_tokens) _tokens.Add(Guid.Parse(token).ToString("D"));
        return token;
    }

    /// <summary>A fresh calling catalog node code, deleted (with any test node under it) when the tests finish.</summary>
    public string NewNodeCode(string prefix = "t")
    {
        var code = $"{prefix}_{Guid.NewGuid():N}"[..Math.Min(40, prefix.Length + 21)];
        lock (_nodes) _nodes.Add(code);
        return code;
    }

    private void EnsureAdmin()
    {
        if (_adminSeeded) return;
        using var cn = new SqlConnection(ConnectionString);
        cn.Open();
        using var cmd = new SqlCommand("""
            INSERT INTO YSA.AppUsers (Email, DisplayName, Role) VALUES (@e, N'Test admin', 'Admin'), (@s, N'Test super', 'SuperAdmin');
            INSERT INTO YSA.AppUsers (Email, DisplayName, Role, CanReadNotes) VALUES (@b, N'Test bishop', 'SuperAdmin', 1);
            """, cn);
        cmd.Parameters.AddWithValue("@e", AdminEmail);
        cmd.Parameters.AddWithValue("@s", SuperAdminEmail);
        cmd.Parameters.AddWithValue("@b", BishopEmail);
        cmd.ExecuteNonQuery();
        _adminSeeded = true;
    }

    public override async ValueTask DisposeAsync()
    {
        if (!string.IsNullOrWhiteSpace(ConnectionString))
        {
            await using var cn = new SqlConnection(ConnectionString);
            await cn.OpenAsync();
            const string sql = """
                DECLARE @p TABLE (Proxy varchar(100) PRIMARY KEY);
                INSERT INTO @p SELECT value FROM OPENJSON(@list);
                DELETE i FROM YSA.AgendaItems i JOIN YSA.Agendas a ON a.AgendaID = i.AgendaId WHERE a.Proxy IN (SELECT Proxy FROM @p);
                DELETE x FROM YSA.AgendaActions x JOIN YSA.Agendas a ON a.AgendaID = x.AgendaId WHERE a.Proxy IN (SELECT Proxy FROM @p);
                DELETE FROM YSA.Agendas WHERE Proxy IN (SELECT Proxy FROM @p);
                UPDATE YSA.Callings SET LinkedCallingId = NULL WHERE Proxy IN (SELECT Proxy FROM @p);
                IF OBJECT_ID(N'YSA.CallingHistory', N'U') IS NOT NULL
                    DELETE h FROM YSA.CallingHistory h JOIN YSA.Callings c ON c.CallingID = h.CallingId WHERE c.Proxy IN (SELECT Proxy FROM @p);
                DELETE FROM YSA.Callings WHERE Proxy IN (SELECT Proxy FROM @p);
                DELETE FROM YSA.Talks WHERE Proxy IN (SELECT Proxy FROM @p)
                    OR MemberId IN (SELECT MemberID FROM YSA.Members WHERE Proxy IN (SELECT Proxy FROM @p))
                    OR TalkTopicId IN (SELECT TalkTopicID FROM YSA.TalkTopics WHERE Proxy IN (SELECT Proxy FROM @p));
                DELETE FROM YSA.TalkTopics WHERE Proxy IN (SELECT Proxy FROM @p);
                DELETE FROM YSA.BishopricMessages WHERE Proxy IN (SELECT Proxy FROM @p);
                DELETE c FROM YSA.SyncChanges c JOIN YSA.SyncRuns r ON r.SyncRunID = c.SyncRunId WHERE r.Proxy IN (SELECT Proxy FROM @p);
                DELETE FROM YSA.SyncRuns WHERE Proxy IN (SELECT Proxy FROM @p);
                -- Requests from the public page in the tests: their proxies are made by the API, so they go by token.
                INSERT INTO @p SELECT Proxy FROM YSA.Appointments WHERE RequestToken IN (SELECT TRY_CONVERT(uniqueidentifier, value) FROM OPENJSON(@tokens))
                    AND Proxy NOT IN (SELECT Proxy FROM @p);
                DELETE FROM YSA.MemberNotes WHERE Proxy IN (SELECT Proxy FROM @p)
                    OR MemberId IN (SELECT MemberID FROM YSA.Members WHERE Proxy IN (SELECT Proxy FROM @p))
                    OR AppointmentId IN (SELECT AppointmentID FROM YSA.Appointments WHERE Proxy IN (SELECT Proxy FROM @p));
                DELETE FROM YSA.Appointments WHERE Proxy IN (SELECT Proxy FROM @p)
                    OR MemberId IN (SELECT MemberID FROM YSA.Members WHERE Proxy IN (SELECT Proxy FROM @p));
                DELETE FROM YSA.SacramentPrograms WHERE Proxy IN (SELECT Proxy FROM @p);
                -- A series' other dates get their proxies from the API: they go with the tracked first one.
                DELETE FROM YSA.CalendarEvents WHERE Proxy IN (SELECT Proxy FROM @p)
                    OR SeriesKey IN (SELECT SeriesKey FROM YSA.CalendarEvents WHERE SeriesKey IS NOT NULL AND Proxy IN (SELECT Proxy FROM @p));
                -- The mentorship program: what hangs off a tracked person, goal or post, then the people. The board rows the
                -- API made for tracked PMs go with them.
                DELETE c FROM YSA.MentorshipCheckIns c JOIN YSA.MentorshipGoals g ON g.MentorshipGoalID = c.GoalId
                    JOIN YSA.MentorshipPeople mp ON mp.MentorshipPersonID = g.PersonId
                    WHERE c.Proxy IN (SELECT Proxy FROM @p) OR g.Proxy IN (SELECT Proxy FROM @p) OR mp.Proxy IN (SELECT Proxy FROM @p);
                DELETE g FROM YSA.MentorshipGoals g JOIN YSA.MentorshipPeople mp ON mp.MentorshipPersonID = g.PersonId
                    WHERE g.Proxy IN (SELECT Proxy FROM @p) OR mp.Proxy IN (SELECT Proxy FROM @p);
                DELETE x FROM YSA.MentorshipPlans x JOIN YSA.MentorshipPeople mp ON mp.MentorshipPersonID = x.PersonId
                    WHERE x.Proxy IN (SELECT Proxy FROM @p) OR mp.Proxy IN (SELECT Proxy FROM @p);
                -- The mission papers: this class's test providers (tracked proxies, or emails signed up on the public page), and
                -- what hangs off them or off a tracked PM.
                IF OBJECT_ID(N'YSA.MedicalProviders', N'U') IS NOT NULL
                BEGIN
                    DECLARE @prov TABLE (ID int PRIMARY KEY);
                    DECLARE @pms TABLE (ID int PRIMARY KEY);
                    INSERT INTO @prov SELECT MedicalProviderID FROM YSA.MedicalProviders
                        WHERE Proxy IN (SELECT Proxy FROM @p) OR Email IN (SELECT value FROM OPENJSON(@providerEmails));
                    INSERT INTO @pms SELECT MentorshipPersonID FROM YSA.MentorshipPeople WHERE Proxy IN (SELECT Proxy FROM @p);
                    DELETE FROM YSA.MedicalProviderReviews WHERE Proxy IN (SELECT Proxy FROM @p)
                        OR ProviderId IN (SELECT ID FROM @prov) OR PersonId IN (SELECT ID FROM @pms);
                    DELETE FROM YSA.MedicalForms WHERE Proxy IN (SELECT Proxy FROM @p)
                        OR ProviderId IN (SELECT ID FROM @prov) OR PersonId IN (SELECT ID FROM @pms);
                    DELETE FROM YSA.MissionPapers WHERE PersonId IN (SELECT ID FROM @pms)
                        OR DoctorId IN (SELECT ID FROM @prov) OR DentistId IN (SELECT ID FROM @prov);
                    DELETE FROM YSA.MedicalPractices WHERE ProviderId IN (SELECT ID FROM @prov);
                    DELETE FROM YSA.MedicalProviders WHERE MedicalProviderID IN (SELECT ID FROM @prov);
                END;
                DELETE x FROM YSA.MentorshipPosts x JOIN YSA.MentorshipPeople mp ON mp.MentorshipPersonID = x.GroupMentorId
                    WHERE x.Proxy IN (SELECT Proxy FROM @p) OR mp.Proxy IN (SELECT Proxy FROM @p);
                INSERT INTO @p SELECT c.Proxy FROM YSA.MissionaryCandidates c
                    JOIN YSA.MentorshipPeople mp ON mp.MissionaryCandidateId = c.MissionaryCandidateID
                    WHERE mp.Proxy IN (SELECT Proxy FROM @p) AND c.Proxy NOT IN (SELECT Proxy FROM @p);
                UPDATE YSA.MentorshipPeople SET MentorId = NULL, ManagerId = NULL, MissionaryCandidateId = NULL WHERE Proxy IN (SELECT Proxy FROM @p);
                DELETE FROM YSA.MentorshipPeople WHERE Proxy IN (SELECT Proxy FROM @p);
                DELETE FROM YSA.MissionaryCandidates WHERE Proxy IN (SELECT Proxy FROM @p);
                DELETE FROM YSA.NewConverts WHERE Proxy IN (SELECT Proxy FROM @p);
                DELETE FROM YSA.Members WHERE Proxy IN (SELECT Proxy FROM @p);
                DELETE FROM YSA.Photos WHERE Proxy IN (SELECT Proxy FROM @p);
                DELETE FROM YSA.AppUsers WHERE Email IN (@admin, @member, @super, @managed, @bishop);
                DECLARE @n TABLE (Code varchar(40) PRIMARY KEY);
                INSERT INTO @n SELECT value FROM OPENJSON(@nodes);
                IF OBJECT_ID(N'YSA.CallingHistory', N'U') IS NOT NULL
                    DELETE h FROM YSA.CallingHistory h JOIN YSA.Callings c ON c.CallingID = h.CallingId
                    WHERE c.CallingNodeId IN (SELECT CallingNodeID FROM YSA.CallingNodes WHERE Code IN (SELECT Code FROM @n));
                DELETE FROM YSA.Callings WHERE CallingNodeId IN (SELECT CallingNodeID FROM YSA.CallingNodes WHERE Code IN (SELECT Code FROM @n));
                -- Appointment reasons and day changes made by this test class (codes from NewNodeCode, dates in 2099).
                DELETE FROM YSA.Appointments WHERE AppointmentReasonId IN (SELECT AppointmentReasonID FROM YSA.AppointmentReasons WHERE Code IN (SELECT Code FROM @n));
                DELETE FROM YSA.AppointmentReasons WHERE Code IN (SELECT Code FROM @n);
                DELETE FROM YSA.AppointmentDays WHERE DayDate IN (SELECT TRY_CONVERT(date, value) FROM OPENJSON(@days)) AND DayDate >= '20990101';
                DECLARE @g int = 0;
                WHILE @g < 20 AND EXISTS (SELECT 1 FROM YSA.CallingNodes WHERE Code IN (SELECT Code FROM @n))
                BEGIN
                    DELETE x FROM YSA.CallingNodes x
                    WHERE x.Code IN (SELECT Code FROM @n)
                      AND NOT EXISTS (SELECT 1 FROM YSA.CallingNodes c WHERE c.ParentId = x.CallingNodeID);
                    SET @g += 1;
                END;
                """;
            await using var cmd = new SqlCommand(sql, cn);
            cmd.Parameters.AddWithValue("@list", System.Text.Json.JsonSerializer.Serialize(_proxies));
            cmd.Parameters.AddWithValue("@admin", AdminEmail);
            cmd.Parameters.AddWithValue("@member", MemberEmail);
            cmd.Parameters.AddWithValue("@super", SuperAdminEmail);
            cmd.Parameters.AddWithValue("@managed", ManagedEmail);
            cmd.Parameters.AddWithValue("@bishop", BishopEmail);
            cmd.Parameters.AddWithValue("@nodes", System.Text.Json.JsonSerializer.Serialize(_nodes));
            cmd.Parameters.AddWithValue("@days", System.Text.Json.JsonSerializer.Serialize(_days));
            cmd.Parameters.AddWithValue("@tokens", System.Text.Json.JsonSerializer.Serialize(_tokens));
            cmd.Parameters.AddWithValue("@providerEmails", System.Text.Json.JsonSerializer.Serialize(_providerEmails));
            await cmd.ExecuteNonQueryAsync();
        }
        await base.DisposeAsync();
    }
}

/// <summary>The API with Access:RequireListed on: the bishopric's access list decides who may use the app.</summary>
public sealed class RequireListedApiFixture : ApiFixture
{
    protected override bool RequireListed => true;
}

/// <summary>A WhatsApp that only remembers: (to, template, body variables) for each message.</summary>
public sealed class FakeWhatsApp : IWhatsAppSender
{
    private readonly List<(string To, string Template, IReadOnlyList<string> Parameters)> _sent = [];

    public bool Enabled => true;

    public IReadOnlyList<(string To, string Template, IReadOnlyList<string> Parameters)> SentTo(string toE164)
    {
        lock (_sent) return _sent.Where(m => m.To == toE164).ToList();
    }

    public Task<WhatsAppResult> SendTemplateAsync(string toE164, string template, string language, IReadOnlyList<string> bodyParameters,
        CancellationToken cancellationToken = default)
    {
        lock (_sent) _sent.Add((toE164, template, bodyParameters));
        return Task.FromResult(new WhatsAppResult(true, "wamid.test", null));
    }
}
