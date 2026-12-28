using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ysa14.Business.Facades;
using Ysa14.Business.Models;
using Ysa14.Business.Security;
using Ysa14.Business.Services;
using Ysa14.WebApi.Host.Authorization;
using Ysa14.WebApi.Host.Controllers.Base;
using Ysa14.WebApi.Host.Extensions;
using Ysa14.WebApi.Host.Filters;

namespace Ysa14.WebApi.Host.Controllers.YSA;

// Every response is a DSM envelope; the page reads "data". Ids are proxies (YSME:P123:guid, ...). Writes need the
// X-Requested-With: ysa14 header (Filters/RequireAppHeaderFilter.cs).

/// <summary>Who is signed in. Answers people who are not on the access list too (role None), so the page can say so.</summary>
[Authorize(Policy = Policies.Authenticated)]
[Route("api/me")]
public class MeController(IMeFacade facade, ILogger<MeController> logger) : BaseApiController(logger)
{
    /// <summary>The signed-in email and role (SuperAdmin, Admin, Member, or None when not on the access list).</summary>
    [HttpGet]
    public Task<IActionResult> Get(CancellationToken ct) =>
        RespondAsync(nameof(MeController), () => facade.GetAsync(ct));
}

/// <summary>The ward roster.</summary>
[Authorize(Policy = Policies.SignedIn)]
[Route("api/members")]
public class MembersController(IMembersFacade facade, ILogger<MembersController> logger) : BaseApiController(logger)
{
    /// <summary>Admins: everyone. Members: only people who hold a calling, with name, phone, email and photo.</summary>
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(MembersController), () => facade.ListAsync(ct));

    /// <summary>Create or update a member.</summary>
    [Authorize(Policy = Policies.Admin)]
    [HttpPut("{id}")]
    public Task<IActionResult> Save(string id, [FromBody] MemberDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MembersController), () => facade.SaveAsync(id, body, ct));

    /// <summary>Deactivate a member.</summary>
    [Authorize(Policy = Policies.Admin)]
    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id, CancellationToken ct) =>
        RespondAsync(nameof(MembersController), () => facade.DeleteAsync(id, ct));

    /// <summary>The member's current address is right (the bishopric and the secretaries): body { how: staff | cita-same }.</summary>
    [Authorize(Policy = Policies.Admin)]
    [HttpPost("{id}/address-confirmed")]
    public Task<IActionResult> ConfirmAddress(string id, [FromBody] AddressConfirmDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MembersController), () => facade.ConfirmAddressAsync(id, body, ct));

    /// <summary>The member's current address is now in LCR too ("Ya actualizado en LCR"; the bishopric and the secretaries).</summary>
    [Authorize(Policy = Policies.Admin)]
    [HttpPost("{id}/lcr-updated")]
    public Task<IActionResult> MarkLcrUpdated(string id, CancellationToken ct) =>
        RespondAsync(nameof(MembersController), () => facade.MarkLcrUpdatedAsync(id, ct));
}

/// <summary>
/// The signed-in person's own privacy: keep their phone, email or address from other members (only the bishopric and
/// the secretaries see it then). Matched by the verified sign-in email on their member record.
/// </summary>
[Authorize(Policy = Policies.SignedIn)]
[Route("api/my-privacy")]
public class MyPrivacyController(IMembersFacade facade, ILogger<MyPrivacyController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> Get(CancellationToken ct) =>
        RespondAsync(nameof(MyPrivacyController), () => facade.GetMyPrivacyAsync(ct));

    [HttpPut]
    public Task<IActionResult> Save([FromBody] MyPrivacyDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MyPrivacyController), () => facade.SaveMyPrivacyAsync(body, ct));
}

/// <summary>The callings board, and (for Members and Leaders) the current callings of the ward directory. Changes: SuperAdmin and Admin only.</summary>
[Authorize(Policy = Policies.SignedIn)]
[Route("api/callings")]
public class CallingsController(ICallingsFacade facade, ILogger<CallingsController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(CallingsController), () => facade.ListAsync(ct));

    [Authorize(Policy = Policies.CallingsAdmin)]
    [HttpPut("{id}")]
    public Task<IActionResult> Save(string id, [FromBody] CallingDoc body, CancellationToken ct) =>
        RespondAsync(nameof(CallingsController), () => facade.SaveAsync(id, body, ct));

    [Authorize(Policy = Policies.CallingsAdmin)]
    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id, CancellationToken ct) =>
        RespondAsync(nameof(CallingsController), () => facade.DeleteAsync(id, ct));

    /// <summary>What happened to the card and who did it, oldest first.</summary>
    [Authorize(Policy = Policies.CallingsAdmin)]
    [HttpGet("{id}/history")]
    public Task<IActionResult> History(string id, CancellationToken ct) =>
        RespondAsync(nameof(CallingsController), () => facade.HistoryAsync(id, ct));
}

/// <summary>
/// The calling catalog, one tree: groups at any depth (top-level ones are the organizations) and callings as leaves.
/// Everyone signed in reads the active nodes (no personal data); admins also see inactive ones and are the only ones
/// who can add, rename, move, reorder or deactivate.
/// </summary>
[Authorize(Policy = Policies.SignedIn)]
[Route("api/catalog")]
public class CatalogController(ICatalogFacade facade, ILogger<CatalogController> logger) : BaseApiController(logger)
{
    /// <summary>Every node, flat; Parent is the code of the group it sits in.</summary>
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(CatalogController), () => facade.ListAsync(ct));

    /// <summary>Create or change a node by code (the whole node: parent, type, names, sort, seats, active).</summary>
    [Authorize(Policy = Policies.CallingsAdmin)]
    [HttpPut("{code}")]
    public Task<IActionResult> Save(string code, [FromBody] CatalogNodeDoc body, CancellationToken ct) =>
        RespondAsync(nameof(CatalogController), () => facade.SaveAsync(code, body, ct));
}

/// <summary>
/// The sync history: what each sync with LCR (callings from the Sincronizar con LCR screen, members from the import
/// scripts) added, changed, released or deactivated. It names members, so SuperAdmin and Admin only.
/// </summary>
[Authorize(Policy = Policies.CallingsAdmin)]
[Route("api/sync-runs")]
public class SyncRunsController(ISyncHistoryFacade facade, ILogger<SyncRunsController> logger) : BaseApiController(logger)
{
    /// <summary>The latest 50 syncs, newest first, with how many changes of each kind.</summary>
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(SyncRunsController), () => facade.ListAsync(ct));

    /// <summary>One sync with every change it made.</summary>
    [HttpGet("{id}")]
    public Task<IActionResult> Get(string id, CancellationToken ct) =>
        RespondAsync(nameof(SyncRunsController), () => facade.GetAsync(id, ct));

    /// <summary>Records a sync the page just applied (written once, never changed).</summary>
    [HttpPut("{id}")]
    public Task<IActionResult> Save(string id, [FromBody] SyncRunDoc body, CancellationToken ct) =>
        RespondAsync(nameof(SyncRunsController), () => facade.SaveAsync(id, body, ct));
}

/// <summary>The future missionaries board (admins only).</summary>
[Authorize(Policy = Policies.Admin)]
[Route("api/missionaries")]
public class MissionariesController(IMissionariesFacade facade, ILogger<MissionariesController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(MissionariesController), () => facade.ListAsync(ct));

    [HttpPut("{id}")]
    public Task<IActionResult> Save(string id, [FromBody] MissionaryDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MissionariesController), () => facade.SaveAsync(id, body, ct));

    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id, CancellationToken ct) =>
        RespondAsync(nameof(MissionariesController), () => facade.DeleteAsync(id, ct));
}

/// <summary>The new converts board (admins only).</summary>
[Authorize(Policy = Policies.Admin)]
[Route("api/converts")]
public class ConvertsController(IConvertsFacade facade, ILogger<ConvertsController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(ConvertsController), () => facade.ListAsync(ct));

    [HttpPut("{id}")]
    public Task<IActionResult> Save(string id, [FromBody] ConvertDoc body, CancellationToken ct) =>
        RespondAsync(nameof(ConvertsController), () => facade.SaveAsync(id, body, ct));

    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id, CancellationToken ct) =>
        RespondAsync(nameof(ConvertsController), () => facade.DeleteAsync(id, ct));
}

/// <summary>Meeting agendas (admins only).</summary>
[Authorize(Policy = Policies.Admin)]
[Route("api/agendas")]
public class AgendasController(IAgendasFacade facade, ILogger<AgendasController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(AgendasController), () => facade.ListAsync(ct));

    [HttpPut("{id}")]
    public Task<IActionResult> Save(string id, [FromBody] AgendaDoc body, CancellationToken ct) =>
        RespondAsync(nameof(AgendasController), () => facade.SaveAsync(id, body, ct));

    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id, CancellationToken ct) =>
        RespondAsync(nameof(AgendasController), () => facade.DeleteAsync(id, ct));
}

/// <summary>Member photos.</summary>
[Authorize(Policy = Policies.SignedIn)]
[Route("api/photos")]
public class PhotosController(IPhotosFacade facade, ILogger<PhotosController> logger) : BaseApiController(logger)
{
    /// <summary>Upload a photo: the raw image bytes as the body, with its image Content-Type.</summary>
    [Authorize(Policy = Policies.Admin)]
    [HttpPost]
    [RequestSizeLimit(PhotosFacade.MaxBytes + 1024)]
    public async Task<IActionResult> Upload(CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        return await RespondAsync(nameof(PhotosController), () => facade.UploadAsync(bytes, Request.ContentType, ct));
    }

    /// <summary>The image itself (not an envelope). Members only get photos shown in the directory.</summary>
    [HttpGet("{id}")]
    [Produces("image/jpeg", "image/png", "image/webp", "image/gif")]
    public async Task<IActionResult> Get(string id, CancellationToken ct)
    {
        var result = await facade.GetAsync(id, ct);
        if (!result.IsSuccessful() || result.Value is null) return NotFound();
        Response.Headers.CacheControl = "private, max-age=86400";
        Response.Headers.ETag = "\"" + result.Value.Sha256 + "\"";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(result.Value.Content, result.Value.ContentType);
    }

    [Authorize(Policy = Policies.Admin)]
    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id, CancellationToken ct) =>
        RespondAsync(nameof(PhotosController), () => facade.DeleteAsync(id, ct));
}

/// <summary>The sacrament meeting talk tracker (admins only).</summary>
[Authorize(Policy = Policies.Admin)]
[Route("api/talks")]
public class TalksController(ITalksFacade facade, ILogger<TalksController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(TalksController), () => facade.ListAsync(ct));

    /// <summary>
    /// Members ranked for the next talk (<paramref name="kind"/>=talk, the default) or prayer (kind=prayer): never
    /// spoken (or prayed) first, then the oldest last one. <paramref name="within"/> leaves out people who gave one
    /// in that many months.
    /// </summary>
    [HttpGet("suggestions")]
    public Task<IActionResult> Suggestions([FromQuery] int? within, [FromQuery] int? limit, [FromQuery] string? kind, CancellationToken ct) =>
        RespondAsync(nameof(TalksController), () => facade.SuggestionsAsync(within, limit, ct, kind));

    [HttpPut("{id}")]
    public Task<IActionResult> Save(string id, [FromBody] TalkDoc body, CancellationToken ct) =>
        RespondAsync(nameof(TalksController), () => facade.SaveAsync(id, body, ct));

    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id, CancellationToken ct) =>
        RespondAsync(nameof(TalksController), () => facade.DeleteAsync(id, ct));
}

/// <summary>
/// Talk topics for the talk tracker (admins only): a title and a description, plain text with links. A talk points to
/// its topic with topicId.
/// </summary>
[Authorize(Policy = Policies.Admin)]
[Route("api/topics")]
public class TalkTopicsController(ITalkTopicsFacade facade, ILogger<TalkTopicsController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(TalkTopicsController), () => facade.ListAsync(ct));

    [HttpPut("{id}")]
    public Task<IActionResult> Save(string id, [FromBody] TalkTopicDoc body, CancellationToken ct) =>
        RespondAsync(nameof(TalkTopicsController), () => facade.SaveAsync(id, body, ct));

    /// <summary>Deactivate a topic. Talks that had it keep its title.</summary>
    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id, CancellationToken ct) =>
        RespondAsync(nameof(TalkTopicsController), () => facade.DeleteAsync(id, ct));
}

/// <summary>
/// The sacrament meeting program, one per Sunday (Leaders, Admins and SuperAdmins). Only a SuperAdmin approves, and an
/// approved program only changes through a SuperAdmin.
/// </summary>
[Authorize(Policy = Policies.Programs)]
[Route("api/programs")]
public class ProgramsController(IProgramsFacade facade, ILogger<ProgramsController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(ProgramsController), () => facade.ListAsync(ct));

    /// <summary>Create or update the program by id. Refused when another program already has that Sunday.</summary>
    [HttpPut("{id}")]
    public Task<IActionResult> Save(string id, [FromBody] ProgramDoc body, CancellationToken ct) =>
        RespondAsync(nameof(ProgramsController), () => facade.SaveAsync(id, body, ct));

    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id, CancellationToken ct) =>
        RespondAsync(nameof(ProgramsController), () => facade.DeleteAsync(id, ct));
}

/// <summary>
/// The bishop's appointments (SuperAdmin and Admin: the bishopric, clerks and secretaries). Who comes, when, for how
/// long and why. Not for Leaders or Members.
/// </summary>
[Authorize(Policy = Policies.Appointments)]
[Route("api/appointments")]
public class AppointmentsController(IAppointmentsFacade facade, ILogger<AppointmentsController> logger) : BaseApiController(logger)
{
    /// <summary>Active appointments from a year ago on, by date and time.</summary>
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(AppointmentsController), () => facade.ListAsync(ct));

    [HttpPut("{id}")]
    public Task<IActionResult> Save(string id, [FromBody] AppointmentDoc body, CancellationToken ct) =>
        RespondAsync(nameof(AppointmentsController), () => facade.SaveAsync(id, body, ct));

    /// <summary>Send the appointment's reminder now from the ward's WhatsApp number (the bishop may add the goals).</summary>
    [HttpPost("{id}/whatsapp")]
    public Task<IActionResult> SendWhatsApp(string id, [FromBody] AppointmentWhatsAppDoc? body, CancellationToken ct) =>
        RespondAsync(nameof(AppointmentsController), () => facade.SendWhatsAppAsync(id, body ?? new AppointmentWhatsAppDoc(), ct));

    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id, CancellationToken ct) =>
        RespondAsync(nameof(AppointmentsController), () => facade.DeleteAsync(id, ct));
}

/// <summary>Reasons for an appointment (temple recommend interview, counseling, ...), kept like the calling catalog.</summary>
[Authorize(Policy = Policies.Appointments)]
[Route("api/appointment-reasons")]
public class AppointmentReasonsController(IAppointmentsFacade facade, ILogger<AppointmentReasonsController> logger) : BaseApiController(logger)
{
    /// <summary>Every reason, inactive ones too (old appointments keep their label).</summary>
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(AppointmentReasonsController), () => facade.ReasonsAsync(ct));

    /// <summary>Create or change a reason by code. Nothing is deleted: send active=false.</summary>
    [HttpPut("{code}")]
    public Task<IActionResult> Save(string code, [FromBody] AppointmentReasonDoc body, CancellationToken ct) =>
        RespondAsync(nameof(AppointmentReasonsController), () => facade.SaveReasonAsync(code, body, ct));
}

/// <summary>The counselors who receive appointments (set in Accesos). The bishop is not listed: he is the default.</summary>
[Authorize(Policy = Policies.Appointments)]
[Route("api/appointment-hosts")]
public class AppointmentHostsController(IAppointmentsFacade facade, ILogger<AppointmentHostsController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(AppointmentHostsController), () => facade.HostsAsync(ct));
}

/// <summary>The bishop's hours for appointments: the weekly ones, and changes on single dates.</summary>
[Authorize(Policy = Policies.Appointments)]
[Route("api/appointment-schedule")]
public class AppointmentScheduleController(IAppointmentsFacade facade, ILogger<AppointmentScheduleController> logger) : BaseApiController(logger)
{
    /// <summary>The weekly hours and the day changes from 60 days ago on.</summary>
    [HttpGet]
    public Task<IActionResult> Get(CancellationToken ct) =>
        RespondAsync(nameof(AppointmentScheduleController), () => facade.ScheduleAsync(ct));

    /// <summary>The usual hours on a weekday (0 = Sunday ... 6 = Saturday), or active=false for none.</summary>
    [HttpPut("weekly/{weekday:int}")]
    public Task<IActionResult> SaveWeekly(int weekday, [FromBody] WeeklyHoursDoc body, CancellationToken ct) =>
        RespondAsync(nameof(AppointmentScheduleController), () => facade.SaveWeeklyAsync(weekday, body, ct));

    /// <summary>Other hours on one date (yyyy-MM-dd), an extra day, or closed.</summary>
    [HttpPut("days/{date}")]
    public Task<IActionResult> SaveDay(string date, [FromBody] AppointmentDayDoc body, CancellationToken ct) =>
        RespondAsync(nameof(AppointmentScheduleController), () => facade.SaveDayAsync(date, body, ct));

    /// <summary>Back to the weekly hours on that date.</summary>
    [HttpDelete("days/{date}")]
    public Task<IActionResult> DeleteDay(string date, CancellationToken ct) =>
        RespondAsync(nameof(AppointmentScheduleController), () => facade.DeleteDayAsync(date, ct));
}

/// <summary>
/// The bishop's private notes (YSA.MemberNotes): personal information per member, dated notes and notes from
/// appointments. SuperAdmins with YSA.AppUsers.CanReadNotes only; the facade refuses every other SuperAdmin.
/// </summary>
[Authorize(Policy = Policies.SuperAdmin)]
[Route("api/notes")]
public class MemberNotesController(IMemberNotesFacade facade, ILogger<MemberNotesController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(MemberNotesController), () => facade.ListAsync(ct));

    [HttpPut("{id}")]
    public Task<IActionResult> Save(string id, [FromBody] MemberNoteDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MemberNotesController), () => facade.SaveAsync(id, body, ct));

    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id, CancellationToken ct) =>
        RespondAsync(nameof(MemberNotesController), () => facade.DeleteAsync(id, ct));
}

/// <summary>
/// A member's own goals, which the bishop keeps in their appointments (YSA.MemberNotes, Kind goals). Anyone signed in
/// and on the list asks; each person gets only the goals the bishop shares with their own verified email.
/// </summary>
[Authorize(Policy = Policies.SignedIn)]
[Route("api/my-goals")]
public class MyGoalsController(IMemberNotesFacade facade, ILogger<MyGoalsController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> Get(CancellationToken ct) =>
        RespondAsync(nameof(MyGoalsController), () => facade.MineAsync(ct));
}

/// <summary>
/// Every member's goals, read only, for the bishopric: the bishop and his counselors (every SuperAdmin). The bishop
/// keeps them in Citas (YSA.MemberNotes, Kind goals); nothing else from the bishop's notes is here.
/// </summary>
[Authorize(Policy = Policies.SuperAdmin)]
[Route("api/member-goals")]
public class MemberGoalsController(IMemberNotesFacade facade, ILogger<MemberGoalsController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(MemberGoalsController), () => facade.GoalsAsync(ct));
}

/// <summary>
/// Each member's follow up (YSA.MemberNotes, Kind followup): what the bishopric still has to do with them, so the
/// counselors can take the follow-up appointments. The bishop and the counselors (every SuperAdmin) read and change it.
/// </summary>
[Authorize(Policy = Policies.SuperAdmin)]
[Route("api/member-followups")]
public class MemberFollowUpsController(IMemberNotesFacade facade, ILogger<MemberFollowUpsController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(MemberFollowUpsController), () => facade.FollowUpsAsync(ct));

    /// <summary>{memberId}: the member's proxy. Body {body}.</summary>
    [HttpPut("{memberId}")]
    public Task<IActionResult> Save(string memberId, [FromBody] MemberFollowUpDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MemberFollowUpsController), () => facade.SaveFollowUpAsync(memberId, body, ct));
}

/// <summary>
/// The ward calendar. Everyone signed in reads it (Members only the approved events); Leaders, Admins and SuperAdmins
/// propose and edit events; only a SuperAdmin approves or declines them (one by one, or a whole series).
/// </summary>
[Authorize(Policy = Policies.SignedIn)]
[Route("api/calendar")]
public class CalendarController(ICalendarFacade facade, ILogger<CalendarController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(CalendarController), () => facade.ListAsync(ct));

    /// <summary>Create or update one occurrence. A new event with "repeat" becomes a series, one row per date.</summary>
    [Authorize(Policy = Policies.Admin)]
    [HttpPut("{id}")]
    public Task<IActionResult> Save(string id, [FromBody] CalendarEventDoc body, CancellationToken ct) =>
        RespondAsync(nameof(CalendarController), () => facade.SaveAsync(id, body, ct));

    [Authorize(Policy = Policies.Admin)]
    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id, CancellationToken ct) =>
        RespondAsync(nameof(CalendarController), () => facade.DeleteAsync(id, ct));

    /// <summary>Approve or decline the occurrences of a series that are still proposed (SuperAdmin).</summary>
    [Authorize(Policy = Policies.SuperAdmin)]
    [HttpPost("series/{series}/decision")]
    public Task<IActionResult> DecideSeries(string series, [FromBody] CalendarDecisionDoc body, CancellationToken ct) =>
        RespondAsync(nameof(CalendarController), () => facade.DecideSeriesAsync(series, body, ct));

    /// <summary>Delete a series' occurrences on or after <paramref name="from"/> (all of them when it is empty).</summary>
    [Authorize(Policy = Policies.Admin)]
    [HttpDelete("series/{series}")]
    public Task<IActionResult> DeleteSeries(string series, [FromQuery] string? from, CancellationToken ct) =>
        RespondAsync(nameof(CalendarController), () => facade.DeleteSeriesAsync(series, from, ct));
}

/// <summary>
/// Bishopric messages to the ward (Mensajes tab). Everyone signed in reads the published ones; only the bishopric
/// (SuperAdmin) sees drafts, writes, publishes, records how it sent them and deletes them. Nothing is sent from here.
/// </summary>
[Authorize(Policy = Policies.SignedIn)]
[Route("api/bishopric-messages")]
public class BishopricMessagesController(IBishopricMessagesFacade facade, ILogger<BishopricMessagesController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(BishopricMessagesController), () => facade.ListAsync(ct));

    /// <summary>The active members' emails and phones, to send a message by email (BCC) or text message.</summary>
    [Authorize(Policy = Policies.SuperAdmin)]
    [HttpGet("recipients")]
    public Task<IActionResult> Recipients(CancellationToken ct) =>
        RespondAsync(nameof(BishopricMessagesController), () => facade.RecipientsAsync(ct));

    [Authorize(Policy = Policies.SuperAdmin)]
    [HttpPut("{id}")]
    public Task<IActionResult> Save(string id, [FromBody] BishopricMessageDoc body, CancellationToken ct) =>
        RespondAsync(nameof(BishopricMessagesController), () => facade.SaveAsync(id, body, ct));

    [Authorize(Policy = Policies.SuperAdmin)]
    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id, CancellationToken ct) =>
        RespondAsync(nameof(BishopricMessagesController), () => facade.DeleteAsync(id, ct));

    /// <summary>The bishopric sent it from their own WhatsApp, Messages or mail app. Publishes a draft.</summary>
    [Authorize(Policy = Policies.SuperAdmin)]
    [HttpPost("{id}/sent")]
    public Task<IActionResult> Sent(string id, [FromBody] BishopricMessageSentDoc body, CancellationToken ct) =>
        RespondAsync(nameof(BishopricMessagesController), () => facade.MarkSentAsync(id, body ?? new(), ct));

    /// <summary>A new public link for the message; the old one stops working.</summary>
    [Authorize(Policy = Policies.SuperAdmin)]
    [HttpPost("{id}/new-link")]
    public Task<IActionResult> NewLink(string id, CancellationToken ct) =>
        RespondAsync(nameof(BishopricMessagesController), () => facade.NewLinkAsync(id, ct));
}

/// <summary>
/// The Missionary Mentorship Program (PMM): the PMM app (/pmm) and the Mentoría tab. Anyone signed in may call it,
/// including people who are not on the access list (external managers from Llamados a Servir and potential missionaries
/// who are not on it): the facade gives each person only their part of the program, and only the bishopric enrolls.
/// </summary>
[Authorize(Policy = Policies.Authenticated)]
[Route("api/mentorship")]
public class MentorshipController(IMentorshipFacade facade, ILogger<MentorshipController> logger) : BaseApiController(logger)
{
    /// <summary>Who is asking and everything they may see: people, goals with check-ins, and their groups' posts.</summary>
    [HttpGet]
    public Task<IActionResult> Get(CancellationToken ct) =>
        RespondAsync(nameof(MentorshipController), () => facade.GetAsync(ct));

    /// <summary>Enroll or change a person (bishopric).</summary>
    [HttpPut("people/{id}")]
    public Task<IActionResult> SavePerson(string id, [FromBody] MentorshipPersonDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MentorshipController), () => facade.SavePersonAsync(id, body, ct));

    /// <summary>Take a person out of the program (bishopric).</summary>
    [HttpDelete("people/{id}")]
    public Task<IActionResult> RemovePerson(string id, CancellationToken ct) =>
        RespondAsync(nameof(MentorshipController), () => facade.RemovePersonAsync(id, ct));

    /// <summary>Send the sign-in invitation to the person's email (bishopric).</summary>
    [HttpPost("people/{id}/invite")]
    public Task<IActionResult> InvitePerson(string id, CancellationToken ct) =>
        RespondAsync(nameof(MentorshipController), () => facade.InvitePersonAsync(id, ct));

    /// <summary>Send the person's weekly WhatsApp reminder now, to check it reaches them (bishopric).</summary>
    [HttpPost("people/{id}/remind")]
    public Task<IActionResult> RemindPerson(string id, CancellationToken ct) =>
        RespondAsync(nameof(MentorshipController), () => facade.RemindNowAsync(id, ct));

    /// <summary>Turn one's own weekly WhatsApp reminder on or off, optionally with the number to use.</summary>
    [HttpPut("me/reminders")]
    public Task<IActionResult> SetMyReminders([FromBody] MentorshipMyRemindersDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MentorshipController), () => facade.SetMyRemindersAsync(body, ct));

    /// <summary>A potential missionary's individual ministering plan (their mentor, their manager, the bishopric; the mission leader reads it).</summary>
    [HttpGet("plans/{personId}")]
    public Task<IActionResult> GetPlan(string personId, CancellationToken ct) =>
        RespondAsync(nameof(MentorshipController), () => facade.GetPlanAsync(personId, ct));

    [HttpPut("plans/{personId}")]
    public Task<IActionResult> SavePlan(string personId, [FromBody] MentorshipPlanDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MentorshipController), () => facade.SavePlanAsync(personId, body, ct));

    [HttpPut("goals/{id}")]
    public Task<IActionResult> SaveGoal(string id, [FromBody] MentorshipGoalDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MentorshipController), () => facade.SaveGoalAsync(id, body, ct));

    [HttpDelete("goals/{id}")]
    public Task<IActionResult> DeleteGoal(string id, CancellationToken ct) =>
        RespondAsync(nameof(MentorshipController), () => facade.DeleteGoalAsync(id, ct));

    /// <summary>A check-in on a goal (how it went), optionally marking it done.</summary>
    [HttpPost("goals/{id}/checkins")]
    public Task<IActionResult> CheckIn(string id, [FromBody] MentorshipCheckInDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MentorshipController), () => facade.CheckInAsync(id, body, ct));

    [HttpPut("posts/{id}")]
    public Task<IActionResult> SavePost(string id, [FromBody] MentorshipPostDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MentorshipController), () => facade.SavePostAsync(id, body, ct));

    [HttpDelete("posts/{id}")]
    public Task<IActionResult> DeletePost(string id, CancellationToken ct) =>
        RespondAsync(nameof(MentorshipController), () => facade.DeletePostAsync(id, ct));

    /// <summary>Upload a picture for a post: the raw image bytes as the body, with its image Content-Type.</summary>
    [HttpPost("photos")]
    [RequestSizeLimit(PhotosFacade.MaxBytes + 1024)]
    public async Task<IActionResult> UploadPhoto(CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        return await RespondAsync(nameof(MentorshipController), () => facade.UploadPhotoAsync(bytes, Request.ContentType, ct));
    }

    /// <summary>A post's picture (not an envelope), for whoever sees the post.</summary>
    [HttpGet("photos/{id}")]
    [Produces("image/jpeg", "image/png", "image/webp", "image/gif")]
    public async Task<IActionResult> GetPhoto(string id, CancellationToken ct)
    {
        var result = await facade.GetPhotoAsync(id, ct);
        if (!result.IsSuccessful() || result.Value is null) return NotFound();
        Response.Headers.CacheControl = "private, max-age=86400";
        Response.Headers.ETag = "\"" + result.Value.Sha256 + "\"";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(result.Value.Content, result.Value.ContentType);
    }
}

/// <summary>
/// Mission papers in the mentorship program: each future missionary's paperwork, the doctors and dentists they pick
/// from (the bishopric approves each one), their reviews, and the exam forms. Like /api/mentorship, anyone signed in
/// may call it (approved doctors and dentists included, who are not on the access list): the facade gives each person
/// only their part. Completed forms only open for the bishopric, the clerks, the future missionary and the provider
/// who uploaded them.
/// </summary>
[Authorize(Policy = Policies.Authenticated)]
[Route("api/mission-papers")]
public class MissionPapersController(IMissionPapersFacade facade, ILogger<MissionPapersController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> Get(CancellationToken ct) =>
        RespondAsync(nameof(MissionPapersController), () => facade.GetAsync(ct));

    /// <summary>A future missionary's steps and their doctor and dentist.</summary>
    [HttpPut("people/{personId}")]
    public Task<IActionResult> SavePaper(string personId, [FromBody] MissionPaperSaveDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MissionPapersController), () => facade.SavePaperAsync(personId, body ?? new(), ct));

    /// <summary>Upload a completed form to a future missionary's profile: the raw PDF, JPEG or PNG as the body.</summary>
    [HttpPost("people/{personId}/forms")]
    [RequestSizeLimit(MissionPapersFacade.MaxFormBytes + 1024)]
    public async Task<IActionResult> UploadForm(string personId, [FromQuery] string? kind, [FromQuery] string? name, CancellationToken ct)
    {
        var bytes = await ReadBodyAsync(ct);
        return await RespondAsync(nameof(MissionPapersController), () => facade.UploadFormAsync(personId, kind, name, bytes, Request.ContentType, ct));
    }

    /// <summary>Upload a blank form for any doctor or dentist to download (the bishopric and the clerks).</summary>
    [HttpPost("blank-forms")]
    [RequestSizeLimit(MissionPapersFacade.MaxFormBytes + 1024)]
    public async Task<IActionResult> UploadBlank([FromQuery] string? kind, [FromQuery] string? name, CancellationToken ct)
    {
        var bytes = await ReadBodyAsync(ct);
        return await RespondAsync(nameof(MissionPapersController), () => facade.UploadFormAsync(null, kind, name, bytes, Request.ContentType, ct));
    }

    /// <summary>A form's file (not an envelope). A clerk's or the bishopric's first download marks it retrieved.</summary>
    [HttpGet("forms/{id}")]
    [Produces("application/pdf", "image/jpeg", "image/png")]
    public async Task<IActionResult> OpenForm(string id, CancellationToken ct)
    {
        var result = await facade.OpenFormAsync(id, ct);
        if (!result.IsSuccessful() || result.Value is null) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    [HttpDelete("forms/{id}")]
    public Task<IActionResult> DeleteForm(string id, CancellationToken ct) =>
        RespondAsync(nameof(MissionPapersController), () => facade.DeleteFormAsync(id, ct));

    /// <summary>Add or change a provider (the bishopric and the clerks), or one's own profile and practices (the provider).</summary>
    [HttpPut("providers/{id}")]
    public Task<IActionResult> SaveProvider(string id, [FromBody] MedicalProviderDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MissionPapersController), () => facade.SaveProviderAsync(id, body ?? new(), ct));

    /// <summary>Approve (and invite) or decline a provider (the bishopric).</summary>
    [HttpPost("providers/{id}/decision")]
    public Task<IActionResult> Decide(string id, [FromBody] ProviderDecisionDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MissionPapersController), () => facade.DecideProviderAsync(id, body ?? new(), ct));

    [HttpPost("providers/{id}/invite")]
    public Task<IActionResult> Invite(string id, CancellationToken ct) =>
        RespondAsync(nameof(MissionPapersController), () => facade.InviteProviderAsync(id, ct));

    [HttpDelete("providers/{id}")]
    public Task<IActionResult> RemoveProvider(string id, CancellationToken ct) =>
        RespondAsync(nameof(MissionPapersController), () => facade.RemoveProviderAsync(id, ct));

    /// <summary>A future missionary's own review of a provider they picked.</summary>
    [HttpPut("providers/{id}/review")]
    public Task<IActionResult> SaveReview(string id, [FromBody] ProviderReviewSaveDoc body, CancellationToken ct) =>
        RespondAsync(nameof(MissionPapersController), () => facade.SaveReviewAsync(id, body ?? new(), ct));

    [HttpDelete("providers/{id}/review")]
    public Task<IActionResult> DeleteReview(string id, CancellationToken ct) =>
        RespondAsync(nameof(MissionPapersController), () => facade.DeleteReviewAsync(id, ct));

    /// <summary>Hide a review from the list, or show it again (the bishopric).</summary>
    [HttpPost("reviews/{id}/hide")]
    public Task<IActionResult> HideReview(string id, [FromQuery] bool hidden, CancellationToken ct) =>
        RespondAsync(nameof(MissionPapersController), () => facade.HideReviewAsync(id, hidden, ct));

    private async Task<byte[]> ReadBodyAsync(CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }
}

/// <summary>Who may use the app and with which role (YSA.AppUsers). SuperAdmins (the bishopric) only.</summary>
[Authorize(Policy = Policies.SuperAdmin)]
[Route("api/app-users")]
public class AppUsersController(IAppUsersFacade facade, ILogger<AppUsersController> logger) : BaseApiController(logger)
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        RespondAsync(nameof(AppUsersController), () => facade.ListAsync(ct));

    /// <summary>Add a person or change their name, role (SuperAdmin, Admin, Member) or active flag, by email.</summary>
    [HttpPut]
    public Task<IActionResult> Save([FromBody] AppUserDoc body, CancellationToken ct) =>
        RespondAsync(nameof(AppUsersController), () => facade.SaveAsync(body, ct));

    /// <summary>Remove a person's access (deactivate): within a minute they lose it (or, while Access:RequireListed is off, become a Member).</summary>
    [HttpDelete("{email}")]
    public Task<IActionResult> Delete(string email, CancellationToken ct) =>
        RespondAsync(nameof(AppUsersController), () => facade.DeactivateAsync(email, ct));

    /// <summary>Send (again) the NOAH sign-in invitation to an active person: sent, exists or failed.</summary>
    [HttpPost("{email}/invite")]
    public Task<IActionResult> Invite(string email, CancellationToken ct) =>
        RespondAsync(nameof(AppUsersController), () => facade.InviteAsync(email, ct));

    /// <summary>Send the NOAH sign-in invitation to every active person on the list.</summary>
    [HttpPost("invite-all")]
    public Task<IActionResult> InviteAll(CancellationToken ct) =>
        RespondAsync(nameof(AppUsersController), () => facade.InviteAllAsync(ct));
}

/// <summary>
/// The public request page (/cita): no sign-in. Only the Worker reaches it (X-Ysa14-Public-Key), with a rate limit per
/// visitor. It shows the bishop's free times, never who comes or why, and each person only their own appointment.
/// </summary>
[AllowAnonymous]
[Route("api/public/citas")]
[TypeFilter(typeof(RequirePublicKeyFilter))]
[EnableRateLimiting(RateLimits.Public)]
public class PublicCitasController(IPublicBookingFacade facade, ILogger<PublicCitasController> logger) : BaseApiController(logger)
{
    /// <summary>The reasons members may pick and the free times in the next weeks (from a date, optional).</summary>
    [HttpGet("slots")]
    public Task<IActionResult> Slots([FromQuery] string? from, CancellationToken ct) =>
        RespondAsync(nameof(PublicCitasController), () => facade.SlotsAsync(from, ct));

    /// <summary>Ask for an appointment. Answers the private status link's token.</summary>
    [HttpPost]
    [EnableRateLimiting(RateLimits.PublicRequest)]
    public Task<IActionResult> Ask([FromBody] PublicRequestDoc body, CancellationToken ct) =>
        RespondAsync(nameof(PublicCitasController), () => facade.RequestAsync(body, ct));

    [HttpGet("{token}")]
    public Task<IActionResult> Status(string token, CancellationToken ct) =>
        RespondAsync(nameof(PublicCitasController), () => facade.StatusAsync(token, ct));

    [HttpPost("{token}/accept")]
    public Task<IActionResult> Accept(string token, CancellationToken ct) =>
        RespondAsync(nameof(PublicCitasController), () => facade.AcceptAsync(token, ct));

    [HttpPost("{token}/cancel")]
    public Task<IActionResult> Cancel(string token, CancellationToken ct) =>
        RespondAsync(nameof(PublicCitasController), () => facade.CancelAsync(token, ct));

    /// <summary>The person says what the appointment is for: a reason members may pick, and their own words with "other".</summary>
    [HttpPost("{token}/reason")]
    public Task<IActionResult> Reason(string token, [FromBody] PublicReasonAnswerDoc body, CancellationToken ct) =>
        RespondAsync(nameof(PublicCitasController), () => facade.SetReasonAsync(token, body ?? new(), ct));
}

/// <summary>
/// The doctors' and dentists' sign-up page (/proveedor): no sign-in. Only the Worker reaches it (X-Ysa14-Public-Key),
/// with the same rate limits as /cita. A sign-up waits for the bishopric's approval; nothing is shown back.
/// </summary>
[AllowAnonymous]
[Route("api/public/proveedores")]
[TypeFilter(typeof(RequirePublicKeyFilter))]
[EnableRateLimiting(RateLimits.Public)]
public class PublicProveedoresController(IMissionPapersFacade facade, ILogger<PublicProveedoresController> logger) : BaseApiController(logger)
{
    [HttpPost]
    [EnableRateLimiting(RateLimits.PublicRequest)]
    public Task<IActionResult> SignUp([FromBody] MedicalProviderDoc body, CancellationToken ct) =>
        RespondAsync(nameof(PublicProveedoresController), () => facade.SignUpAsync(body ?? new(), ct));
}

/// <summary>
/// A published bishopric message by its link (/mensaje/{key}), with no sign-in: what WhatsApp and text messages show as
/// the preview card, and what a member reads after tapping it. Only the Worker reaches it (X-Ysa14-Public-Key).
/// </summary>
[AllowAnonymous]
[Route("api/public/mensajes")]
[TypeFilter(typeof(RequirePublicKeyFilter))]
[EnableRateLimiting(RateLimits.Public)]
public class PublicMensajesController(IBishopricMessagesFacade facade, ILogger<PublicMensajesController> logger) : BaseApiController(logger)
{
    [HttpGet("{key}")]
    public Task<IActionResult> Get(string key, CancellationToken ct) =>
        RespondAsync(nameof(PublicMensajesController), () => facade.GetPublicAsync(key, ct));
}

/// <summary>
/// Jobs the Worker's schedule (Cloudflare cron) starts. No sign-in: only the Worker reaches them (X-Ysa14-Job-Key, the
/// Worker secret JOB_KEY and IIS variable Jobs__Key); without the key they answer 404.
/// </summary>
[AllowAnonymous]
[Route("api/jobs")]
[TypeFilter(typeof(RequireJobKeyFilter))]
public class JobsController(MentorshipReminders reminders, ILogger<JobsController> logger) : ControllerBase
{
    /// <summary>The weekly WhatsApp reminders of the mentorship program's goals. Answers how many were sent, failed and skipped.</summary>
    [HttpPost("mentorship-reminders")]
    public async Task<IActionResult> RunMentorshipReminders(CancellationToken ct)
    {
        var run = await reminders.RunWeeklyAsync(ct);
        logger.LogInformation("Mentorship reminders: enabled {Enabled}, sent {Sent}, failed {Failed}, skipped {Skipped}",
            run.Enabled, run.Sent, run.Failed, run.Skipped);
        return Ok(run);
    }
}

/// <summary>Liveness for the tunnel and IIS. Says nothing about the data.</summary>
[AllowAnonymous]
[Route("api/health")]
public class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "ok" });
}
