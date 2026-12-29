using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NVL9.DSM.Core;
using NVL9.DSM.Core.Codes;
using NVL9.DSM.Core.Models;
using Ysa14.Business.Dsm;
using Ysa14.Business.Helpers;
using Ysa14.Business.Security;
using Ysa14.Business.Services;
using Ysa14.Data.Models.YSA;
using Ysa14.DataAccess;

namespace Ysa14.Business.Facades;

/// <summary>When one step of a future missionary's paperwork was done, and a note.</summary>
public sealed class PaperStepDoc
{
    /// <summary>"yyyy-MM-dd", or null while it is not done.</summary>
    public string? On { get; set; }
    public string? Note { get; set; }
}

/// <summary>An exam form: a blank one any doctor or dentist downloads, or a completed one on a future missionary's profile.
/// Also a provider's invoice for a future missionary (kind invoice), which only the bishopric, the clerks and the provider
/// who uploaded it see: never the future missionary, their mentor or manager.</summary>
public sealed class MedicalFormDoc
{
    public string Id { get; set; } = "";
    /// <summary>physical, dental or invoice.</summary>
    public string Kind { get; set; } = "";
    /// <summary>Only for whoever may open it.</summary>
    public string? FileName { get; set; }
    public string? ContentType { get; set; }
    public int SizeBytes { get; set; }
    public long Uploaded { get; set; }
    /// <summary>Who uploaded it (the provider's name, or the clerk's).</summary>
    public string? UploadedBy { get; set; }
    /// <summary>When the bishopric or a clerk first downloaded it (ms), and who. Null: not yet.</summary>
    public long? Retrieved { get; set; }
    public string? RetrievedBy { get; set; }
    /// <summary>May the person asking download it.</summary>
    public bool CanOpen { get; set; }
    public bool CanDelete { get; set; }
}

/// <summary>A practice (office) where a provider sees patients.</summary>
public sealed class MedicalPracticeDoc
{
    /// <summary>YSMO. Saving: empty for a new one.</summary>
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Street { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Zip { get; set; }
    public string? Phone { get; set; }
}

/// <summary>What a future missionary thought of a provider.</summary>
public sealed class ProviderReviewDoc
{
    public string Id { get; set; } = "";
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public long Created { get; set; }
    /// <summary>Written by the person asking.</summary>
    public bool Mine { get; set; }
    /// <summary>Only for the bishopric and the clerks: who wrote it, and whether the bishopric hid it.</summary>
    public string? Author { get; set; }
    public bool? Hidden { get; set; }
}

/// <summary>A doctor or dentist (YSA.MedicalProviders) with their practices and reviews.</summary>
public sealed class MedicalProviderDoc
{
    /// <summary>YSMD. Saving a new one: an id made by the page.</summary>
    public string Id { get; set; } = "";
    /// <summary>doctor or dentist.</summary>
    public string? Kind { get; set; }
    public string? Name { get; set; }
    public string? Credentials { get; set; }
    public string? Phone { get; set; }
    public string? Languages { get; set; }
    public string? About { get; set; }
    public List<MedicalPracticeDoc> Practices { get; set; } = [];
    /// <summary>Answer only: the average of the visible reviews (null without reviews) and how many.</summary>
    public double? Rating { get; set; }
    public int ReviewCount { get; set; }
    public List<ProviderReviewDoc> Reviews { get; set; } = [];
    // Only for the bishopric, the clerks and the provider themselves:
    public string? Email { get; set; }
    public string? LicenseNumber { get; set; }
    public string? LicenseState { get; set; }
    /// <summary>pending, approved or declined.</summary>
    public string? Status { get; set; }
    public string? DecisionNote { get; set; }
    public string? DecidedBy { get; set; }
    public long? Decided { get; set; }
    /// <summary>public (the sign-up page) or staff.</summary>
    public string? Source { get; set; }
    public long? Created { get; set; }
    /// <summary>Answer only: may the person asking change it.</summary>
    public bool CanEdit { get; set; }
    /// <summary>Public sign-up only: left empty by people, filled by bots (a hidden field).</summary>
    public string? Website { get; set; }
}

/// <summary>A future missionary's papers, as the person asking may see them.</summary>
public sealed class MissionPaperPersonDoc
{
    /// <summary>The PM (YSMP).</summary>
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>The email they sign in with (for the bishopric, the clerks and their providers).</summary>
    public string? Email { get; set; }
    public string? MentorName { get; set; }
    public Dictionary<string, PaperStepDoc> Steps { get; set; } = [];
    public string? DoctorId { get; set; }
    public string? DoctorPracticeId { get; set; }
    public string? DentistId { get; set; }
    public string? DentistPracticeId { get; set; }
    public List<MedicalFormDoc> Forms { get; set; } = [];
    /// <summary>May change the steps and the doctor and dentist (the PM, their mentor and manager, the bishopric, the clerks).</summary>
    public bool CanEdit { get; set; }
    /// <summary>The kinds of file the person asking may upload for them (physical, dental, invoice).</summary>
    public List<string> CanUpload { get; set; } = [];
    public string? UpdatedBy { get; set; }
    public long? Updated { get; set; }
}

/// <summary>Who is asking, in the mission papers.</summary>
public sealed record MissionPapersMeDoc(string Role, string? PersonId, string? ProviderId, string Name, bool Staff, bool Approves);

/// <summary>GET /api/mission-papers: everything the person asking may see.</summary>
public sealed class MissionPapersViewDoc
{
    public MissionPapersMeDoc Me { get; set; } = new("none", null, null, "", false, false);
    public string[] Steps { get; set; } = MissionPapersFacade.Steps;
    public List<MissionPaperPersonDoc> People { get; set; } = [];
    public List<MedicalProviderDoc> Providers { get; set; } = [];
    /// <summary>The blank forms to download.</summary>
    public List<MedicalFormDoc> Blanks { get; set; } = [];
}

/// <summary>Saving a PM's steps and their doctor and dentist (PUT /api/mission-papers/people/{personId}). A null field is left as it is.</summary>
public sealed class MissionPaperSaveDoc
{
    public Dictionary<string, PaperStepDoc>? Steps { get; set; }
    /// <summary>Empty string: none.</summary>
    public string? DoctorId { get; set; }
    public string? DoctorPracticeId { get; set; }
    public string? DentistId { get; set; }
    public string? DentistPracticeId { get; set; }
}

public sealed class ProviderDecisionDoc
{
    public bool Approve { get; set; }
    public string? Note { get; set; }
}

public sealed class ProviderReviewSaveDoc
{
    public int Rating { get; set; }
    public string? Comment { get; set; }
}

/// <summary>A file to download: the bytes, its type and the name to save it as.</summary>
public sealed record MedicalFormContent(byte[] Content, string ContentType, string FileName, string Sha256);

/// <summary>
/// Mission papers in the mentorship program (API /api/mission-papers, public sign-up /api/public/proveedores).
/// Future missionaries (PMs) track their paperwork, pick a doctor and a dentist from the providers the bishopric
/// approved, and review them afterwards. The doctor or dentist signs in to the PMM app, downloads the blank form, and
/// uploads the completed one to the PM's profile; the clerks retrieve it.
/// </summary>
public interface IMissionPapersFacade
{
    Task<DSMEnvelope<MissionPapersViewDoc>> GetAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<MissionPaperPersonDoc>> SavePaperAsync(string personId, MissionPaperSaveDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<MedicalFormDoc>> UploadFormAsync(string? personId, string? kind, string? fileName, byte[] content, string? contentType, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<MedicalFormContent>> OpenFormAsync(string id, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> DeleteFormAsync(string id, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<MedicalProviderDoc>> SaveProviderAsync(string id, MedicalProviderDoc doc, CancellationToken cancellationToken = default);
    /// <summary>Approve or decline a provider (bishopric). Approving sends the sign-in invitation: answers sent, exists, disabled, failed or declined.</summary>
    Task<DSMEnvelope<string>> DecideProviderAsync(string id, ProviderDecisionDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<string>> InviteProviderAsync(string id, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> RemoveProviderAsync(string id, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<ProviderReviewDoc>> SaveReviewAsync(string providerId, ProviderReviewSaveDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> DeleteReviewAsync(string providerId, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> HideReviewAsync(string reviewId, bool hidden, CancellationToken cancellationToken = default);
    /// <summary>The public sign-up page: a pending provider. Always answers true for a valid form (an email already signed up changes nothing).</summary>
    Task<DSMEnvelope<bool>> SignUpAsync(MedicalProviderDoc doc, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class MissionPapersFacade(IUnitOfWork uow, ICurrentUser user, IIdentityInvitations invitations) : IMissionPapersFacade
{
    public const string Doctor = "doctor", Dentist = "dentist";
    public const string Physical = "physical", Dental = "dental";
    /// <summary>A provider's invoice for a future missionary: only the bishopric, the clerks and the provider who uploaded it.</summary>
    public const string Invoice = "invoice";
    public static readonly string[] ProviderKinds = [Doctor, Dentist];
    public static readonly string[] FormKinds = [Physical, Dental];
    /// <summary>What may be uploaded to a future missionary's profile: the exam forms and invoices.</summary>
    public static readonly string[] UploadKinds = [Physical, Dental, Invoice];
    public const string Pending = "pending", Approved = "approved", Declined = "declined";

    /// <summary>The paperwork steps, in order. Uploading a physical or dental form dates its step when it is still empty.</summary>
    public static readonly string[] Steps =
        ["portal", "physical", "dental", "immunizations", "photo", "passport", "bishop", "stake", "submitted", "call"];

    /// <summary>Completed and blank forms: PDF, or a photo of the paper form, up to 10 MB.</summary>
    public const int MaxFormBytes = 10 * 1024 * 1024;
    public const int MaxPractices = 6;

    /// <summary>Which kind of form a provider fills in.</summary>
    public static string FormKindOf(string providerKind) => providerKind == Dentist ? Dental : Physical;

    private const string MentorKind = MentorshipFacade.Mentor, PmKind = MentorshipFacade.Pm, ManagerKind = MentorshipFacade.Manager;

    /// <summary>What the person asking may see and do. Ids are database keys.</summary>
    private sealed class Scope
    {
        /// <summary>bishopric, clerk, leader (the mission leader), provider, pm, mentor, manager or none.</summary>
        public string Role = "none";
        public string Name = "";
        public MentorshipPerson? Me;
        public MedicalProvider? Provider;
        /// <summary>The bishopric and the clerks: every PM, every form, every provider.</summary>
        public bool Staff;
        /// <summary>The bishopric: approves providers and hides reviews.</summary>
        public bool Approves;
        /// <summary>Sees every PM's papers (staff and the mission leader).</summary>
        public bool All;
        public HashSet<int> Pms = [];
        public HashSet<int> EditPms = [];
        public bool SeesPm(int id) => All || Pms.Contains(id);
        public bool EditsPm(int id) => Staff || EditPms.Contains(id);
        /// <summary>Sees the approved providers to pick from (everyone in the program, and staff).</summary>
        public bool SeesProviders => Role is not ("none" or "provider");
    }

    private static DSMEnvelope<T> NotAllowed<T>(DSMEnvelope<T> envelope, string message) =>
        envelope.Fail(DSMEnvelopeCodeEnum.API_DATABASE_03022, message);

    private async Task<Scope> ScopeAsync(CancellationToken ct)
    {
        var scope = new Scope();
        var email = MemberNotesFacade.NormalizeEmail(user.Email);
        if (email is null) return scope;
        scope.Me = await uow.MentorshipPeople.Query().Include(p => p.Member).FirstOrDefaultAsync(p => p.IsActive && p.Email == email, ct);
        var display = await uow.AppUsers.Query().Where(u => u.Email == email && u.IsActive)
            .Select(u => new { u.DisplayName, u.CanSeeMentorship }).FirstOrDefaultAsync(ct);
        string StaffName() => string.IsNullOrWhiteSpace(display?.DisplayName) ? email : display!.DisplayName!;

        if (user.IsSuperAdmin || user.Role == Roles.Admin)
        {
            scope.Role = user.IsSuperAdmin ? "bishopric" : "clerk";
            scope.Staff = scope.All = true;
            scope.Approves = user.IsSuperAdmin;
            scope.Name = StaffName();
            return scope;
        }
        if (user.Role != Roles.None && display is { CanSeeMentorship: true })
        {
            scope.Role = "leader";
            scope.All = true;
            scope.Name = StaffName();
            return scope;
        }

        scope.Provider = await uow.MedicalProviders.Query().FirstOrDefaultAsync(p => p.IsActive && p.Email == email, ct);
        if (scope.Provider is { } prov && scope.Me is null)
        {
            scope.Name = prov.ProviderName;
            if (prov.Status != Approved) return scope; // pending or declined: nothing yet
            scope.Role = "provider";
            var picked = await uow.MissionPapers.Query()
                .Where(m => m.IsActive && (m.DoctorId == prov.MedicalProviderID || m.DentistId == prov.MedicalProviderID))
                .Select(m => m.PersonId).ToListAsync(ct);
            var uploaded = await uow.MedicalForms.Query()
                .Where(f => f.IsActive && f.ProviderId == prov.MedicalProviderID && f.PersonId != null)
                .Select(f => f.PersonId!.Value).ToListAsync(ct);
            foreach (var id in picked.Concat(uploaded)) scope.Pms.Add(id);
            return scope;
        }

        var me = scope.Me;
        if (me is null) return scope;
        scope.Role = me.Kind;
        scope.Name = MentorshipFacade.NameOf(me, me.Member);
        if (scope.Name.Length == 0) scope.Name = email;
        switch (me.Kind)
        {
            case PmKind:
                scope.Pms.Add(me.MentorshipPersonID);
                scope.EditPms.Add(me.MentorshipPersonID);
                break;
            case MentorKind:
                foreach (var id in await uow.MentorshipPeople.Query()
                             .Where(p => p.IsActive && p.Kind == PmKind && p.MentorId == me.MentorshipPersonID)
                             .Select(p => p.MentorshipPersonID).ToListAsync(ct))
                { scope.Pms.Add(id); scope.EditPms.Add(id); }
                break;
            case ManagerKind:
                var mentors = await uow.MentorshipPeople.Query()
                    .Where(p => p.IsActive && p.Kind == MentorKind && p.ManagerId == me.MentorshipPersonID)
                    .Select(p => p.MentorshipPersonID).ToListAsync(ct);
                foreach (var id in await uow.MentorshipPeople.Query()
                             .Where(p => p.IsActive && p.Kind == PmKind && p.MentorId != null && mentors.Contains(p.MentorId.Value))
                             .Select(p => p.MentorshipPersonID).ToListAsync(ct))
                { scope.Pms.Add(id); scope.EditPms.Add(id); }
                break;
        }
        return scope;
    }

    // ------------------------------------------------------------------------------------------------ reading

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    /// <summary>The steps from their JSON, keeping only known steps with a date or a note.</summary>
    public static Dictionary<string, PaperStepDoc> ReadSteps(string? json)
    {
        var result = new Dictionary<string, PaperStepDoc>();
        if (string.IsNullOrWhiteSpace(json)) return result;
        Dictionary<string, PaperStepDoc>? stored;
        try { stored = JsonSerializer.Deserialize<Dictionary<string, PaperStepDoc>>(json, JsonOptions); }
        catch (JsonException) { return result; }
        foreach (var (key, step) in stored ?? [])
        {
            if (step is null || !Steps.Contains(key)) continue;
            if (string.IsNullOrWhiteSpace(step.On) && string.IsNullOrWhiteSpace(step.Note)) continue;
            result[key] = new PaperStepDoc { On = step.On, Note = step.Note };
        }
        return result;
    }

    private static string? WriteSteps(Dictionary<string, PaperStepDoc> steps) =>
        steps.Count == 0 ? null : JsonSerializer.Serialize(new SortedDictionary<string, PaperStepDoc>(steps, StringComparer.Ordinal), JsonOptions);

    /// <summary>The average stars of the reviews, to one decimal; null without any.</summary>
    public static double? Average(IEnumerable<int> ratings)
    {
        var list = ratings.ToList();
        return list.Count == 0 ? null : Math.Round(list.Average(), 1);
    }

    /// <summary>A form without its bytes. A class with init properties (not a positional record), so EF can still filter
    /// and sort on it after the projection.</summary>
    private sealed class FormRow
    {
        public int MedicalFormID { get; init; }
        public string Proxy { get; init; } = "";
        public int? PersonId { get; init; }
        public int? ProviderId { get; init; }
        public string Kind { get; init; } = "";
        public string FileName { get; init; } = "";
        public string ContentType { get; init; } = "";
        public int SizeBytes { get; init; }
        public DateTimeOffset CreatedDate { get; init; }
        public string? UploadedBy { get; init; }
        public string? RetrievedBy { get; init; }
        public DateTimeOffset? RetrievedDate { get; init; }
    }

    private IQueryable<FormRow> FormRows() => uow.MedicalForms.Query().Where(f => f.IsActive)
        .Select(f => new FormRow
        {
            MedicalFormID = f.MedicalFormID, Proxy = f.Proxy, PersonId = f.PersonId, ProviderId = f.ProviderId, Kind = f.Kind,
            FileName = f.FileName, ContentType = f.ContentType, SizeBytes = f.SizeBytes, CreatedDate = f.CreatedDate,
            UploadedBy = f.UploadedBy, RetrievedBy = f.RetrievedBy, RetrievedDate = f.RetrievedDate,
        });

    /// <summary>A completed form: the bishopric, the clerks, the PM themselves, and the provider who uploaded it.
    /// An invoice: the bishopric, the clerks and the provider who uploaded it (not the PM).</summary>
    private static bool OpensForm(Scope s, FormRow f) =>
        f.PersonId is null
            ? s.Role != "none"
            : s.Staff
              || (f.Kind != Invoice && s.Role == PmKind && s.Me?.MentorshipPersonID == f.PersonId)
              || (s.Provider is { } p && s.Role == "provider" && f.ProviderId == p.MedicalProviderID);

    /// <summary>Whether the file shows up in the list at all: an invoice only for those who may open it.</summary>
    private static bool ListsForm(Scope s, FormRow f) => f.Kind != Invoice || OpensForm(s, f);

    private static bool DeletesForm(Scope s, FormRow f) =>
        s.Staff || (f.PersonId is not null && f.RetrievedDate is null && s.Provider is { } p && s.Role == "provider" && f.ProviderId == p.MedicalProviderID);

    private static MedicalFormDoc FormDoc(Scope s, FormRow f)
    {
        var open = OpensForm(s, f);
        return new MedicalFormDoc
        {
            Id = f.Proxy, Kind = f.Kind, SizeBytes = f.SizeBytes, Uploaded = FacadeKit.Ms(f.CreatedDate),
            FileName = open ? f.FileName : null, ContentType = open ? f.ContentType : null,
            UploadedBy = f.UploadedBy,
            Retrieved = f.RetrievedDate is { } r ? FacadeKit.Ms(r) : null,
            RetrievedBy = s.Staff ? f.RetrievedBy : null,
            CanOpen = open, CanDelete = DeletesForm(s, f),
        };
    }

    public Task<DSMEnvelope<MissionPapersViewDoc>> GetAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MissionPapersViewDoc>(nameof(MissionPapersFacade), async envelope =>
        {
            var s = await ScopeAsync(cancellationToken);
            var view = new MissionPapersViewDoc
            {
                Me = new MissionPapersMeDoc(s.Role, s.Me?.Proxy, s.Provider?.Proxy, s.Name, s.Staff, s.Approves),
            };
            if (s.Role == "none")
            {
                // A provider still waiting for the bishopric sees their own sign-up, and nothing else.
                if (s.Provider is { } waiting)
                    view.Providers.Add(await ProviderDocAsync(waiting, s, cancellationToken));
                return envelope.Succeed(view);
            }

            // The providers: approved ones for everyone who picks; every one for the staff; their own for a provider.
            var provQuery = uow.MedicalProviders.Query().Where(p => p.IsActive);
            if (s.Role == "provider") provQuery = provQuery.Where(p => p.MedicalProviderID == s.Provider!.MedicalProviderID);
            else if (!s.Staff) provQuery = provQuery.Where(p => p.Status == Approved);
            var providers = await provQuery.OrderBy(p => p.ProviderName).ToListAsync(cancellationToken);
            var provIds = providers.Select(p => p.MedicalProviderID).ToList();
            var practices = await uow.MedicalPractices.Query().Where(x => x.IsActive && provIds.Contains(x.ProviderId))
                .OrderBy(x => x.SortOrder).ThenBy(x => x.MedicalPracticeID).ToListAsync(cancellationToken);
            var reviews = await uow.MedicalProviderReviews.Query().Where(r => r.IsActive && provIds.Contains(r.ProviderId))
                .Select(r => new { r.Proxy, r.ProviderId, r.PersonId, r.Rating, r.Comment, r.IsHidden, r.CreatedDate, r.Person })
                .OrderByDescending(r => r.CreatedDate).ToListAsync(cancellationToken);
            var authorMemberIds = reviews.Where(r => r.Person?.MemberId != null).Select(r => r.Person!.MemberId!.Value).Distinct().ToList();
            var authorMembers = s.Staff && authorMemberIds.Count > 0
                ? await uow.Members.Query().Where(m => authorMemberIds.Contains(m.MemberID)).ToListAsync(cancellationToken)
                : [];
            foreach (var p in providers)
            {
                var doc = BaseProviderDoc(p, s);
                doc.Practices = practices.Where(x => x.ProviderId == p.MedicalProviderID).Select(PracticeDoc).ToList();
                var mine = reviews.Where(r => r.ProviderId == p.MedicalProviderID && (s.Staff || !r.IsHidden)).ToList();
                doc.Rating = Average(mine.Where(r => !r.IsHidden).Select(r => (int)r.Rating));
                doc.ReviewCount = mine.Count(r => !r.IsHidden);
                doc.Reviews = mine.Select(r => new ProviderReviewDoc
                {
                    Id = r.Proxy, Rating = r.Rating, Comment = r.Comment, Created = FacadeKit.Ms(r.CreatedDate),
                    Mine = s.Me is not null && r.PersonId == s.Me.MentorshipPersonID,
                    Author = s.Staff && r.Person is not null ? MentorshipFacade.NameOf(r.Person, authorMembers.FirstOrDefault(m => m.MemberID == r.Person.MemberId)) : null,
                    Hidden = s.Staff ? r.IsHidden : null,
                }).ToList();
                view.Providers.Add(doc);
            }

            // The PMs whose papers they see.
            var pms = await uow.MentorshipPeople.Query().Where(p => p.IsActive && p.Kind == PmKind)
                .Include(p => p.Member).ToListAsync(cancellationToken);
            pms = pms.Where(p => s.SeesPm(p.MentorshipPersonID)).ToList();
            var pmIds = pms.Select(p => p.MentorshipPersonID).ToList();
            var mentorIds = pms.Where(p => p.MentorId != null).Select(p => p.MentorId!.Value).Distinct().ToList();
            var mentors = await uow.MentorshipPeople.Query().Where(p => mentorIds.Contains(p.MentorshipPersonID))
                .Include(p => p.Member).ToListAsync(cancellationToken);
            var papers = await uow.MissionPapers.Query().Where(m => m.IsActive && pmIds.Contains(m.PersonId))
                .Include(m => m.Doctor).Include(m => m.DoctorPractice).Include(m => m.Dentist).Include(m => m.DentistPractice)
                .ToListAsync(cancellationToken);
            var forms = await FormRows().Where(f => f.PersonId != null && pmIds.Contains(f.PersonId.Value))
                .OrderByDescending(f => f.CreatedDate).ToListAsync(cancellationToken);
            foreach (var pm in pms.OrderBy(p => MentorshipFacade.NameOf(p, p.Member), StringComparer.CurrentCultureIgnoreCase))
            {
                var paper = papers.FirstOrDefault(m => m.PersonId == pm.MentorshipPersonID);
                var mentor = mentors.FirstOrDefault(m => m.MentorshipPersonID == pm.MentorId);
                var theirForms = forms.Where(f => f.PersonId == pm.MentorshipPersonID).ToList();
                // A provider only sees their own uploads for the PM.
                if (s.Role == "provider") theirForms = theirForms.Where(f => f.ProviderId == s.Provider!.MedicalProviderID).ToList();
                view.People.Add(PaperDoc(s, pm, mentor, paper, theirForms));
            }

            view.Blanks = (await FormRows().Where(f => f.PersonId == null).OrderBy(f => f.Kind).ThenByDescending(f => f.CreatedDate)
                .ToListAsync(cancellationToken)).Select(f => FormDoc(s, f)).ToList();
            return envelope.Succeed(view);
        });

    private static MedicalPracticeDoc PracticeDoc(MedicalPractice x) => new()
    {
        Id = x.Proxy, Name = x.PracticeName, Street = x.Street, City = x.City, State = x.State, Zip = x.Zip, Phone = x.Phone,
    };

    private static MedicalProviderDoc BaseProviderDoc(MedicalProvider p, Scope s)
    {
        var own = s.Provider?.MedicalProviderID == p.MedicalProviderID;
        var full = s.Staff || own;
        return new MedicalProviderDoc
        {
            Id = p.Proxy, Kind = p.Kind, Name = p.ProviderName, Credentials = p.Credentials, Phone = p.Phone,
            Languages = p.Languages, About = p.About,
            Email = full ? p.Email : null,
            LicenseNumber = full ? p.LicenseNumber : null,
            LicenseState = full ? p.LicenseState : null,
            Status = full ? p.Status : null,
            DecisionNote = full ? p.DecisionNote : null,
            DecidedBy = s.Staff ? p.DecidedBy : null,
            Decided = full && p.DecidedDate is { } d ? FacadeKit.Ms(d) : null,
            Source = s.Staff ? p.Source : null,
            Created = full ? FacadeKit.Ms(p.CreatedDate) : null,
            CanEdit = s.Staff || own,
        };
    }

    private async Task<MedicalProviderDoc> ProviderDocAsync(MedicalProvider p, Scope s, CancellationToken ct)
    {
        var doc = BaseProviderDoc(p, s);
        doc.Practices = (await uow.MedicalPractices.Query().Where(x => x.IsActive && x.ProviderId == p.MedicalProviderID)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.MedicalPracticeID).ToListAsync(ct)).Select(PracticeDoc).ToList();
        return doc;
    }

    private static MissionPaperPersonDoc PaperDoc(Scope s, MentorshipPerson pm, MentorshipPerson? mentor, MissionPaper? paper, List<FormRow> forms)
    {
        var isProvider = s.Role == "provider";
        var canUpload = new List<string>();
        if (s.Staff) canUpload.AddRange(UploadKinds);
        else if (isProvider && paper is not null)
        {
            var me = s.Provider!.MedicalProviderID;
            if (paper.DoctorId == me) canUpload.Add(Physical);
            if (paper.DentistId == me) canUpload.Add(Dental);
            if (paper.DoctorId == me || paper.DentistId == me) canUpload.Add(Invoice);
        }
        return new MissionPaperPersonDoc
        {
            Id = pm.Proxy,
            Name = MentorshipFacade.NameOf(pm, pm.Member),
            Email = s.Staff || isProvider || s.Me?.MentorshipPersonID == pm.MentorshipPersonID ? pm.Email : null,
            MentorName = mentor is null || isProvider ? null : MentorshipFacade.NameOf(mentor, mentor.Member),
            // A provider sees whom to examine, not the rest of the paperwork.
            Steps = isProvider ? [] : ReadSteps(paper?.Steps),
            DoctorId = isProvider ? null : paper?.Doctor is { IsActive: true } d ? d.Proxy : null,
            DoctorPracticeId = isProvider ? null : paper?.DoctorPractice is { IsActive: true } dp ? dp.Proxy : null,
            DentistId = isProvider ? null : paper?.Dentist is { IsActive: true } t ? t.Proxy : null,
            DentistPracticeId = isProvider ? null : paper?.DentistPractice is { IsActive: true } tp ? tp.Proxy : null,
            Forms = forms.Where(f => ListsForm(s, f)).Select(f => FormDoc(s, f)).ToList(),
            CanEdit = s.EditsPm(pm.MentorshipPersonID),
            CanUpload = canUpload,
            UpdatedBy = isProvider ? null : paper?.UpdatedBy,
            Updated = isProvider || paper is null ? null : FacadeKit.Ms(paper.ModifiedDate),
        };
    }

    // ------------------------------------------------------------------------------------------------ the papers

    private async Task<MissionPaper> PaperRowAsync(int personId, CancellationToken ct)
    {
        var row = await uow.MissionPapers.Query(asNoTracking: false).FirstOrDefaultAsync(m => m.IsActive && m.PersonId == personId, ct);
        if (row is not null) return row;
        var proxy = ProxyIds.New(ProxyIds.MissionPaper);
        row = new MissionPaper { Proxy = proxy, PartKey = ProxyIds.PartKeyOf(proxy), PersonId = personId };
        await uow.MissionPapers.AddAsync(row, ct);
        return row;
    }

    public Task<DSMEnvelope<MissionPaperPersonDoc>> SavePaperAsync(string personId, MissionPaperSaveDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MissionPaperPersonDoc>(nameof(MissionPapersFacade), async envelope =>
        {
            var s = await ScopeAsync(cancellationToken);
            var pm = await uow.MentorshipPeople.Query().Include(p => p.Member)
                .FirstOrDefaultAsync(p => p.Proxy == personId && p.IsActive && p.Kind == PmKind, cancellationToken);
            if (pm is null || !s.SeesPm(pm.MentorshipPersonID)) return envelope.NotFound("Papers");
            if (!s.EditsPm(pm.MentorshipPersonID))
                return NotAllowed(envelope, "Only the future missionary, their mentor and manager, the bishopric and the clerks change these papers.");

            var errors = new ValidationErrorCollector();
            Dictionary<string, PaperStepDoc>? steps = null;
            if (doc.Steps is not null)
            {
                steps = [];
                foreach (var (key, step) in doc.Steps)
                {
                    if (!Steps.Contains(key)) { errors.AddError("steps", $"\"{key}\" is not a step of the papers."); continue; }
                    if (step is null) continue;
                    var on = errors.Date(step.On, "steps." + key);
                    var note = errors.Text(step.Note, "steps." + key, 300);
                    if (on is null && note is null) continue;
                    steps[key] = new PaperStepDoc { On = FacadeKit.Day(on), Note = note };
                }
            }
            var doctor = await PickAsync(doc.DoctorId, doc.DoctorPracticeId, Doctor, "doctorId", errors, cancellationToken);
            var dentist = await PickAsync(doc.DentistId, doc.DentistPracticeId, Dentist, "dentistId", errors, cancellationToken);
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var row = await PaperRowAsync(pm.MentorshipPersonID, cancellationToken);
            if (steps is not null) row.Steps = WriteSteps(steps);
            if (doctor is { } d) { row.DoctorId = d.Provider; row.DoctorPracticeId = d.Practice; }
            if (dentist is { } t) { row.DentistId = t.Provider; row.DentistPracticeId = t.Practice; }
            row.UpdatedBy = Clip(s.Name, 200);
            await uow.SaveChangesAsync(cancellationToken);

            var saved = await uow.MissionPapers.Query().Include(m => m.Doctor).Include(m => m.DoctorPractice)
                .Include(m => m.Dentist).Include(m => m.DentistPractice).FirstAsync(m => m.MissionPaperID == row.MissionPaperID, cancellationToken);
            var mentor = pm.MentorId is null ? null : await uow.MentorshipPeople.Query().Include(p => p.Member)
                .FirstOrDefaultAsync(p => p.MentorshipPersonID == pm.MentorId, cancellationToken);
            var forms = await FormRows().Where(f => f.PersonId == pm.MentorshipPersonID).OrderByDescending(f => f.CreatedDate).ToListAsync(cancellationToken);
            return envelope.Succeed(PaperDoc(s, pm, mentor, saved, forms));
        });

    /// <summary>
    /// A doctor or dentist pick: null when the field was not sent (leave it), (null, null) for "none", or the approved
    /// provider of that kind and one of their practices (the first when none was named).
    /// </summary>
    private async Task<(int? Provider, int? Practice)?> PickAsync(string? providerId, string? practiceId, string kind, string field,
        ValidationErrorCollector errors, CancellationToken ct)
    {
        if (providerId is null) return null;
        if (providerId.Length == 0) return (null, null);
        var prov = await uow.MedicalProviders.Query()
            .FirstOrDefaultAsync(p => p.Proxy == providerId && p.IsActive && p.Status == Approved && p.Kind == kind, ct);
        if (prov is null) { errors.AddError(field, kind == Doctor ? "Pick an approved doctor." : "Pick an approved dentist."); return null; }
        var practices = await uow.MedicalPractices.Query().Where(x => x.IsActive && x.ProviderId == prov.MedicalProviderID)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.MedicalPracticeID).Select(x => new { x.MedicalPracticeID, x.Proxy }).ToListAsync(ct);
        if (string.IsNullOrEmpty(practiceId)) return (prov.MedicalProviderID, practices.FirstOrDefault()?.MedicalPracticeID);
        var practice = practices.FirstOrDefault(x => x.Proxy == practiceId);
        if (practice is null) { errors.AddError(field, "That practice is not one of this provider's."); return null; }
        return (prov.MedicalProviderID, practice.MedicalPracticeID);
    }

    private static string? Clip(string? v, int max) => v is null ? null : v.Length > max ? v[..max] : v;

    // ------------------------------------------------------------------------------------------------ the forms

    /// <summary>The type of a form from its first bytes: a PDF, or a JPEG or PNG photo of the paper; null for anything else.</summary>
    public static string? SniffFormType(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 5 && b[0] == 0x25 && b[1] == 0x50 && b[2] == 0x44 && b[3] == 0x46 && b[4] == 0x2D) return "application/pdf";
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
        if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 && b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A) return "image/png";
        return null;
    }

    /// <summary>A safe file name to save as: no folders, no control or reserved characters, the extension of its type.</summary>
    public static string SafeFileName(string? name, string kind, string contentType)
    {
        var ext = contentType switch { "application/pdf" => ".pdf", "image/png" => ".png", _ => ".jpg" };
        var n = Path.GetFileNameWithoutExtension((name ?? "").Replace('\\', '/').Split('/').Last());
        n = new string(n.Where(c => !char.IsControl(c) && !"<>:\"/\\|?*;".Contains(c)).ToArray()).Trim(' ', '.');
        if (n.Length == 0) n = kind switch { Dental => "examen-dental", Invoice => "factura", _ => "examen-fisico" };
        if (n.Length > 120) n = n[..120];
        return n + ext;
    }

    public Task<DSMEnvelope<MedicalFormDoc>> UploadFormAsync(string? personId, string? kind, string? fileName, byte[] content, string? contentType,
        CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MedicalFormDoc>(nameof(MissionPapersFacade), async envelope =>
        {
            var s = await ScopeAsync(cancellationToken);
            if (kind is null || !UploadKinds.Contains(kind)) return envelope.Invalid("kind", "kind must be physical, dental or invoice.");
            if (kind == Invoice && personId is null) return envelope.Invalid("kind", "An invoice goes on a future missionary's profile.");
            if (content.Length == 0) return envelope.Invalid("file", "The file is empty.");
            if (content.Length > MaxFormBytes) return envelope.Invalid("file", "The file is larger than 10 MB.");
            var sniffed = SniffFormType(content);
            if (sniffed is null) return envelope.Invalid("file", "Only PDF, JPEG or PNG files.");
            if (contentType is not null && !string.Equals(contentType.Split(';')[0].Trim(), sniffed, StringComparison.OrdinalIgnoreCase))
                return envelope.Invalid("file", "The file type does not match its content.");

            MentorshipPerson? pm = null;
            if (personId is null)
            {
                if (!s.Staff) return NotAllowed(envelope, "Only the bishopric and the clerks upload the blank forms.");
            }
            else
            {
                pm = await uow.MentorshipPeople.Query().FirstOrDefaultAsync(p => p.Proxy == personId && p.IsActive && p.Kind == PmKind, cancellationToken);
                if (pm is null || !s.SeesPm(pm.MentorshipPersonID)) return envelope.NotFound("Future missionary");
                if (!s.Staff)
                {
                    var paper = s.Role == "provider"
                        ? await uow.MissionPapers.Query().FirstOrDefaultAsync(m => m.IsActive && m.PersonId == pm.MentorshipPersonID, cancellationToken)
                        : null;
                    var me = s.Provider?.MedicalProviderID;
                    var mayUpload = paper is not null && me is not null
                        && ((kind == Physical && paper.DoctorId == me) || (kind == Dental && paper.DentistId == me)
                            || (kind == Invoice && (paper.DoctorId == me || paper.DentistId == me)));
                    if (!mayUpload) return NotAllowed(envelope, "Only the doctor or dentist they picked, the bishopric and the clerks upload their forms and invoices.");
                }
            }

            var proxy = ProxyIds.New(ProxyIds.MedicalForm);
            var row = new MedicalForm
            {
                Proxy = proxy, PartKey = ProxyIds.PartKeyOf(proxy), PersonId = pm?.MentorshipPersonID,
                ProviderId = s.Role == "provider" ? s.Provider!.MedicalProviderID : null,
                Kind = kind, FileName = SafeFileName(fileName, kind, sniffed), ContentType = sniffed, SizeBytes = content.Length,
                Sha256 = Convert.ToHexStringLower(SHA256.HashData(content)), Content = content, UploadedBy = Clip(s.Name, 200),
            };
            await uow.MedicalForms.AddAsync(row, cancellationToken);

            // The exam's step of the papers is done the day its form arrives (unless someone already dated it). Not for an invoice.
            if (pm is not null && kind != Invoice)
            {
                var paper = await PaperRowAsync(pm.MentorshipPersonID, cancellationToken);
                var steps = ReadSteps(paper.Steps);
                if (!steps.TryGetValue(kind, out var step) || string.IsNullOrEmpty(step.On))
                {
                    steps[kind] = new PaperStepDoc { On = DateTime.Today.ToString("yyyy-MM-dd"), Note = step?.Note };
                    paper.Steps = WriteSteps(steps);
                }
            }
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(FormDoc(s, new FormRow
            {
                MedicalFormID = row.MedicalFormID, Proxy = row.Proxy, PersonId = row.PersonId, ProviderId = row.ProviderId, Kind = row.Kind,
                FileName = row.FileName, ContentType = row.ContentType, SizeBytes = row.SizeBytes, CreatedDate = row.CreatedDate,
                UploadedBy = row.UploadedBy,
            }));
        });

    public Task<DSMEnvelope<MedicalFormContent>> OpenFormAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MedicalFormContent>(nameof(MissionPapersFacade), async envelope =>
        {
            if (!ProxyIds.IsValid(id, ProxyIds.MedicalForm)) return envelope.NotFound("Form");
            var s = await ScopeAsync(cancellationToken);
            var f = await FormRows().FirstOrDefaultAsync(x => x.Proxy == id, cancellationToken);
            if (f is null || !OpensForm(s, f)) return envelope.NotFound("Form");
            if (f.PersonId is { } pmId && s.Role == "provider" && !s.SeesPm(pmId)) return envelope.NotFound("Form");

            // The first time the bishopric or a clerk downloads a completed form, it counts as retrieved.
            if (f.PersonId is not null && s.Staff && f.RetrievedDate is null)
            {
                var row = await uow.MedicalForms.Query(asNoTracking: false).FirstAsync(x => x.MedicalFormID == f.MedicalFormID, cancellationToken);
                row.RetrievedDate = DateTimeOffset.Now;
                row.RetrievedBy = Clip(s.Name, 200);
                await uow.SaveChangesAsync(cancellationToken);
            }
            var bytes = await uow.MedicalForms.Query().Where(x => x.MedicalFormID == f.MedicalFormID)
                .Select(x => new { x.Content, x.Sha256 }).FirstAsync(cancellationToken);
            return envelope.Succeed(new MedicalFormContent(bytes.Content, f.ContentType, f.FileName, bytes.Sha256));
        });

    public Task<DSMEnvelope<bool>> DeleteFormAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(MissionPapersFacade), async envelope =>
        {
            if (!ProxyIds.IsValid(id, ProxyIds.MedicalForm)) return envelope.NotFound("Form");
            var s = await ScopeAsync(cancellationToken);
            var f = await FormRows().FirstOrDefaultAsync(x => x.Proxy == id, cancellationToken);
            if (f is null || !OpensForm(s, f)) return envelope.NotFound("Form");
            if (!DeletesForm(s, f))
                return NotAllowed(envelope, "Only the bishopric and the clerks remove forms; a provider only their own, before the clerks retrieve it.");
            var row = await uow.MedicalForms.Query(asNoTracking: false).FirstAsync(x => x.MedicalFormID == f.MedicalFormID, cancellationToken);
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    // ------------------------------------------------------------------------------------------------ providers

    private sealed record ProviderInput(string Kind, string Name, string? Credentials, string? LicenseNumber, string? LicenseState,
        string? Email, string? Phone, string? Languages, string? About, List<(string? Id, MedicalPracticeDoc Doc)> Practices);

    private static ProviderInput ReadProvider(MedicalProviderDoc doc, ValidationErrorCollector errors, bool needsEmail)
    {
        var kind = errors.OneOf(doc.Kind, "kind", "", ProviderKinds);
        if (string.IsNullOrEmpty(kind)) errors.AddError("kind", "kind must be doctor or dentist.");
        var name = errors.Text(doc.Name, "name", 200, required: true) ?? "";
        var email = MemberNotesFacade.NormalizeEmail(doc.Email);
        if (needsEmail && email is null) errors.AddError("email", "Their email is required: it is how they sign in.");
        if (email is not null && email.Length > 254) errors.AddError("email", "email can be at most 254 characters.");
        var practices = new List<(string?, MedicalPracticeDoc)>();
        var list = doc.Practices ?? [];
        if (list.Count == 0) errors.AddError("practices", "Add at least one practice address.");
        if (list.Count > MaxPractices) errors.AddError("practices", $"At most {MaxPractices} practices.");
        for (var i = 0; i < Math.Min(list.Count, MaxPractices); i++)
        {
            var x = list[i] ?? new MedicalPracticeDoc();
            var f = $"practices[{i}]";
            practices.Add((string.IsNullOrWhiteSpace(x.Id) ? null : x.Id.Trim(), new MedicalPracticeDoc
            {
                Name = errors.Text(x.Name, f + ".name", 200),
                Street = errors.Text(x.Street, f + ".street", 200, required: true),
                City = errors.Text(x.City, f + ".city", 100, required: true),
                State = errors.Text(x.State, f + ".state", 30),
                Zip = errors.Text(x.Zip, f + ".zip", 20),
                Phone = errors.Text(x.Phone, f + ".phone", 40),
            }));
        }
        return new ProviderInput(kind, name,
            errors.Text(doc.Credentials, "credentials", 50), errors.Text(doc.LicenseNumber, "licenseNumber", 50),
            errors.Text(doc.LicenseState, "licenseState", 30), email, errors.Text(doc.Phone, "phone", 40),
            errors.Text(doc.Languages, "languages", 100), errors.Text(doc.About?.Replace("\r\n", "\n"), "about", 1000), practices);
    }

    /// <summary>Replace a provider's practices with the given ones (keeping the ids of the ones that stay).</summary>
    private async Task SavePracticesAsync(MedicalProvider prov, List<(string? Id, MedicalPracticeDoc Doc)> list, CancellationToken ct)
    {
        var existing = prov.MedicalProviderID == 0 ? [] : await uow.MedicalPractices.Query(asNoTracking: false)
            .Where(x => x.IsActive && x.ProviderId == prov.MedicalProviderID).ToListAsync(ct);
        var kept = new HashSet<int>();
        for (var i = 0; i < list.Count; i++)
        {
            var (id, d) = list[i];
            var row = id is null ? null : existing.FirstOrDefault(x => x.Proxy == id);
            if (row is null)
            {
                var proxy = ProxyIds.New(ProxyIds.MedicalPractice);
                row = new MedicalPractice { Proxy = proxy, PartKey = ProxyIds.PartKeyOf(proxy), Provider = prov, Street = "", City = "" };
                await uow.MedicalPractices.AddAsync(row, ct);
            }
            else kept.Add(row.MedicalPracticeID);
            row.PracticeName = d.Name;
            row.Street = d.Street ?? "";
            row.City = d.City ?? "";
            row.State = d.State;
            row.Zip = d.Zip;
            row.Phone = d.Phone;
            row.SortOrder = i;
        }
        foreach (var gone in existing.Where(x => !kept.Contains(x.MedicalPracticeID))) gone.IsActive = false;
    }

    public Task<DSMEnvelope<MedicalProviderDoc>> SaveProviderAsync(string id, MedicalProviderDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MedicalProviderDoc>(nameof(MissionPapersFacade), async envelope =>
        {
            if (!ProxyIds.IsValid(id, ProxyIds.MedicalProvider)) return envelope.Invalid("id", "Not a provider id.");
            var s = await ScopeAsync(cancellationToken);
            var row = await uow.MedicalProviders.Query(asNoTracking: false).FirstOrDefaultAsync(p => p.Proxy == id, cancellationToken);
            if (row is not null && !row.IsActive) return envelope.NotFound("Provider");
            var own = row is not null && s.Provider?.MedicalProviderID == row.MedicalProviderID;
            if (!s.Staff && !own)
                return row is null ? NotAllowed(envelope, "Only the bishopric and the clerks add providers.") : envelope.NotFound("Provider");

            var errors = new ValidationErrorCollector();
            var input = ReadProvider(doc, errors, needsEmail: s.Staff);
            if (errors.HasErrors()) return envelope.Invalid(errors);
            if (s.Staff && input.Email is not null && await uow.MedicalProviders.Query()
                    .AnyAsync(p => p.IsActive && p.Email == input.Email && p.Proxy != id, cancellationToken))
                return envelope.Invalid("email", "Another provider already signed up with this email.");

            if (row is null)
            {
                row = new MedicalProvider
                {
                    Proxy = id, PartKey = ProxyIds.PartKeyOf(id), Email = input.Email!, Source = "staff",
                    // Added by the bishopric: approved as they add it. By a clerk: the bishopric still approves it.
                    Status = s.Approves ? Approved : Pending,
                    ProviderName = input.Name, Kind = input.Kind,
                };
                if (s.Approves) { row.DecidedBy = Clip(s.Name, 200); row.DecidedDate = DateTimeOffset.Now; }
                await uow.MedicalProviders.AddAsync(row, cancellationToken);
            }
            row.ProviderName = input.Name;
            row.Credentials = input.Credentials;
            row.Phone = input.Phone;
            row.Languages = input.Languages;
            row.About = input.About;
            row.LicenseNumber = input.LicenseNumber;
            row.LicenseState = input.LicenseState;
            if (s.Staff)
            {
                // The kind and the sign-in email are the staff's to change; a provider asks them.
                row.Kind = input.Kind;
                row.Email = input.Email!;
            }
            await SavePracticesAsync(row, input.Practices, cancellationToken);
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(await ProviderDocAsync(row, s, cancellationToken));
        });

    public Task<DSMEnvelope<string>> DecideProviderAsync(string id, ProviderDecisionDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<string>(nameof(MissionPapersFacade), async envelope =>
        {
            var s = await ScopeAsync(cancellationToken);
            if (!s.Approves) return NotAllowed(envelope, "Only the bishopric approves doctors and dentists.");
            var row = await uow.MedicalProviders.Query(asNoTracking: false).FirstOrDefaultAsync(p => p.Proxy == id && p.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Provider");
            var errors = new ValidationErrorCollector();
            var note = errors.Text(doc.Note, "note", 500);
            if (errors.HasErrors()) return envelope.Invalid(errors);
            row.Status = doc.Approve ? Approved : Declined;
            row.DecisionNote = note;
            row.DecidedBy = Clip(s.Name, 200);
            row.DecidedDate = DateTimeOffset.Now;
            if (!doc.Approve)
            {
                // A declined provider is no longer anyone's pick.
                foreach (var m in await uow.MissionPapers.Query(asNoTracking: false)
                             .Where(m => m.IsActive && (m.DoctorId == row.MedicalProviderID || m.DentistId == row.MedicalProviderID)).ToListAsync(cancellationToken))
                {
                    if (m.DoctorId == row.MedicalProviderID) { m.DoctorId = null; m.DoctorPracticeId = null; }
                    if (m.DentistId == row.MedicalProviderID) { m.DentistId = null; m.DentistPracticeId = null; }
                }
            }
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(doc.Approve ? await InviteAsync(row, cancellationToken) : "declined");
        });

    private async Task<string> InviteAsync(MedicalProvider row, CancellationToken ct)
    {
        if (!invitations.Enabled) return "disabled";
        return await invitations.InviteAsync(row.Email, row.ProviderName, ct) switch
        {
            InvitationOutcome.Sent => "sent",
            InvitationOutcome.AlreadyHasPassword => "exists",
            InvitationOutcome.Disabled => "disabled",
            _ => "failed",
        };
    }

    public Task<DSMEnvelope<string>> InviteProviderAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<string>(nameof(MissionPapersFacade), async envelope =>
        {
            var s = await ScopeAsync(cancellationToken);
            if (!s.Approves) return NotAllowed(envelope, "Only the bishopric sends the invitations.");
            var row = await uow.MedicalProviders.Query().FirstOrDefaultAsync(p => p.Proxy == id && p.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Provider");
            if (row.Status != Approved) return envelope.Invalid("status", "Approve them first.");
            return envelope.Succeed(await InviteAsync(row, cancellationToken));
        });

    public Task<DSMEnvelope<bool>> RemoveProviderAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(MissionPapersFacade), async envelope =>
        {
            var s = await ScopeAsync(cancellationToken);
            if (!s.Approves) return NotAllowed(envelope, "Only the bishopric removes doctors and dentists.");
            var row = await uow.MedicalProviders.Query(asNoTracking: false).FirstOrDefaultAsync(p => p.Proxy == id && p.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Provider");
            row.IsActive = false;
            foreach (var m in await uow.MissionPapers.Query(asNoTracking: false)
                         .Where(m => m.IsActive && (m.DoctorId == row.MedicalProviderID || m.DentistId == row.MedicalProviderID)).ToListAsync(cancellationToken))
            {
                if (m.DoctorId == row.MedicalProviderID) { m.DoctorId = null; m.DoctorPracticeId = null; }
                if (m.DentistId == row.MedicalProviderID) { m.DentistId = null; m.DentistPracticeId = null; }
            }
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    public Task<DSMEnvelope<bool>> SignUpAsync(MedicalProviderDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(MissionPapersFacade), async envelope =>
        {
            // The hidden field: a person never fills it in. Answer as if it worked.
            if (!string.IsNullOrWhiteSpace(doc.Website)) return envelope.Succeed(true);
            var errors = new ValidationErrorCollector();
            var input = ReadProvider(doc, errors, needsEmail: true);
            if (errors.HasErrors()) return envelope.Invalid(errors);
            // Someone already signed up (or added) with this email: nothing changes, and the page says the same thing,
            // so the form never tells a stranger who is on the list.
            if (await uow.MedicalProviders.Query().AnyAsync(p => p.IsActive && p.Email == input.Email, cancellationToken))
                return envelope.Succeed(true);
            var proxy = ProxyIds.New(ProxyIds.MedicalProvider);
            var row = new MedicalProvider
            {
                Proxy = proxy, PartKey = ProxyIds.PartKeyOf(proxy), Kind = input.Kind, ProviderName = input.Name,
                Credentials = input.Credentials, LicenseNumber = input.LicenseNumber, LicenseState = input.LicenseState,
                Email = input.Email!, Phone = input.Phone, Languages = input.Languages, About = input.About,
                Status = Pending, Source = "public",
            };
            await uow.MedicalProviders.AddAsync(row, cancellationToken);
            await SavePracticesAsync(row, input.Practices, cancellationToken);
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    // ------------------------------------------------------------------------------------------------ reviews

    public Task<DSMEnvelope<ProviderReviewDoc>> SaveReviewAsync(string providerId, ProviderReviewSaveDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<ProviderReviewDoc>(nameof(MissionPapersFacade), async envelope =>
        {
            var s = await ScopeAsync(cancellationToken);
            var prov = await uow.MedicalProviders.Query().FirstOrDefaultAsync(p => p.Proxy == providerId && p.IsActive && p.Status == Approved, cancellationToken);
            if (prov is null || !s.SeesProviders) return envelope.NotFound("Provider");
            if (s.Role != PmKind || s.Me is null) return NotAllowed(envelope, "Only future missionaries review the doctor or dentist they went to.");
            var pmId = s.Me.MentorshipPersonID;
            var went = await uow.MissionPapers.Query().AnyAsync(m => m.IsActive && m.PersonId == pmId
                           && (m.DoctorId == prov.MedicalProviderID || m.DentistId == prov.MedicalProviderID), cancellationToken)
                       || await uow.MedicalForms.Query().AnyAsync(f => f.IsActive && f.PersonId == pmId && f.ProviderId == prov.MedicalProviderID, cancellationToken);
            if (!went) return NotAllowed(envelope, "Pick this doctor or dentist first, then tell how it went.");

            var errors = new ValidationErrorCollector();
            if (doc.Rating is < 1 or > 5) errors.AddError("rating", "rating must be from 1 to 5.");
            var comment = errors.Text(doc.Comment?.Replace("\r\n", "\n"), "comment", 1000);
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var row = await uow.MedicalProviderReviews.Query(asNoTracking: false)
                .FirstOrDefaultAsync(r => r.IsActive && r.ProviderId == prov.MedicalProviderID && r.PersonId == pmId, cancellationToken);
            if (row is null)
            {
                var proxy = ProxyIds.New(ProxyIds.MedicalProviderReview);
                row = new MedicalProviderReview { Proxy = proxy, PartKey = ProxyIds.PartKeyOf(proxy), ProviderId = prov.MedicalProviderID, PersonId = pmId };
                await uow.MedicalProviderReviews.AddAsync(row, cancellationToken);
            }
            row.Rating = (byte)doc.Rating;
            row.Comment = comment;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new ProviderReviewDoc { Id = row.Proxy, Rating = row.Rating, Comment = row.Comment, Created = FacadeKit.Ms(row.CreatedDate), Mine = true });
        });

    public Task<DSMEnvelope<bool>> DeleteReviewAsync(string providerId, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(MissionPapersFacade), async envelope =>
        {
            var s = await ScopeAsync(cancellationToken);
            if (s.Role != PmKind || s.Me is null) return envelope.NotFound("Review");
            var pmId = s.Me.MentorshipPersonID;
            var row = await uow.MedicalProviderReviews.Query(asNoTracking: false)
                .FirstOrDefaultAsync(r => r.IsActive && r.PersonId == pmId && r.Provider!.Proxy == providerId, cancellationToken);
            if (row is null) return envelope.NotFound("Review");
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    public Task<DSMEnvelope<bool>> HideReviewAsync(string reviewId, bool hidden, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(MissionPapersFacade), async envelope =>
        {
            var s = await ScopeAsync(cancellationToken);
            if (!s.Approves) return NotAllowed(envelope, "Only the bishopric hides reviews.");
            var row = await uow.MedicalProviderReviews.Query(asNoTracking: false).FirstOrDefaultAsync(r => r.IsActive && r.Proxy == reviewId, cancellationToken);
            if (row is null) return envelope.NotFound("Review");
            row.IsHidden = hidden;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });
}
