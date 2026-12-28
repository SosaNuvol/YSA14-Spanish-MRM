using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NVL9.DSM.Core;
using NVL9.DSM.Core.Codes;
using NVL9.DSM.Core.Models;
using Ysa14.Business.Dsm;
using Ysa14.Business.Helpers;
using Ysa14.Business.Models;
using Ysa14.Business.Security;
using Ysa14.Business.Services;
using Ysa14.Data.Models.YSA;
using Ysa14.DataAccess;

namespace Ysa14.Business.Facades;

/// <summary>A person in the mentorship program (YSA.MentorshipPeople).</summary>
public sealed class MentorshipPersonDoc
{
    public string Id { get; set; } = "";
    /// <summary>mentor (a returned missionary), pm (a potential missionary) or manager (an external manager). Fixed once saved.</summary>
    public string? Kind { get; set; }
    /// <summary>Member proxy, when they are a ward member.</summary>
    public string? MemberId { get; set; }
    /// <summary>The name to show. Saving: required when there is no member (otherwise the roster's name is used).</summary>
    public string? Name { get; set; }
    /// <summary>The address they sign in with to the PMM app.</summary>
    public string? Email { get; set; }
    public string? Phone { get; set; }
    /// <summary>M or F. Required for mentors and PMs: a PM's mentor is always the same gender.</summary>
    public string? Gender { get; set; }
    /// <summary>For a pm: their mentor's id.</summary>
    public string? MentorId { get; set; }
    /// <summary>For a mentor: the external manager over their group.</summary>
    public string? ManagerId { get; set; }
    /// <summary>"yyyy-MM-dd": when they started in the program.</summary>
    public string? StartDate { get; set; }
    /// <summary>The bishopric's notes. Only the bishopric and the mission leader get them.</summary>
    public string? Notes { get; set; }
    /// <summary>Answer only: their stage on the future missionaries board (pm who is a member).</summary>
    public string? Stage { get; set; }
    /// <summary>Answer only: the member's photo (YSA.Photos proxy) for the bishopric's view.</summary>
    public string? PhotoId { get; set; }
    /// <summary>Answer only, for a PM whose ministering plan the person asking sees: when it was last saved (ms), 0 when there is none yet.</summary>
    public long? PlanUpdated { get; set; }
    /// <summary>
    /// Weekly WhatsApp reminder of their active goals: true when they agreed. Saving: null leaves it as it is. Only the
    /// bishopric, the mission leader and the person themselves get it.
    /// </summary>
    public bool? WhatsApp { get; set; }
    /// <summary>Answer only: when the last reminder was tried (ms), and "sent" or why not (no-phone, no-goals, failed: ...).</summary>
    public long? LastReminderAt { get; set; }
    public string? LastReminderResult { get; set; }
    public long? Updated { get; set; }
}

/// <summary>A person's own choice about the weekly WhatsApp reminder (PUT /api/mentorship/me/reminders).</summary>
public sealed class MentorshipMyRemindersDoc
{
    public bool On { get; set; }
    /// <summary>The WhatsApp number to use; null leaves the one on file.</summary>
    public string? Phone { get; set; }
}

/// <summary>A goal of a PM or a mentor, with its check-ins.</summary>
public sealed class MentorshipGoalDoc
{
    public string Id { get; set; } = "";
    /// <summary>Whose goal it is (a pm or a mentor). Fixed once saved.</summary>
    public string? PersonId { get; set; }
    public string? Title { get; set; }
    /// <summary>scripture, pmg, prayer, temple, church, health, papers, service or other.</summary>
    public string? Category { get; set; }
    public string? Details { get; set; }
    public string? TargetDate { get; set; }
    /// <summary>active, done or dropped.</summary>
    public string? Status { get; set; }
    public string? DoneDate { get; set; }
    /// <summary>Answer only: who set it.</summary>
    public string? SetBy { get; set; }
    public long? Updated { get; set; }
    /// <summary>Answer only: may the person asking change or delete it (not only check in).</summary>
    public bool CanEdit { get; set; }
    /// <summary>Answer only, newest first.</summary>
    public List<MentorshipCheckInDoc> CheckIns { get; set; } = [];
}

/// <summary>A check-in on a goal (POST /api/mentorship/goals/{id}/checkins).</summary>
public sealed class MentorshipCheckInDoc
{
    /// <summary>A new YSMK proxy (the page makes it).</summary>
    public string Id { get; set; } = "";
    public string? Date { get; set; }
    public string? Note { get; set; }
    /// <summary>Saving: optionally mark the goal done or active again at the same time.</summary>
    public string? Status { get; set; }
    /// <summary>Answer only.</summary>
    public string? Author { get; set; }
}

/// <summary>A thought, scripture, video or picture shared with a mentor's group.</summary>
public sealed class MentorshipPostDoc
{
    public string Id { get; set; } = "";
    /// <summary>The group: the mentor's id. Fixed once saved.</summary>
    public string? GroupId { get; set; }
    /// <summary>thought, scripture, video or picture.</summary>
    public string? Kind { get; set; }
    public string? Title { get; set; }
    public string? Body { get; set; }
    public string? ScriptureRef { get; set; }
    /// <summary>An https link (a video on YouTube or ChurchofJesusChrist.org, ...).</summary>
    public string? LinkUrl { get; set; }
    /// <summary>A picture uploaded with POST /api/mentorship/photos.</summary>
    public string? PhotoId { get; set; }
    /// <summary>Answer only.</summary>
    public string? Author { get; set; }
    public long? Created { get; set; }
    /// <summary>Answer only: may the person asking change or delete it.</summary>
    public bool CanEdit { get; set; }
}

/// <summary>How a potential missionary is doing on one item of their ministering plan.</summary>
public sealed class MentorshipPlanItemDoc
{
    /// <summary>good, working or help; empty when not looked at yet.</summary>
    public string? Status { get; set; }
    public string? Note { get; set; }
}

/// <summary>
/// A potential missionary's individual ministering plan (Plan de Ministración Individual), GET and PUT
/// /api/mentorship/plans/{personId}. Their mentor, their manager and the bishopric see and change it; the mission leader
/// reads it without the private items (emotional health and illnesses); the PM does not see it.
/// </summary>
public sealed class MentorshipPlanDoc
{
    /// <summary>The PM (YSMP).</summary>
    public string PersonId { get; set; } = "";
    public string? Ward { get; set; }
    public string? Stake { get; set; }
    /// <summary>"yyyy-MM-dd" when each step was done, or null: visited and invited, parents/youth interviewed, ministering
    /// brothers assigned, invited to the missionary brigade, enrolled in mission and temple prep.</summary>
    public string? VisitedOn { get; set; }
    public string? InterviewedOn { get; set; }
    public string? MinistersOn { get; set; }
    public string? BrigadeOn { get; set; }
    public string? PrepClassOn { get; set; }
    /// <summary>By item (see <see cref="MentorshipFacade.PlanItems"/>). Saving replaces them all.</summary>
    public Dictionary<string, MentorshipPlanItemDoc> Progress { get; set; } = [];
    public string? BiggestChallenge { get; set; }
    public string? OtherChallenges { get; set; }
    public string? MinisteringPlan { get; set; }
    public string? FamilyGoals { get; set; }
    /// <summary>Answer only: who saved it last, and when (ms). Null when there is no plan yet.</summary>
    public string? UpdatedBy { get; set; }
    public long? Updated { get; set; }
    /// <summary>Answer only: may the person asking change it.</summary>
    public bool CanEdit { get; set; }
    /// <summary>Answer only: false when the private items were left out.</summary>
    public bool Private { get; set; }
}

/// <summary>Who is asking, in the program.</summary>
/// <param name="Role">bishopric (manages the program), leader (the mission leader: reads everything), mentor, pm, manager, or none.</param>
/// <param name="PersonId">Their own YSA.MentorshipPeople id, when they are in the program.</param>
/// <param name="CanPost">May share with a group (mentors, managers and the bishopric).</param>
public sealed record MentorshipMeDoc(string Role, string? PersonId, string Name, bool CanManage, bool CanPost);

/// <summary>Everything the person asking may see (GET /api/mentorship).</summary>
public sealed class MentorshipViewDoc
{
    public MentorshipMeDoc Me { get; set; } = new("none", null, "", false, false);
    public List<MentorshipPersonDoc> People { get; set; } = [];
    public List<MentorshipGoalDoc> Goals { get; set; } = [];
    /// <summary>Newest first, at most <see cref="MentorshipFacade.PostLimit"/>.</summary>
    public List<MentorshipPostDoc> Posts { get; set; } = [];
    /// <summary>WhatsApp reminders are set up on this server (otherwise the switch is hidden).</summary>
    public bool RemindersOn { get; set; }
}

/// <summary>
/// The Missionary Mentorship Program (Programa de Mentoría Misional). Anyone signed in may ask; each person only gets
/// their part:
/// <list type="bullet">
/// <item>The bishopric (SuperAdmin) sees everything and is the only one who enrolls people and pairs them.</item>
/// <item>The ward mission leader (YSA.AppUsers.CanSeeMentorship) sees everything, read only.</item>
/// <item>A PM sees themselves, their mentor and their mentor's manager, their own goals (and checks in on them), and
/// their group's posts.</item>
/// <item>A mentor sees themselves, their PMs and their manager; sets and checks in on their PMs' goals; checks in on
/// their own goals; shares with their group.</item>
/// <item>A manager (EM) sees the groups they are over (the mentors and their PMs); sets goals for both; shares with
/// those groups.</item>
/// </list>
/// </summary>
public interface IMentorshipFacade
{
    Task<DSMEnvelope<MentorshipViewDoc>> GetAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<MentorshipPersonDoc>> SavePersonAsync(string id, MentorshipPersonDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> RemovePersonAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>Send the PMM sign-in invitation to the person's email. Answers sent, exists or failed.</summary>
    Task<DSMEnvelope<string>> InvitePersonAsync(string id, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<SavedDto>> SaveGoalAsync(string id, MentorshipGoalDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> DeleteGoalAsync(string id, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<SavedDto>> CheckInAsync(string goalId, MentorshipCheckInDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<SavedDto>> SavePostAsync(string id, MentorshipPostDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> DeletePostAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>Store a picture for a post (whoever may post).</summary>
    Task<DSMEnvelope<PhotoDto>> UploadPhotoAsync(byte[] content, string? contentType, CancellationToken cancellationToken = default);
    /// <summary>A post's picture, for whoever sees the post.</summary>
    Task<DSMEnvelope<PhotoContent>> GetPhotoAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>Turn one's own weekly WhatsApp reminder on or off (anyone in the program).</summary>
    Task<DSMEnvelope<MentorshipPersonDoc>> SetMyRemindersAsync(MentorshipMyRemindersDoc doc, CancellationToken cancellationToken = default);
    /// <summary>Send a person's reminder now, to check it reaches them (bishopric). Answers sent, no-phone, no-goals, off or failed: ...</summary>
    Task<DSMEnvelope<string>> RemindNowAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>A PM's ministering plan (an empty one when none was saved yet).</summary>
    Task<DSMEnvelope<MentorshipPlanDoc>> GetPlanAsync(string personId, CancellationToken cancellationToken = default);
    /// <summary>Save a PM's ministering plan (their mentor, their manager or the bishopric).</summary>
    Task<DSMEnvelope<MentorshipPlanDoc>> SavePlanAsync(string personId, MentorshipPlanDoc doc, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class MentorshipFacade(IUnitOfWork uow, ICurrentUser user, IMemoryCache cache, IIdentityInvitations invitations,
    MentorshipReminders reminders)
    : IMentorshipFacade
{
    public const string Mentor = "mentor", Pm = "pm", Manager = "manager";
    public static readonly string[] Kinds = [Mentor, Pm, Manager];
    public static readonly string[] Categories = ["scripture", "pmg", "prayer", "temple", "church", "health", "papers", "service", "other"];
    public static readonly string[] GoalStatuses = ["active", "done", "dropped"];
    public static readonly string[] PostKinds = ["thought", "scripture", "video", "picture"];
    public const int PostLimit = 200;

    /// <summary>The ministering plan's progress items, by area, as on the paper form. Worthiness is left out: the form
    /// leaves it to bishops and stake presidents.</summary>
    public static readonly (string Area, string[] Items)[] PlanAreas =
    [
        ("spiritual", ["testimony", "scriptures", "recommend", "blessing"]),
        ("financial", ["work", "sacrifice"]),
        ("emotional", ["emotional", "anxiety"]),
        ("social", ["social", "media", "studies", "friends"]),
        ("physical", ["illness", "habits"]),
    ];
    public static readonly string[] PlanItems = PlanAreas.SelectMany(a => a.Items).ToArray();
    /// <summary>Emotional health and illnesses: only the PM's mentor, their manager and the bishopric see these.</summary>
    public static readonly string[] PrivatePlanItems = ["emotional", "anxiety", "illness"];
    public static readonly string[] PlanStatuses = ["good", "working", "help"];

    /// <summary>What the person asking may see and do. Ids are YSA.MentorshipPeople keys.</summary>
    private sealed class Scope
    {
        public string Role = "none";
        public MentorshipPerson? Me;
        /// <summary>Sees everyone (bishopric, mission leader).</summary>
        public bool All;
        /// <summary>Enrolls and pairs people (bishopric).</summary>
        public bool Manage;
        public HashSet<int> People = [];
        /// <summary>Whose goals they see and check in on.</summary>
        public HashSet<int> GoalOwners = [];
        /// <summary>Whose goals they set, change and delete.</summary>
        public HashSet<int> GoalEditors = [];
        /// <summary>The groups (mentor ids) whose posts they see.</summary>
        public HashSet<int> Groups = [];
        /// <summary>The groups they may post to.</summary>
        public HashSet<int> PostGroups = [];
        public bool SeesPerson(int id) => All || People.Contains(id);
        public bool SeesGoalsOf(int id) => All || GoalOwners.Contains(id);
        public bool EditsGoalsOf(int id) => Manage || GoalEditors.Contains(id);
        public bool SeesGroup(int id) => All || Groups.Contains(id);
        public bool PostsTo(int id) => Manage || PostGroups.Contains(id);
        /// <summary>A PM's ministering plan: their mentor, their manager and the bishopric (who change it) and the mission leader.</summary>
        public bool SeesPlanOf(int id) => EditsGoalsOf(id) || Role == "leader";
        /// <summary>The plan's private items (emotional health, illnesses): not the mission leader.</summary>
        public bool SeesPrivatePlanOf(int id) => EditsGoalsOf(id);
    }

    private static DSMEnvelope<T> NotAllowed<T>(DSMEnvelope<T> envelope, string message) =>
        envelope.Fail(DSMEnvelopeCodeEnum.API_DATABASE_03022, message);

    private async Task<Scope> ScopeAsync(CancellationToken ct)
    {
        var scope = new Scope();
        var email = MemberNotesFacade.NormalizeEmail(user.Email);
        if (email is not null)
            scope.Me = await uow.MentorshipPeople.Query().FirstOrDefaultAsync(p => p.IsActive && p.Email == email, ct);

        if (user.IsSuperAdmin)
        {
            scope.Role = "bishopric";
            scope.All = scope.Manage = true;
            return scope;
        }
        if (email is not null && user.Role != Roles.None
            && await uow.AppUsers.Query().AnyAsync(u => u.Email == email && u.IsActive && u.CanSeeMentorship, ct))
        {
            scope.Role = "leader";
            scope.All = true;
            return scope;
        }

        var me = scope.Me;
        if (me is null) return scope;
        scope.Role = me.Kind;
        scope.People.Add(me.MentorshipPersonID);
        switch (me.Kind)
        {
            case Pm:
                scope.GoalOwners.Add(me.MentorshipPersonID);
                if (me.MentorId is { } mentorId)
                {
                    scope.People.Add(mentorId);
                    scope.Groups.Add(mentorId);
                    var managerId = await uow.MentorshipPeople.Query().Where(p => p.MentorshipPersonID == mentorId && p.IsActive)
                        .Select(p => p.ManagerId).FirstOrDefaultAsync(ct);
                    if (managerId is { } m) scope.People.Add(m);
                }
                break;
            case Mentor:
                scope.GoalOwners.Add(me.MentorshipPersonID);
                scope.Groups.Add(me.MentorshipPersonID);
                scope.PostGroups.Add(me.MentorshipPersonID);
                if (me.ManagerId is { } mgr) scope.People.Add(mgr);
                var pms = await uow.MentorshipPeople.Query().Where(p => p.IsActive && p.Kind == Pm && p.MentorId == me.MentorshipPersonID)
                    .Select(p => p.MentorshipPersonID).ToListAsync(ct);
                foreach (var id in pms) { scope.People.Add(id); scope.GoalOwners.Add(id); scope.GoalEditors.Add(id); }
                break;
            case Manager:
                var mentors = await uow.MentorshipPeople.Query().Where(p => p.IsActive && p.Kind == Mentor && p.ManagerId == me.MentorshipPersonID)
                    .Select(p => p.MentorshipPersonID).ToListAsync(ct);
                var theirPms = await uow.MentorshipPeople.Query()
                    .Where(p => p.IsActive && p.Kind == Pm && p.MentorId != null && mentors.Contains(p.MentorId.Value))
                    .Select(p => p.MentorshipPersonID).ToListAsync(ct);
                foreach (var id in mentors.Concat(theirPms)) { scope.People.Add(id); scope.GoalOwners.Add(id); scope.GoalEditors.Add(id); }
                foreach (var id in mentors) { scope.Groups.Add(id); scope.PostGroups.Add(id); }
                break;
        }
        return scope;
    }

    internal static string NameOf(MentorshipPerson p, Member? m) =>
        !string.IsNullOrWhiteSpace(p.PersonName) ? p.PersonName!
        : m is null ? ""
        : $"{(string.IsNullOrWhiteSpace(m.PreferredName) ? m.GivenNames : m.PreferredName)} {m.Surnames}".Trim();

    private async Task<string> MyNameAsync(Scope scope, CancellationToken ct)
    {
        if (scope.Me is { } me)
        {
            var m = me.MemberId is null ? null : await uow.Members.Query().FirstOrDefaultAsync(x => x.MemberID == me.MemberId, ct);
            var n = NameOf(me, m);
            if (n.Length > 0) return n;
        }
        var display = await uow.AppUsers.Query().Where(u => u.Email == user.Email).Select(u => u.DisplayName).FirstOrDefaultAsync(ct);
        return string.IsNullOrWhiteSpace(display) ? user.Email : display!;
    }

    public Task<DSMEnvelope<MentorshipViewDoc>> GetAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MentorshipViewDoc>(nameof(MentorshipFacade), async envelope =>
        {
            var scope = await ScopeAsync(cancellationToken);
            var view = new MentorshipViewDoc
            {
                Me = new MentorshipMeDoc(scope.Role, scope.Me?.Proxy, await MyNameAsync(scope, cancellationToken), scope.Manage,
                    scope.Manage || scope.PostGroups.Count > 0),
                RemindersOn = reminders.Enabled,
            };
            if (scope.Role == "none") return envelope.Succeed(view);

            var people = await uow.MentorshipPeople.Query().Where(p => p.IsActive)
                .Select(p => new { p, p.Member, PhotoProxy = p.Member != null && p.Member.Photo != null ? p.Member.Photo.Proxy : null })
                .ToListAsync(cancellationToken);
            var proxyOf = people.ToDictionary(x => x.p.MentorshipPersonID, x => x.p.Proxy);
            var plans = await uow.MentorshipPlans.Query().Where(p => p.IsActive)
                .Select(p => new { p.PersonId, p.ModifiedDate }).ToDictionaryAsync(p => p.PersonId, p => p.ModifiedDate, cancellationToken);
            var stages = await uow.MissionaryCandidates.Query().Where(c => c.IsActive)
                .Select(c => new { c.MissionaryCandidateID, c.Stage }).ToDictionaryAsync(c => c.MissionaryCandidateID, c => c.Stage, cancellationToken);
            view.People = people.Where(x => scope.SeesPerson(x.p.MentorshipPersonID))
                .Select(x => new MentorshipPersonDoc
                {
                    Id = x.p.Proxy,
                    Kind = x.p.Kind,
                    MemberId = scope.All ? x.Member?.Proxy : null,
                    Name = NameOf(x.p, x.Member),
                    // A member who keeps their phone or email private: only the bishopric (and the person) see it.
                    Email = Hidden(scope, x.p, x.Member?.EmailPrivate) ? null : x.p.Email,
                    Phone = Hidden(scope, x.p, x.Member?.PhonePrivate) ? null : x.p.Phone ?? x.Member?.Phone,
                    Gender = x.p.Gender,
                    MentorId = x.p.MentorId is { } mid ? proxyOf.GetValueOrDefault(mid) : null,
                    ManagerId = x.p.ManagerId is { } gid ? proxyOf.GetValueOrDefault(gid) : null,
                    StartDate = FacadeKit.Day(x.p.StartDate),
                    Notes = scope.All ? x.p.Notes : null,
                    Stage = scope.All && x.p.MissionaryCandidateId is { } cid ? stages.GetValueOrDefault(cid) : null,
                    PhotoId = scope.All ? x.PhotoProxy : null,
                    PlanUpdated = x.p.Kind == Pm && scope.SeesPlanOf(x.p.MentorshipPersonID)
                        ? plans.TryGetValue(x.p.MentorshipPersonID, out var planAt) ? FacadeKit.Ms(planAt) : 0
                        : null,
                    WhatsApp = SeesReminders(scope, x.p) ? x.p.WhatsAppReminders : null,
                    LastReminderAt = SeesReminders(scope, x.p) && x.p.LastReminderAt is { } at ? FacadeKit.Ms(at) : null,
                    LastReminderResult = SeesReminders(scope, x.p) ? x.p.LastReminderResult : null,
                    Updated = FacadeKit.Ms(x.p.ModifiedDate),
                })
                .OrderBy(d => Array.IndexOf(Kinds, d.Kind)).ThenBy(d => d.Name)
                .ToList();

            var goals = await uow.MentorshipGoals.Query().Where(g => g.IsActive).ToListAsync(cancellationToken);
            goals = goals.Where(g => scope.SeesGoalsOf(g.PersonId)).ToList();
            var goalIds = goals.Select(g => g.MentorshipGoalID).ToList();
            var checkIns = await uow.MentorshipCheckIns.Query().Where(c => c.IsActive && goalIds.Contains(c.GoalId)).ToListAsync(cancellationToken);
            var byGoal = checkIns.GroupBy(c => c.GoalId).ToDictionary(g => g.Key, g => g
                .OrderByDescending(c => c.CheckInDate).ThenByDescending(c => c.CreatedDate)
                .Select(c => new MentorshipCheckInDoc { Id = c.Proxy, Date = FacadeKit.Day(c.CheckInDate), Note = c.Note, Author = c.AuthorName })
                .ToList());
            var setters = await NamesByEmailAsync(goals.Select(g => g.SetBy), people.Select(x => (x.p, x.Member)), cancellationToken);
            view.Goals = goals
                .OrderBy(g => Array.IndexOf(GoalStatuses, g.Status)).ThenBy(g => g.TargetDate ?? DateTime.MaxValue).ThenBy(g => g.Title)
                .Select(g => new MentorshipGoalDoc
                {
                    Id = g.Proxy,
                    PersonId = proxyOf.GetValueOrDefault(g.PersonId),
                    Title = g.Title,
                    Category = g.Category,
                    Details = g.Details,
                    TargetDate = FacadeKit.Day(g.TargetDate),
                    Status = g.Status,
                    DoneDate = FacadeKit.Day(g.DoneDate),
                    SetBy = g.SetBy is null ? null : setters.GetValueOrDefault(g.SetBy, g.SetBy),
                    Updated = FacadeKit.Ms(g.ModifiedDate),
                    CanEdit = scope.EditsGoalsOf(g.PersonId),
                    CheckIns = byGoal.GetValueOrDefault(g.MentorshipGoalID) ?? [],
                }).ToList();

            var posts = await uow.MentorshipPosts.Query().Where(p => p.IsActive)
                .OrderByDescending(p => p.CreatedDate).Take(PostLimit * 4)
                .Select(p => new { p, PhotoProxy = p.Photo != null ? p.Photo.Proxy : null })
                .ToListAsync(cancellationToken);
            view.Posts = posts.Where(x => scope.SeesGroup(x.p.GroupMentorId)).Take(PostLimit)
                .Select(x => new MentorshipPostDoc
                {
                    Id = x.p.Proxy,
                    GroupId = proxyOf.GetValueOrDefault(x.p.GroupMentorId),
                    Kind = x.p.Kind,
                    Title = x.p.Title,
                    Body = x.p.Body,
                    ScriptureRef = x.p.ScriptureRef,
                    LinkUrl = x.p.LinkUrl,
                    PhotoId = x.PhotoProxy,
                    Author = x.p.AuthorName,
                    Created = FacadeKit.Ms(x.p.CreatedDate),
                    CanEdit = scope.Manage || (x.p.AuthorEmail is not null && x.p.AuthorEmail == MemberNotesFacade.NormalizeEmail(user.Email)),
                }).ToList();
            return envelope.Succeed(view);
        });

    /// <summary>A member's phone or email they keep private: hidden from everyone in the program but the bishopric and themselves.</summary>
    private static bool Hidden(Scope scope, MentorshipPerson p, bool? isPrivate) =>
        isPrivate == true && !scope.Manage && scope.Me?.MentorshipPersonID != p.MentorshipPersonID;

    private static bool SeesReminders(Scope scope, MentorshipPerson p) => scope.All || scope.Me?.MentorshipPersonID == p.MentorshipPersonID;

    private static void SetReminders(MentorshipPerson row, bool on)
    {
        if (on && !row.WhatsAppReminders) row.WhatsAppConsentAt = DateTimeOffset.UtcNow;
        row.WhatsAppReminders = on;
    }

    /// <summary>A name for each email: the program's people first, then the access list's display names.</summary>
    private async Task<Dictionary<string, string>> NamesByEmailAsync(IEnumerable<string?> emails,
        IEnumerable<(MentorshipPerson p, Member? m)> people, CancellationToken ct)
    {
        var wanted = emails.Where(e => e is not null).Select(e => e!).Distinct().ToList();
        var names = new Dictionary<string, string>();
        foreach (var (p, m) in people)
            if (p.Email is not null && wanted.Contains(p.Email)) names[p.Email] = NameOf(p, m);
        var rest = wanted.Where(e => !names.ContainsKey(e)).ToList();
        if (rest.Count > 0)
            foreach (var u in await uow.AppUsers.Query().Where(u => rest.Contains(u.Email) && u.DisplayName != null)
                         .Select(u => new { u.Email, u.DisplayName }).ToListAsync(ct))
                names[u.Email] = u.DisplayName!;
        return names;
    }

    /// <summary>"M", "F" or null from M/F, Male/Female, Masculino/Femenino, Hombre/Mujer (as the roster may have it).</summary>
    public static string? NormalizeGender(string? value)
    {
        var g = value?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(g)) return null;
        if (g.StartsWith('f') || g.StartsWith('w') || g.StartsWith("mujer") || g.StartsWith("herma") && g.EndsWith('a') || g.StartsWith("hna") || g.StartsWith("sis"))
            return "F";
        if (g.StartsWith('m') || g.StartsWith('h') || g.StartsWith('b')) return "M";
        return null;
    }

    public Task<DSMEnvelope<MentorshipPersonDoc>> SavePersonAsync(string id, MentorshipPersonDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MentorshipPersonDoc>(nameof(MentorshipFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return NotAllowed(envelope, "Only the bishopric enrolls people in the mentorship program.");
            if (!ProxyIds.IsValid(id, ProxyIds.MentorshipPerson)) return envelope.Invalid("id", "Not a mentorship id.");

            var row = await uow.MentorshipPeople.Query(asNoTracking: false).FirstOrDefaultAsync(p => p.Proxy == id, cancellationToken);
            if (row is not null && !row.IsActive) return envelope.NotFound("Person");

            var errors = new ValidationErrorCollector();
            var kind = row?.Kind ?? errors.OneOf(doc.Kind, "kind", "", Kinds);
            if (row is null && string.IsNullOrEmpty(doc.Kind)) errors.AddError("kind", "kind is required.");
            if (row is not null && !string.IsNullOrEmpty(doc.Kind) && doc.Kind != row.Kind)
                errors.AddError("kind", "Someone's part in the program can not change; remove them and add them again.");

            var memberId = await Lookups.MemberIdAsync(uow, errors, doc.MemberId, cancellationToken);
            var member = memberId is null ? null : await uow.Members.Query().FirstOrDefaultAsync(m => m.MemberID == memberId, cancellationToken);
            var name = errors.Text(doc.Name, "name", 200);
            // The roster's name is used for a member; keep a typed name only when it differs.
            if (member is not null && name is not null && name == NameOf(new MentorshipPerson(), member)) name = null;
            Lookups.RequirePerson(errors, memberId, name);

            var email = errors.Text(doc.Email, "email", 254)?.ToLowerInvariant();
            if (email is null && member is not null && doc.Email is null) email = MemberNotesFacade.NormalizeEmail(member.Email);
            if (email is not null && !email.Contains('@')) errors.AddError("email", "email is not an email address.");
            if (email is not null && await uow.MentorshipPeople.Query()
                    .AnyAsync(p => p.IsActive && p.Email == email && p.Proxy != id, cancellationToken))
                errors.AddError("email", "Someone else in the program already signs in with that email.");
            var phone = errors.Text(doc.Phone, "phone", 40);

            var gender = NormalizeGender(doc.Gender) ?? NormalizeGender(member?.Gender);
            if (!string.IsNullOrWhiteSpace(doc.Gender) && NormalizeGender(doc.Gender) is null)
                errors.AddError("gender", "gender must be M or F.");
            if (gender is null && kind is Mentor or Pm)
                errors.AddError("gender", "Mentors and potential missionaries need a gender (M or F): mentors only have PMs of their own gender.");

            int? mentorId = null, managerId = null;
            if (!string.IsNullOrEmpty(doc.MentorId))
            {
                if (kind != Pm) errors.AddError("mentorId", "Only a potential missionary has a mentor.");
                else
                {
                    var mentor = await uow.MentorshipPeople.Query()
                        .Where(p => p.Proxy == doc.MentorId && p.IsActive && p.Kind == Mentor)
                        .Select(p => new { p.MentorshipPersonID, p.Gender }).FirstOrDefaultAsync(cancellationToken);
                    if (mentor is null) errors.AddError("mentorId", "That mentor is not in the program.");
                    else if (gender is not null && mentor.Gender != gender)
                        errors.AddError("mentorId", "A mentor only mentors potential missionaries of their own gender.");
                    else mentorId = mentor.MentorshipPersonID;
                }
            }
            if (!string.IsNullOrEmpty(doc.ManagerId))
            {
                if (kind != Mentor) errors.AddError("managerId", "Only a mentor's group has a manager.");
                else
                {
                    managerId = await uow.MentorshipPeople.Query()
                        .Where(p => p.Proxy == doc.ManagerId && p.IsActive && p.Kind == Manager)
                        .Select(p => (int?)p.MentorshipPersonID).FirstOrDefaultAsync(cancellationToken);
                    if (managerId is null) errors.AddError("managerId", "That manager is not in the program.");
                }
            }
            // A mentor who changes gender would leave PMs of the other gender with them.
            if (row is { Kind: Mentor } && gender is not null && gender != row.Gender
                && await uow.MentorshipPeople.Query().AnyAsync(p => p.IsActive && p.MentorId == row.MentorshipPersonID, cancellationToken))
                errors.AddError("gender", "This mentor has potential missionaries; move them to another mentor first.");
            var start = errors.Date(doc.StartDate, "startDate");
            var notes = errors.Text(doc.Notes?.Replace("\r\n", "\n"), "notes", 2000);
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var oldEmail = row?.Email;
            if (row is null)
            {
                row = new MentorshipPerson { Proxy = id, PartKey = ProxyIds.PartKeyOf(id), Kind = kind, StartDate = DateTime.Today };
                await uow.MentorshipPeople.AddAsync(row, cancellationToken);
            }
            row.MemberId = memberId;
            row.PersonName = name;
            row.Email = email;
            row.Phone = phone;
            row.Gender = gender;
            row.MentorId = mentorId;
            row.ManagerId = managerId;
            if (start is not null) row.StartDate = start;
            row.Notes = notes;
            if (doc.WhatsApp is { } wa) SetReminders(row, wa);

            // A PM who is a member is on the future missionaries board, with their mentor as who helps them prepare.
            if (kind == Pm && memberId is not null)
            {
                var candidate = await uow.MissionaryCandidates.Query(asNoTracking: false)
                    .Where(c => c.IsActive && (c.MissionaryCandidateID == row.MissionaryCandidateId || c.MemberId == memberId))
                    .OrderByDescending(c => c.MissionaryCandidateID == row.MissionaryCandidateId).FirstOrDefaultAsync(cancellationToken);
                if (candidate is null)
                {
                    var proxy = ProxyIds.New(ProxyIds.MissionaryCandidate);
                    candidate = new MissionaryCandidate { Proxy = proxy, PartKey = ProxyIds.PartKeyOf(proxy), MemberId = memberId, Stage = "interested" };
                    await uow.MissionaryCandidates.AddAsync(candidate, cancellationToken);
                }
                if (mentorId is not null)
                {
                    var mentor = await uow.MentorshipPeople.Query().Where(p => p.MentorshipPersonID == mentorId)
                        .Select(p => new { p, p.Member }).FirstAsync(cancellationToken);
                    var helper = NameOf(mentor.p, mentor.Member);
                    candidate.Helper = helper.Length > 150 ? helper[..150] : helper;
                }
                await uow.SaveChangesAsync(cancellationToken);
                row.MissionaryCandidateId = candidate.MissionaryCandidateID;
            }
            await uow.SaveChangesAsync(cancellationToken);
            // Someone who is not on the roster gets role None in the bishopric app (AppUserService); refresh it now.
            foreach (var e in new[] { oldEmail, email }) if (e is not null) cache.Remove("ysa14-access:" + e);

            return envelope.Succeed(new MentorshipPersonDoc
            {
                Id = row.Proxy, Kind = row.Kind, MemberId = doc.MemberId, Name = NameOf(row, member), Email = row.Email,
                Phone = row.Phone, Gender = row.Gender, MentorId = doc.MentorId, ManagerId = doc.ManagerId,
                StartDate = FacadeKit.Day(row.StartDate), Notes = row.Notes, WhatsApp = row.WhatsAppReminders,
                LastReminderAt = row.LastReminderAt is { } at ? FacadeKit.Ms(at) : null, LastReminderResult = row.LastReminderResult,
                Updated = FacadeKit.Ms(row.ModifiedDate),
            });
        });

    public Task<DSMEnvelope<MentorshipPersonDoc>> SetMyRemindersAsync(MentorshipMyRemindersDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MentorshipPersonDoc>(nameof(MentorshipFacade), async envelope =>
        {
            var scope = await ScopeAsync(cancellationToken);
            if (scope.Me is null) return envelope.NotFound("Person");
            var row = await uow.MentorshipPeople.Query(asNoTracking: false)
                .FirstAsync(p => p.MentorshipPersonID == scope.Me.MentorshipPersonID, cancellationToken);
            var member = row.MemberId is null ? null : await uow.Members.Query().FirstOrDefaultAsync(m => m.MemberID == row.MemberId, cancellationToken);

            var errors = new ValidationErrorCollector();
            var phone = doc.Phone is null ? row.Phone : errors.Text(doc.Phone, "phone", 40);
            if (doc.Phone is not null && phone is not null && Phones.ToE164(phone) is null)
                errors.AddError("phone", "Write the number with its area code (and +country code outside the US).");
            if (errors.HasErrors()) return envelope.Invalid(errors);
            row.Phone = phone;
            if (doc.On && row.Kind == Manager)
                return envelope.Invalid("on", "Reminders are for potential missionaries' and mentors' goals.");
            if (doc.On && MentorshipReminders.PhoneOf(row, member) is null)
                return envelope.Invalid("phone", "Add your WhatsApp number first.");
            SetReminders(row, doc.On);
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new MentorshipPersonDoc
            {
                Id = row.Proxy, Kind = row.Kind, Name = NameOf(row, member), Email = row.Email, Phone = row.Phone ?? member?.Phone,
                Gender = row.Gender, WhatsApp = row.WhatsAppReminders,
                LastReminderAt = row.LastReminderAt is { } at ? FacadeKit.Ms(at) : null, LastReminderResult = row.LastReminderResult,
                Updated = FacadeKit.Ms(row.ModifiedDate),
            });
        });

    public Task<DSMEnvelope<string>> RemindNowAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<string>(nameof(MentorshipFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return NotAllowed(envelope, "Only the bishopric sends a reminder by hand.");
            var row = await uow.MentorshipPeople.Query(asNoTracking: false).FirstOrDefaultAsync(p => p.Proxy == id && p.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Person");
            if (row.Kind == Manager) return envelope.Invalid("id", "Reminders are for potential missionaries' and mentors' goals.");
            if (!row.WhatsAppReminders) return envelope.Invalid("whatsApp", "They have not agreed to WhatsApp reminders.");
            if (!reminders.Enabled) return envelope.Invalid("whatsApp", "WhatsApp is not set up on this server.");
            var result = await reminders.SendAsync(row, cancellationToken);
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(result);
        });

    /// <summary>The plan's progress from its JSON, keeping only known items and statuses (and the private items only when asked).</summary>
    public static Dictionary<string, MentorshipPlanItemDoc> ReadProgress(string? json, bool withPrivate)
    {
        var result = new Dictionary<string, MentorshipPlanItemDoc>();
        if (string.IsNullOrWhiteSpace(json)) return result;
        Dictionary<string, MentorshipPlanItemDoc>? stored;
        try { stored = JsonSerializer.Deserialize<Dictionary<string, MentorshipPlanItemDoc>>(json, JsonOptions); }
        catch (JsonException) { return result; }
        foreach (var (key, item) in stored ?? [])
        {
            if (item is null || !PlanItems.Contains(key) || (!withPrivate && PrivatePlanItems.Contains(key))) continue;
            result[key] = new MentorshipPlanItemDoc { Status = item.Status, Note = item.Note };
        }
        return result;
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    private async Task<(MentorshipPerson? Pm, Scope Scope)> PlanOwnerAsync(string personId, CancellationToken ct)
    {
        var scope = await ScopeAsync(ct);
        var pm = await uow.MentorshipPeople.Query().FirstOrDefaultAsync(p => p.Proxy == personId && p.IsActive && p.Kind == Pm, ct);
        return (pm is null || !scope.SeesPlanOf(pm.MentorshipPersonID) ? null : pm, scope);
    }

    private static MentorshipPlanDoc PlanDoc(string personId, MentorshipPlan? row, bool canEdit, bool withPrivate) => new()
    {
        PersonId = personId,
        Ward = row?.Ward,
        Stake = row?.Stake,
        VisitedOn = FacadeKit.Day(row?.VisitedOn),
        InterviewedOn = FacadeKit.Day(row?.InterviewedOn),
        MinistersOn = FacadeKit.Day(row?.MinistersOn),
        BrigadeOn = FacadeKit.Day(row?.BrigadeOn),
        PrepClassOn = FacadeKit.Day(row?.PrepClassOn),
        Progress = ReadProgress(row?.Progress, withPrivate),
        BiggestChallenge = row?.BiggestChallenge,
        OtherChallenges = row?.OtherChallenges,
        MinisteringPlan = row?.MinisteringPlan,
        FamilyGoals = row?.FamilyGoals,
        UpdatedBy = row?.UpdatedBy,
        Updated = row is null ? null : FacadeKit.Ms(row.ModifiedDate),
        CanEdit = canEdit,
        Private = withPrivate,
    };

    public Task<DSMEnvelope<MentorshipPlanDoc>> GetPlanAsync(string personId, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MentorshipPlanDoc>(nameof(MentorshipFacade), async envelope =>
        {
            var (pm, scope) = await PlanOwnerAsync(personId, cancellationToken);
            if (pm is null) return envelope.NotFound("Plan");
            var row = await uow.MentorshipPlans.Query().FirstOrDefaultAsync(p => p.IsActive && p.PersonId == pm.MentorshipPersonID, cancellationToken);
            return envelope.Succeed(PlanDoc(pm.Proxy, row, scope.EditsGoalsOf(pm.MentorshipPersonID), scope.SeesPrivatePlanOf(pm.MentorshipPersonID)));
        });

    public Task<DSMEnvelope<MentorshipPlanDoc>> SavePlanAsync(string personId, MentorshipPlanDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MentorshipPlanDoc>(nameof(MentorshipFacade), async envelope =>
        {
            var (pm, scope) = await PlanOwnerAsync(personId, cancellationToken);
            if (pm is null) return envelope.NotFound("Plan");
            if (!scope.EditsGoalsOf(pm.MentorshipPersonID))
                return NotAllowed(envelope, "Only their mentor, their manager or the bishopric change this plan.");

            var errors = new ValidationErrorCollector();
            string? Long(string? value, string field, int max) => errors.Text(value?.Replace("\r\n", "\n"), field, max);
            var ward = errors.Text(doc.Ward, "ward", 100);
            var stake = errors.Text(doc.Stake, "stake", 100);
            var visited = errors.Date(doc.VisitedOn, "visitedOn");
            var interviewed = errors.Date(doc.InterviewedOn, "interviewedOn");
            var ministers = errors.Date(doc.MinistersOn, "ministersOn");
            var brigade = errors.Date(doc.BrigadeOn, "brigadeOn");
            var prep = errors.Date(doc.PrepClassOn, "prepClassOn");
            var progress = new SortedDictionary<string, MentorshipPlanItemDoc>(StringComparer.Ordinal);
            foreach (var (key, item) in doc.Progress ?? [])
            {
                if (!PlanItems.Contains(key)) { errors.AddError("progress", $"\"{key}\" is not an item of the plan."); continue; }
                if (item is null) continue;
                var status = string.IsNullOrWhiteSpace(item.Status) ? null : errors.OneOf(item.Status, "progress." + key, "", PlanStatuses);
                var note = Long(item.Note, "progress." + key, 500);
                if (status is null && note is null) continue;
                progress[key] = new MentorshipPlanItemDoc { Status = status, Note = note };
            }
            var biggest = Long(doc.BiggestChallenge, "biggestChallenge", 2000);
            var other = Long(doc.OtherChallenges, "otherChallenges", 2000);
            var plan = Long(doc.MinisteringPlan, "ministeringPlan", 4000);
            var goals = Long(doc.FamilyGoals, "familyGoals", 2000);
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var row = await uow.MentorshipPlans.Query(asNoTracking: false)
                .FirstOrDefaultAsync(p => p.IsActive && p.PersonId == pm.MentorshipPersonID, cancellationToken);
            if (row is null)
            {
                var proxy = ProxyIds.New(ProxyIds.MentorshipPlan);
                row = new MentorshipPlan { Proxy = proxy, PartKey = ProxyIds.PartKeyOf(proxy), PersonId = pm.MentorshipPersonID };
                await uow.MentorshipPlans.AddAsync(row, cancellationToken);
            }
            row.Ward = ward;
            row.Stake = stake;
            row.VisitedOn = visited;
            row.InterviewedOn = interviewed;
            row.MinistersOn = ministers;
            row.BrigadeOn = brigade;
            row.PrepClassOn = prep;
            row.Progress = progress.Count == 0 ? null : JsonSerializer.Serialize(progress, JsonOptions);
            row.BiggestChallenge = biggest;
            row.OtherChallenges = other;
            row.MinisteringPlan = plan;
            row.FamilyGoals = goals;
            var name = await MyNameAsync(scope, cancellationToken);
            row.UpdatedBy = name.Length > 200 ? name[..200] : name;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(PlanDoc(pm.Proxy, row, true, true));
        });

    public Task<DSMEnvelope<bool>> RemovePersonAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(MentorshipFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return NotAllowed(envelope, "Only the bishopric enrolls people in the mentorship program.");
            var row = await uow.MentorshipPeople.Query(asNoTracking: false).FirstOrDefaultAsync(p => p.Proxy == id && p.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Person");
            if (await uow.MentorshipPeople.Query().AnyAsync(p => p.IsActive && (p.MentorId == row.MentorshipPersonID || p.ManagerId == row.MentorshipPersonID), cancellationToken))
                return envelope.Invalid("id", row.Kind == Mentor
                    ? "This mentor has potential missionaries; move them to another mentor first."
                    : "This manager is over mentors' groups; give those groups another manager first.");
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            if (row.Email is not null) cache.Remove("ysa14-access:" + row.Email);
            return envelope.Succeed(true);
        });

    public Task<DSMEnvelope<string>> InvitePersonAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<string>(nameof(MentorshipFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return NotAllowed(envelope, "Only the bishopric sends the invitations.");
            var row = await uow.MentorshipPeople.Query().Where(p => p.Proxy == id && p.IsActive)
                .Select(p => new { p, p.Member }).FirstOrDefaultAsync(cancellationToken);
            if (row is null) return envelope.NotFound("Person");
            if (row.p.Email is null) return envelope.Invalid("email", "Add their email first.");
            if (!invitations.Enabled) return envelope.Invalid("email", "Sign-in invitations are not set up on this server.");
            var outcome = await invitations.InviteAsync(row.p.Email, NameOf(row.p, row.Member), cancellationToken);
            return envelope.Succeed(outcome switch
            {
                InvitationOutcome.Sent => "sent",
                InvitationOutcome.AlreadyHasPassword => "exists",
                _ => "failed",
            });
        });

    public Task<DSMEnvelope<SavedDto>> SaveGoalAsync(string id, MentorshipGoalDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(MentorshipFacade), async envelope =>
        {
            if (!ProxyIds.IsValid(id, ProxyIds.MentorshipGoal)) return envelope.Invalid("id", "Not a goal id.");
            var scope = await ScopeAsync(cancellationToken);
            var row = await uow.MentorshipGoals.Query(asNoTracking: false).FirstOrDefaultAsync(g => g.Proxy == id, cancellationToken);
            if (row is not null && (!row.IsActive || !scope.SeesGoalsOf(row.PersonId))) return envelope.NotFound("Goal");

            var errors = new ValidationErrorCollector();
            int personId;
            if (row is not null)
            {
                personId = row.PersonId;
                if (!string.IsNullOrEmpty(doc.PersonId) && await uow.MentorshipPeople.Query()
                        .Where(p => p.MentorshipPersonID == personId).Select(p => p.Proxy).FirstAsync(cancellationToken) != doc.PersonId)
                    errors.AddError("personId", "A goal can not move to someone else.");
            }
            else
            {
                var owner = await uow.MentorshipPeople.Query().Where(p => p.Proxy == doc.PersonId && p.IsActive)
                    .Select(p => new { p.MentorshipPersonID, p.Kind }).FirstOrDefaultAsync(cancellationToken);
                if (owner is null) return envelope.Invalid("personId", "That person is not in the program.");
                if (owner.Kind == Manager) return envelope.Invalid("personId", "Goals are for potential missionaries and mentors.");
                personId = owner.MentorshipPersonID;
            }
            if (!scope.EditsGoalsOf(personId))
                return NotAllowed(envelope, "Only their mentor, their manager or the bishopric set this person's goals.");

            var title = errors.Text(doc.Title, "title", 200, required: true);
            var category = errors.OneOf(doc.Category, "category", row?.Category ?? "other", Categories);
            var details = errors.Text(doc.Details?.Replace("\r\n", "\n"), "details", 2000);
            var target = errors.Date(doc.TargetDate, "targetDate");
            var status = errors.OneOf(doc.Status, "status", row?.Status ?? "active", GoalStatuses);
            if (errors.HasErrors()) return envelope.Invalid(errors);

            if (row is null)
            {
                row = new MentorshipGoal { Proxy = id, PartKey = ProxyIds.PartKeyOf(id), PersonId = personId, SetBy = MemberNotesFacade.NormalizeEmail(user.Email) };
                await uow.MentorshipGoals.AddAsync(row, cancellationToken);
            }
            row.Title = title!;
            row.Category = category;
            row.Details = details;
            row.TargetDate = target;
            SetStatus(row, status);
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(row.Proxy, FacadeKit.Ms(row.ModifiedDate)));
        });

    private static void SetStatus(MentorshipGoal row, string status)
    {
        if (status == "done" && row.Status != "done") row.DoneDate = DateTime.Today;
        if (status != "done") row.DoneDate = null;
        row.Status = status;
    }

    public Task<DSMEnvelope<bool>> DeleteGoalAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(MentorshipFacade), async envelope =>
        {
            var scope = await ScopeAsync(cancellationToken);
            var row = await uow.MentorshipGoals.Query(asNoTracking: false).FirstOrDefaultAsync(g => g.Proxy == id && g.IsActive, cancellationToken);
            if (row is null || !scope.SeesGoalsOf(row.PersonId)) return envelope.NotFound("Goal");
            if (!scope.EditsGoalsOf(row.PersonId)) return NotAllowed(envelope, "Only their mentor, their manager or the bishopric remove this person's goals.");
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    public Task<DSMEnvelope<SavedDto>> CheckInAsync(string goalId, MentorshipCheckInDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(MentorshipFacade), async envelope =>
        {
            var scope = await ScopeAsync(cancellationToken);
            var goal = await uow.MentorshipGoals.Query(asNoTracking: false).FirstOrDefaultAsync(g => g.Proxy == goalId && g.IsActive, cancellationToken);
            if (goal is null || !scope.SeesGoalsOf(goal.PersonId)) return envelope.NotFound("Goal");
            // The mission leader reads only.
            if (scope.Role == "leader") return NotAllowed(envelope, "The mission leader's view is read only.");

            var errors = new ValidationErrorCollector();
            if (!ProxyIds.IsValid(doc.Id, ProxyIds.MentorshipCheckIn)) errors.AddError("id", "Not a check-in id.");
            else if (await uow.MentorshipCheckIns.Query().AnyAsync(c => c.Proxy == doc.Id, cancellationToken))
                errors.AddError("id", "That check-in was already saved.");
            var note = errors.Text(doc.Note?.Replace("\r\n", "\n"), "note", 1000);
            var date = errors.Date(doc.Date, "date") ?? DateTime.Today;
            var status = string.IsNullOrEmpty(doc.Status) ? null : errors.OneOf(doc.Status, "status", goal.Status, "active", "done");
            if (note is null && status is null) errors.AddError("note", "Write how it went, or mark the goal done.");
            if (errors.HasErrors()) return envelope.Invalid(errors);

            if (status is not null) SetStatus(goal, status);
            if (note is not null)
            {
                await uow.MentorshipCheckIns.AddAsync(new MentorshipCheckIn
                {
                    Proxy = doc.Id, PartKey = ProxyIds.PartKeyOf(doc.Id), GoalId = goal.MentorshipGoalID, CheckInDate = date, Note = note,
                    AuthorEmail = MemberNotesFacade.NormalizeEmail(user.Email), AuthorName = await MyNameAsync(scope, cancellationToken),
                }, cancellationToken);
            }
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(doc.Id, FacadeKit.Ms(goal.ModifiedDate)));
        });

    /// <summary>True for an absolute https address.</summary>
    public static bool IsHttpsLink(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(u.Host);

    public Task<DSMEnvelope<SavedDto>> SavePostAsync(string id, MentorshipPostDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(MentorshipFacade), async envelope =>
        {
            if (!ProxyIds.IsValid(id, ProxyIds.MentorshipPost)) return envelope.Invalid("id", "Not a post id.");
            var scope = await ScopeAsync(cancellationToken);
            var email = MemberNotesFacade.NormalizeEmail(user.Email);
            var row = await uow.MentorshipPosts.Query(asNoTracking: false).FirstOrDefaultAsync(p => p.Proxy == id, cancellationToken);
            if (row is not null && (!row.IsActive || !scope.SeesGroup(row.GroupMentorId))) return envelope.NotFound("Post");
            if (row is not null && !scope.Manage && row.AuthorEmail != email)
                return NotAllowed(envelope, "Only who shared it can change it.");

            var errors = new ValidationErrorCollector();
            int groupId;
            if (row is not null) groupId = row.GroupMentorId;
            else
            {
                var group = await uow.MentorshipPeople.Query().Where(p => p.Proxy == doc.GroupId && p.IsActive && p.Kind == Mentor)
                    .Select(p => (int?)p.MentorshipPersonID).FirstOrDefaultAsync(cancellationToken);
                if (group is null) return envelope.Invalid("groupId", "Pick a mentor's group.");
                groupId = group.Value;
            }
            if (!scope.PostsTo(groupId)) return NotAllowed(envelope, "You can only share with your own groups.");

            var kind = errors.OneOf(doc.Kind, "kind", row?.Kind ?? "thought", PostKinds);
            var title = errors.Text(doc.Title, "title", 200);
            var body = errors.Text(doc.Body?.Replace("\r\n", "\n"), "body", 4000);
            var scripture = errors.Text(doc.ScriptureRef, "scriptureRef", 100);
            var link = errors.Text(doc.LinkUrl, "linkUrl", 500);
            if (link is not null && !IsHttpsLink(link)) errors.AddError("linkUrl", "The link must start with https://.");
            int? photoId = null;
            if (!string.IsNullOrEmpty(doc.PhotoId))
            {
                photoId = await uow.Photos.Query().Where(p => p.Proxy == doc.PhotoId && p.IsActive)
                    .Select(p => (int?)p.PhotoID).FirstOrDefaultAsync(cancellationToken);
                if (photoId is null) errors.AddError("photoId", "That picture does not exist.");
                // A picture that is somebody's member photo or an event flyer is not a post's to show.
                else if (await uow.Members.Query().AnyAsync(m => m.PhotoId == photoId, cancellationToken)
                         || await uow.CalendarEvents.Query().AnyAsync(e => e.FlyerPhotoId == photoId, cancellationToken)
                         || await uow.MentorshipPosts.Query().AnyAsync(p => p.PhotoId == photoId && p.Proxy != id, cancellationToken))
                    errors.AddError("photoId", "Upload the picture for this post.");
            }
            if (body is null && link is null && photoId is null && scripture is null)
                errors.AddError("body", "Write something, or add a scripture, a link or a picture.");
            if (errors.HasErrors()) return envelope.Invalid(errors);

            if (row is null)
            {
                row = new MentorshipPost
                {
                    Proxy = id, PartKey = ProxyIds.PartKeyOf(id), GroupMentorId = groupId,
                    AuthorEmail = email, AuthorName = await MyNameAsync(scope, cancellationToken),
                };
                await uow.MentorshipPosts.AddAsync(row, cancellationToken);
            }
            row.Kind = kind;
            row.Title = title;
            row.Body = body;
            row.ScriptureRef = scripture;
            row.LinkUrl = link;
            row.PhotoId = photoId;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(row.Proxy, FacadeKit.Ms(row.ModifiedDate)));
        });

    public Task<DSMEnvelope<bool>> DeletePostAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(MentorshipFacade), async envelope =>
        {
            var scope = await ScopeAsync(cancellationToken);
            var row = await uow.MentorshipPosts.Query(asNoTracking: false).FirstOrDefaultAsync(p => p.Proxy == id && p.IsActive, cancellationToken);
            if (row is null || !scope.SeesGroup(row.GroupMentorId)) return envelope.NotFound("Post");
            if (!scope.Manage && row.AuthorEmail != MemberNotesFacade.NormalizeEmail(user.Email))
                return NotAllowed(envelope, "Only who shared it can remove it.");
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    public Task<DSMEnvelope<PhotoDto>> UploadPhotoAsync(byte[] content, string? contentType, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<PhotoDto>(nameof(MentorshipFacade), async envelope =>
        {
            var scope = await ScopeAsync(cancellationToken);
            if (!scope.Manage && scope.PostGroups.Count == 0) return NotAllowed(envelope, "Only mentors, managers and the bishopric share pictures.");
            if (content.Length == 0) return envelope.Invalid("file", "The picture is empty.");
            if (content.Length > PhotosFacade.MaxBytes) return envelope.Invalid("file", "The picture is larger than 5 MB.");
            var sniffed = PhotosFacade.SniffImageType(content);
            if (sniffed is null) return envelope.Invalid("file", "Only JPEG, PNG, WebP or GIF images.");
            if (contentType is not null && !string.Equals(contentType.Split(';')[0].Trim(), sniffed, StringComparison.OrdinalIgnoreCase))
                return envelope.Invalid("file", "The file type does not match its content.");

            var proxy = ProxyIds.New(ProxyIds.Photo);
            await uow.Photos.AddAsync(new Photo
            {
                Proxy = proxy, PartKey = ProxyIds.PartKeyOf(proxy), ContentType = sniffed, SizeBytes = content.Length,
                Sha256 = Convert.ToHexStringLower(SHA256.HashData(content)), Content = content,
            }, cancellationToken);
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new PhotoDto(proxy, "/api/mentorship/photos/" + proxy, content.Length, sniffed));
        });

    public Task<DSMEnvelope<PhotoContent>> GetPhotoAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<PhotoContent>(nameof(MentorshipFacade), async envelope =>
        {
            if (!ProxyIds.IsValid(id, ProxyIds.Photo)) return envelope.NotFound("Photo");
            var scope = await ScopeAsync(cancellationToken);
            if (scope.Role == "none") return envelope.NotFound("Photo");
            var groups = await uow.MentorshipPosts.Query().Where(p => p.IsActive && p.Photo != null && p.Photo.Proxy == id)
                .Select(p => p.GroupMentorId).ToListAsync(cancellationToken);
            if (!groups.Any(scope.SeesGroup)) return envelope.NotFound("Photo");
            var photo = await uow.Photos.Query().Where(p => p.Proxy == id && p.IsActive)
                .Select(p => new PhotoContent(p.Content, p.ContentType, p.Sha256)).FirstOrDefaultAsync(cancellationToken);
            return photo is null ? envelope.NotFound("Photo") : envelope.Succeed(photo);
        });
}
