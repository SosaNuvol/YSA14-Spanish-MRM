namespace Ysa14.Business.Models;

// The page works with one JSON document per row. These DTOs keep the page's field names (camelCase on the wire),
// so the page's data model does not change; the facades map them to and from the YSA tables. Dates are
// "yyyy-MM-dd" strings, as the page uses them; "updated" and "created" are Unix milliseconds.

/// <summary>A ward member (YSA.Members). Members (non-admins) only receive name, phone, email and photo.</summary>
public sealed class MemberDoc
{
    public string Id { get; set; } = "";
    public string? Given { get; set; }
    public string? Surname { get; set; }
    public string? Pref { get; set; }
    public string? Gender { get; set; }
    public int? Age { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Notes { get; set; }
    /// <summary>Photo proxy (YSPH:...), served at /api/photos/{photo}.</summary>
    public string? Photo { get; set; }
    /// <summary>"yyyy-MM-dd". Admins only; when set, it drives <see cref="Age"/>.</summary>
    public string? BirthDate { get; set; }
    /// <summary>Home address. Admins only.</summary>
    public AddressDoc? Address { get; set; }
    /// <summary>
    /// The member keeps it private: only the bishopric and the secretaries see it (and set these). For anyone else the
    /// field is left out and the flag says why; saving keeps the stored value.
    /// </summary>
    public bool? PhonePrivate { get; set; }
    public bool? EmailPrivate { get; set; }
    public bool? AddressPrivate { get; set; }

    // The address check against LCR (migration 20261226_1900_AlterYSA_MembersLcrAddress). Sent only to the bishopric
    // and the secretaries (ICurrentUser.CanSeePrivateContact); saving ignores them, except AddressConfirmedHow.

    /// <summary>The address LCR has, as the last LCR reports had it (or as marked "Ya actualizado en LCR").</summary>
    public AddressDoc? LcrAddress { get; set; }
    /// <summary>When LCR's address was last read or marked (Unix ms); null: LCR's address is not known yet.</summary>
    public long? LcrAddressDate { get; set; }
    /// <summary>When and who last marked "Ya actualizado en LCR" (Unix ms; sign-in email).</summary>
    public long? LcrUpdated { get; set; }
    public string? LcrUpdatedBy { get; set; }
    /// <summary>True when LCR's address is known and is not the member's current address (which is set).</summary>
    public bool? AddressDiffers { get; set; }
    /// <summary>When and who last confirmed the current address (Unix ms; sign-in email).</summary>
    public long? AddressConfirmed { get; set; }
    public string? AddressConfirmedBy { get; set; }
    /// <summary>
    /// How it was confirmed: staff (Miembros), cita (the new address the member gave on /cita), cita-same (the member
    /// said on /cita it is still current). When saving a changed address, "cita" says it came from /cita; anything
    /// else is staff.
    /// </summary>
    public string? AddressConfirmedHow { get; set; }
    public long? Updated { get; set; }
}

/// <summary>Confirm a member's current address without changing it: staff, or cita-same.</summary>
public sealed class AddressConfirmDoc
{
    public string? How { get; set; }
}

/// <summary>A member's home address (admins only; never in the ward directory).</summary>
public sealed class AddressDoc
{
    public string? Street1 { get; set; }
    public string? Street2 { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
}

/// <summary>A calling or release on the callings board (YSA.Callings).</summary>
public sealed class CallingDoc
{
    public string Id { get; set; } = "";
    /// <summary>Member proxy, or empty when the person is not in the roster (then <see cref="Name"/>).</summary>
    public string? MemberId { get; set; }
    public string? Name { get; set; }
    public string? Position { get; set; }
    /// <summary>Organization code (bishopric, eq1, rs2, ...). Only for a calling from before the catalog (needs review).</summary>
    public string? Org { get; set; }
    /// <summary>The catalog calling (a YSA.CallingNodes code of type calling). Empty for a calling that needs review.</summary>
    public string? NodeCode { get; set; }
    /// <summary>call or release.</summary>
    public string? Kind { get; set; }
    public string? Stage { get; set; }
    public string? Extender { get; set; }
    public string? Date { get; set; }
    public string? Since { get; set; }
    public bool? Done { get; set; }
    public string? DoneAt { get; set; }
    public bool? Released { get; set; }
    public string? ReleasedAt { get; set; }
    public bool? RelPending { get; set; }
    /// <summary>For a release: the calling proxy being released.</summary>
    public string? Linked { get; set; }
    public string? Notes { get; set; }
    /// <summary>Marked "Sin respuesta" on the card (we can not reach them, or no answer). Null keeps what it was.</summary>
    public bool? Unresponsive { get; set; }
    /// <summary>When it was marked (the server sets it).</summary>
    public string? UnresponsiveAt { get; set; }
    public long? Updated { get; set; }
}

/// <summary>One event in a calling card's history (YSA.CallingHistory).</summary>
/// <param name="At">When, in Unix milliseconds.</param>
/// <param name="Action">created, stage, flagged, unflagged, completed, released, reopened or deleted.</param>
/// <param name="From">The stage before (for stage).</param>
/// <param name="To">The stage after (for created and stage).</param>
/// <param name="By">Who did it: their name on the access list, else their email. Null when it was not recorded.</param>
/// <param name="Recorded">False for the creation of a card from before the history was kept, taken from the card itself.</param>
public sealed record CallingHistoryDto(long At, string Action, string? From, string? To, string? By, bool Recorded = true);

/// <summary>A calling card's history, oldest first.</summary>
/// <param name="Since">The day history started to be kept (yyyy-MM-dd): changes before it were not recorded.</param>
public sealed record CallingHistoryList(List<CallingHistoryDto> Events, string Since);

/// <summary>A future missionary (YSA.MissionaryCandidates).</summary>
public sealed class MissionaryDoc
{
    public string Id { get; set; } = "";
    public string? MemberId { get; set; }
    public string? Name { get; set; }
    public string? Stage { get; set; }
    public string? Mission { get; set; }
    /// <summary>Who is helping them prepare.</summary>
    public string? Extender { get; set; }
    public string? Date { get; set; }
    public bool? Done { get; set; }
    public string? DoneAt { get; set; }
    public string? Notes { get; set; }
    public long? Updated { get; set; }
}

/// <summary>A new convert (YSA.NewConverts).</summary>
public sealed class ConvertDoc
{
    public string Id { get; set; } = "";
    public string? MemberId { get; set; }
    public string? Name { get; set; }
    public string? Stage { get; set; }
    /// <summary>Baptism date.</summary>
    public string? Date { get; set; }
    /// <summary>Ministering brothers/sisters.</summary>
    public string? Extender { get; set; }
    public bool? Done { get; set; }
    public string? DoneAt { get; set; }
    public string? Notes { get; set; }
    public long? Updated { get; set; }
}

/// <summary>A meeting agenda (YSA.Agendas with its items and actions).</summary>
public sealed class AgendaDoc
{
    public string Id { get; set; } = "";
    /// <summary>bishopric or council.</summary>
    public string? Type { get; set; }
    public string? Date { get; set; }
    public string? Presiding { get; set; }
    public string? Conducting { get; set; }
    public string? Attend { get; set; }
    public string? Op { get; set; }
    public string? Cp { get; set; }
    public List<AgendaItemDoc> Items { get; set; } = [];
    public List<AgendaActionDoc> Actions { get; set; } = [];
    public long? Created { get; set; }
    public long? Updated { get; set; }
}

/// <summary>A topic: title and notes.</summary>
public sealed class AgendaItemDoc
{
    public string? T { get; set; }
    public string? N { get; set; }
}

/// <summary>An assignment: task, who, done.</summary>
public sealed class AgendaActionDoc
{
    public string? T { get; set; }
    public string? Who { get; set; }
    public bool? Done { get; set; }
}

/// <summary>A stored photo.</summary>
public sealed record PhotoDto(string Id, string Url, int SizeBytes, string ContentType);

/// <summary>Photo bytes to send back.</summary>
public sealed record PhotoContent(byte[] Content, string ContentType, string Sha256);

/// <summary>The result of a save: the row's id and when it changed.</summary>
public sealed record SavedDto(string Id, long Updated);
