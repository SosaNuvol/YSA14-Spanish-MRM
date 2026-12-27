// Connects the page to the YSA14 API (SQL Server SOS_YSA14SP behind ASP.NET Core on IIS).
// It provides the small `claude.use("db" | "user" | "assets")` interface the page was written against:
//   db      collections members, callings, missionaries, converts, agendas, talks, topics, programs, appointments, notes (GET /api/{col}, PUT/DELETE /api/{col}/{id})
//   user    GET /api/me (role "admin", "member" or "none"; leader and superAdmin flags)
//   assets  photos (POST /api/photos, DELETE /api/photos/{id}); admins only. A member's photo: bishopric and secretaries only (user.memberPhotos)
//   catalog   the calling catalog tree (GET /api/catalog for everyone; PUT /api/catalog/{code} admins)
//   sync    the sync history (GET /api/sync-runs, GET/PUT /api/sync-runs/{id}); SuperAdmin and Admin only
//   callingHistory  a calling card's history (GET /api/callings/{id}/history); SuperAdmin and Admin only
//   speakers  talk and prayer suggestions (GET /api/talks/suggestions); admins only
//   appts   the bishop's hours and appointment reasons (GET/PUT /api/appointment-schedule, /api/appointment-reasons); SuperAdmin and Admin only
//   goals   the signed-in person's own goals, which the bishop shares with their email (GET /api/my-goals); anyone signed in.
//           And every member's goals for the bishopric (GET /api/member-goals), read only
//   mentorship  the Missionary Mentorship Program (GET /api/mentorship, people, goals, posts); the bishopric and the
//             mission leader in the Mentoría tab. The participants' own app is /pmm (pmm.js), which calls the API itself.
//   messages  bishopric messages (GET /api/bishopric-messages for everyone, published only for all but the bishopric;
//             writes, /sent, /new-link and /recipients for SuperAdmin)
//   calendar  the ward calendar (GET /api/calendar for everyone, Members get approved events only; PUT/DELETE
//             /api/calendar/{id} and series changes for SuperAdmin, Admin and Leader; only a SuperAdmin approves)
//   access  the access list (GET/PUT /api/app-users, DELETE /api/app-users/{email}, POST .../invite); SuperAdmins (the bishopric) only
// The talks and topics collections (sacrament meeting talks and their topics) are admins only, like missionaries, converts and agendas. The programs
// collection (sacrament meeting programs, one per Sunday) is for SuperAdmin, Admin and Leader; only a SuperAdmin approves.
// The appointments collection (the bishop's appointments) is for SuperAdmin and Admin only: not Leaders. The notes collection
// (the bishop's private notes on members) only for a SuperAdmin the API marks with notes (YSA.AppUsers.CanReadNotes).
// Every API response is a DSM envelope; the data is in "payload". Ids are proxies made by the page (see uid() in
// index.html). Writes send X-Requested-With: ysa14, which the API requires (CSRF guard).
// When the page runs as a claude.ai artifact, the platform already defines window.claude and this file does nothing.
(function () {
  if (window.claude) return;

  const COLLECTIONS = ['members', 'callings', 'missionaries', 'converts', 'agendas', 'talks', 'topics', 'programs', 'appointments', 'notes'];
  const JSON_HEADERS = { 'Content-Type': 'application/json', 'X-Requested-With': 'ysa14' };
  const POLL_MS = 20000;

  // Roles (lower case) that see the Programa tab; the API's Roles.ProgramEditors decides.
  const PROGRAM_ROLES = ['superadmin', 'admin', 'leader'];
  // Roles that see the Citas tab (the bishop's appointments); the API's Roles.AppointmentEditors decides.
  const APPOINTMENT_ROLES = ['superadmin', 'admin'];

  // With NOAH sign-in the Worker answers 401 with X-Ysa14-Login when this browser's session ended (expired, or
  // "Salir" here): go sign in again and come back to the app.
  const toLogin = (r) => {
    if (r.status === 401 && r.headers.get('X-Ysa14-Login')) {
      location.href = r.headers.get('X-Ysa14-Login') + '?returnTo=' + encodeURIComponent(location.pathname + location.search);
      return true;
    }
    return false;
  };

  let me = null;
  const ready = fetch('/api/me', { credentials: 'same-origin', headers: { Accept: 'application/json' } })
    .then((r) => (toLogin(r) ? null : r.ok ? r.json() : null))
    .catch(() => null)
    .then((env) => {
      const p = env && env.payload;
      // The page knows three roles: admin (SuperAdmin, Admin or Leader), member (directory only) and none (signed in
      // but not on the bishopric's access list: the page only says so). superAdmin: may manage the access list.
      // leader: an admin without callings (no Llamamientos tab; the API refuses calling and catalog changes).
      const role = String(p && p.role || '').toLowerCase();
      me = p
        ? {
            email: p.email,
            role: role === 'admin' || role === 'superadmin' || role === 'leader' ? 'admin' : role === 'none' ? 'none' : 'member',
            superAdmin: role === 'superadmin',
            leader: role === 'leader',
            // May see and edit the sacrament meeting program (the API's Programs policy).
            programs: PROGRAM_ROLES.includes(role),
            // May see and keep the bishop's appointments (the API's Appointments policy).
            // Also a counselor who receives appointments (p.host), who may see only their own (p.ownAppointments).
            appointments: APPOINTMENT_ROLES.includes(role) || (PROGRAM_ROLES.includes(role) && !!p.host),
            // counselor1 or counselor2 when this person receives appointments, else ''.
            host: PROGRAM_ROLES.includes(role) && p.host ? String(p.host) : '',
            // Sees and keeps only the appointments given to them (a counselor who is not a clerk or the bishop).
            ownAppointments: !!p.ownAppointments,
            // Reads the bishop's private notes (YSA.AppUsers.CanReadNotes).
            notes: role === 'superadmin' && !!p.notes,
            // Sees the Mentoría tab: the bishopric, and the mission leader (YSA.AppUsers.CanSeeMentorship), read only.
            mentorship: !!p.mentorship,
            // WhatsApp is set up on the API: Citas sends reminders from the ward's number instead of opening wa.me.
            whatsApp: !!p.whatsApp,
            // May upload, change or remove members' photos: the bishopric and the secretaries (SuperAdmin, Admin), not
            // Leaders or Members. An older API without the flag: decided by the role.
            memberPhotos: p.memberPhotos === undefined ? role === 'superadmin' || role === 'admin' : !!p.memberPhotos,
            // Sees and sets what members keep private (phone, email, address): the bishopric and the secretaries.
            privateContact: p.privateContact === undefined ? role === 'superadmin' || role === 'admin' : !!p.privateContact,
            // The role as the API names it (SuperAdmin, Admin, Leader, Member, None), for the header.
            apiRole: String(p.role || ''),
          }
        : null;
    });

  // 401/403 mean the session ended or the person may not do this; 400 is a rejected value (the page shows an error).
  const err = (status, body) => ({
    code: status === 401 || status === 403 ? 'revoked' : status === 400 ? 'failed_precondition' : 'unavailable',
    message: (body && body.message) || 'HTTP ' + status,
    validationErrors: body && body.validationErrors,
  });

  async function call(method, url, body, headers) {
    const r = await fetch(url, { method, headers: headers || JSON_HEADERS, body, credentials: 'same-origin' });
    toLogin(r);
    let env = null;
    try {
      env = await r.json();
    } catch (_) {
      env = null;
    }
    if (!r.ok) throw err(r.status, env);
    return env ? env.payload : null;
  }

  // The API sends null for empty fields; the page expects them to be absent.
  const clean = (o) => {
    const r = {};
    for (const [k, v] of Object.entries(o)) if (v !== null && v !== undefined) r[k] = v;
    return r;
  };

  // Values the API would reject as the wrong type: the page keeps an empty age as ''.
  const outgoing = (col, data) => {
    const d = { ...data };
    delete d.id;
    if (col === 'members') d.age = d.age === '' || d.age === undefined || d.age === null ? null : Number(d.age);
    return JSON.stringify(d);
  };

  const snapDoc = (x) => {
    const { id, ...rest } = x;
    const data = clean(rest);
    return { id, exists: true, data: () => data, metadata: { fromCache: false, hasPendingWrites: false } };
  };
  const snapList = (rows) => {
    const docs = rows.map(snapDoc);
    return { docs, size: docs.length, empty: !docs.length, metadata: { fromCache: false, hasPendingWrites: false }, docChanges: () => [] };
  };
  const split = (path) => {
    const p = path.split('/');
    if (p.length !== 2 || !COLLECTIONS.includes(p[0])) throw new TypeError('Only collection/doc paths are supported: ' + path);
    return p;
  };
  const listUrl = (col) => '/api/' + encodeURIComponent(col);
  const docUrl = (col, id) => listUrl(col) + '/' + encodeURIComponent(id);

  // Boards only admins may read. A member's page still subscribes to them, so it gets empty lists instead of 403s
  // (the API refuses them either way).
  const ADMIN_ONLY = ['missionaries', 'converts', 'agendas', 'talks', 'topics', 'programs', 'appointments'];

  const listeners = {}; // collection -> Set<{next, error, first}>
  async function refresh(col) {
    const set = listeners[col];
    if (!set || !set.size) return;
    let rows;
    try {
      rows =
        (me && me.role !== 'admin' && ADMIN_ONLY.includes(col)) ||
        (col === 'programs' && me && !me.programs) ||
        (col === 'appointments' && me && !me.appointments) ||
        (col === 'notes' && (!me || !me.notes))
          ? []
          : (await call('GET', listUrl(col))) || [];
    } catch (e) {
      set.forEach((l) => {
        if (l.first && l.error) {
          l.error(e);
          set.delete(l);
        }
      });
      return;
    }
    set.forEach((l) => {
      l.first = false;
      l.next(snapList(rows));
    });
  }
  setInterval(() => Object.keys(listeners).forEach(refresh), POLL_MS);
  document.addEventListener('visibilitychange', () => {
    if (document.visibilityState === 'visible') Object.keys(listeners).forEach(refresh);
  });

  function docRef(path) {
    const [col, id] = split(path);
    return {
      id,
      path,
      async get() {
        const rows = (await call('GET', listUrl(col))) || [];
        const x = rows.find((r) => r.id === id);
        return x ? snapDoc(x) : { id, exists: false, data: () => undefined, metadata: { fromCache: false, hasPendingWrites: false } };
      },
      async set(data) {
        await call('PUT', docUrl(col, id), outgoing(col, data));
        refresh(col);
      },
      async update(data) {
        const cur = await this.get();
        if (!cur.exists) throw { code: 'invalid_argument', message: 'document does not exist' };
        await this.set({ ...cur.data(), ...data });
      },
      async delete() {
        await call('DELETE', docUrl(col, id));
        refresh(col);
      },
    };
  }

  const db = {
    doc: docRef,
    collection(col) {
      return {
        path: col,
        doc: (id) => docRef(col + '/' + id),
        onSnapshot(next, error) {
          const l = { next, error, first: true };
          (listeners[col] = listeners[col] || new Set()).add(l);
          refresh(col);
          return () => listeners[col].delete(l);
        },
      };
    },
  };

  const user = {
    get role() {
      return me && me.role;
    },
    get superAdmin() {
      return !!(me && me.superAdmin);
    },
    get leader() {
      return !!(me && me.leader);
    },
    get programs() {
      return !!(me && me.programs);
    },
    get appointments() {
      return !!(me && me.appointments);
    },
    get host() {
      return (me && me.host) || '';
    },
    get ownAppointments() {
      return !!(me && me.ownAppointments);
    },
    get notes() {
      return !!(me && me.notes);
    },
    get mentorship() {
      return !!(me && me.mentorship);
    },
    get memberPhotos() {
      return !!(me && me.memberPhotos);
    },
    get privateContact() {
      return !!(me && me.privateContact);
    },
    get apiRole() {
      return (me && me.apiRole) || '';
    },
    get email() {
      return me && me.email;
    },
    id: async () => (me ? me.email : null),
    can: async () => !!(me && me.role === 'admin'),
    canEdit: async () => !!(me && me.role === 'admin'),
    isOwner: async () => !!(me && me.role === 'admin'),
  };

  const assets = {
    async upload(blob) {
      return call('POST', '/api/photos', blob, { 'Content-Type': blob.type || 'image/jpeg', 'X-Requested-With': 'ysa14' });
    },
    async delete(id) {
      await call('DELETE', '/api/photos/' + encodeURIComponent(id), null, { 'X-Requested-With': 'ysa14' });
    },
  };

  const speakers = {
    // Members ranked for the next talk, or prayer with kind 'prayer' (never first, then oldest).
    // within: hide who spoke (or prayed) in that many months.
    async suggestions(within, limit, kind) {
      const q = new URLSearchParams();
      if (within) q.set('within', String(within));
      if (limit) q.set('limit', String(limit));
      if (kind) q.set('kind', String(kind));
      return (await call('GET', '/api/talks/suggestions' + (q.toString() ? '?' + q : ''))) || [];
    },
  };

  // The access list: who may use the app and with which role (SuperAdmin, Admin, Leader, Member). Inactive rows are people
  // who were removed, or who signed in and are not on the list yet.
  const access = {
    list: async () => (await call('GET', '/api/app-users')) || [],
    save: (doc) => call('PUT', '/api/app-users', JSON.stringify(doc)),
    remove: (email) => call('DELETE', '/api/app-users/' + encodeURIComponent(email), null, { 'X-Requested-With': 'ysa14' }),
    // The NOAH sign-in invitation (email with a link to set a password): 'sent', 'exists' (already has one) or 'failed'.
    invite: (email) => call('POST', '/api/app-users/' + encodeURIComponent(email) + '/invite', null, { 'X-Requested-With': 'ysa14' }),
    // Everyone with access: {sent, exists, failed}.
    inviteAll: () => call('POST', '/api/app-users/invite-all', null, { 'X-Requested-With': 'ysa14' }),
  };

  // The goals the bishop keeps with this person (YSA.MemberNotes, kind goals): [{name, body, updated}], read only.
  // all: every member's goals for the bishopric (SuperAdmin: the bishop and his counselors), [{memberId, body, updated}], read only.
  // The signed-in person's own privacy (their member record, by sign-in email):
  // {found, name, phonePrivate, emailPrivate, addressPrivate}.
  const privacy = {
    get: () => call('GET', '/api/my-privacy'),
    save: (doc) => call('PUT', '/api/my-privacy', JSON.stringify(doc)),
  };

  // The address check against LCR (the bishopric and the secretaries): confirm a member's current address (how: staff,
  // or cita-same when the member said on /cita it has not changed), or mark it "Ya actualizado en LCR". Each returns
  // the member's check fields ({lcrAddress, lcrAddressDate, addressDiffers, addressConfirmed, ...}) and reloads members.
  const addresses = {
    confirm: async (id, how) => {
      const r = await call('POST', '/api/members/' + encodeURIComponent(id) + '/address-confirmed', JSON.stringify({ how }));
      refresh('members');
      return r;
    },
    lcrUpdated: async (id) => {
      const r = await call('POST', '/api/members/' + encodeURIComponent(id) + '/lcr-updated', '{}');
      refresh('members');
      return r;
    },
  };

  const goals = {
    mine: async () => (await call('GET', '/api/my-goals')) || [],
    all: async () => (await call('GET', '/api/member-goals')) || [],
    // Each member's follow up, for the bishopric (the bishop and his counselors): [{memberId, body, updated}].
    followUps: async () => (await call('GET', '/api/member-followups')) || [],
    saveFollowUp: (memberId, body) => call('PUT', '/api/member-followups/' + encodeURIComponent(memberId), JSON.stringify({ body })),
  };

  const catalog = {
    // The calling catalog tree, flat: [{code, parent, type: 'group'|'calling', nameEs, nameEn, sort, seats, active}].
    async list() {
      return (await call('GET', '/api/catalog')) || [];
    },
    // Create or change one node (admins). Send the whole node: parent, type, nameEs, nameEn, sort, seats, active.
    async save(code, node) {
      return call('PUT', '/api/catalog/' + encodeURIComponent(code), JSON.stringify(node));
    },
  };

  // The sync history (SuperAdmin and Admin): what each sync with LCR, or roster import, added, changed or released.
  const sync = {
    // [{id, source, by, at (ms), notes, total, counts: {added, updated, ...}}], newest first.
    list: async () => (await call('GET', '/api/sync-runs')) || [],
    // One run with its changes: {..., changes: [{entity, action, target, label, details}]}.
    get: (id) => call('GET', '/api/sync-runs/' + encodeURIComponent(id)),
    // Record a run the page just applied: {source, notes, changes}.
    record: (id, run) => call('PUT', '/api/sync-runs/' + encodeURIComponent(id), JSON.stringify(run)),
  };

  // A calling card's history (SuperAdmin and Admin): {events: [{at (ms), action, from, to, by, recorded}], since}.
  const callingHistory = {
    get: async (id) => (await call('GET', '/api/callings/' + encodeURIComponent(id) + '/history')) || { events: [], since: '' },
  };

  // The bishop's hours and the reasons for an appointment (the appointments themselves are the 'appointments' collection).
  const appts = {
    // [{code, nameEs, nameEn, sort, minutes, active}], inactive ones too.
    reasons: async () => (await call('GET', '/api/appointment-reasons')) || [],
    // The counselors who receive appointments: [{key, name, host}] (the bishop is the default, not listed).
    hosts: async () => (await call('GET', '/api/appointment-hosts')) || [],
    saveReason: (code, r) => call('PUT', '/api/appointment-reasons/' + encodeURIComponent(code), JSON.stringify(r)),
    // {weekly: [{weekday, start, end, active}], days: [{date, start, end, closed, notes}]}
    schedule: async () => (await call('GET', '/api/appointment-schedule')) || { weekly: [], days: [] },
    saveWeekly: (weekday, h) => call('PUT', '/api/appointment-schedule/weekly/' + Number(weekday), JSON.stringify(h)),
    saveDay: (date, d) => call('PUT', '/api/appointment-schedule/days/' + encodeURIComponent(date), JSON.stringify(d)),
    deleteDay: (date) => call('DELETE', '/api/appointment-schedule/days/' + encodeURIComponent(date), null, { 'X-Requested-With': 'ysa14' }),
    // Send the reminder from the ward's WhatsApp number now (goals: the bishop adds the member's goals).
    // {result: 'sent' | 'no-phone' | 'off' | 'failed: ...', goals, to}
    sendWhatsApp: (id, goals) => call('POST', '/api/appointments/' + encodeURIComponent(id) + '/whatsapp', JSON.stringify({ goals: !!goals })),
    get whatsApp() {
      return !!(me && me.whatsApp);
    },
  };

  // The ward calendar: one row per occurrence; a recurring event is a series of occurrences sharing `series`.
  const calendar = {
    list: async () => ((await call('GET', '/api/calendar')) || []).map(clean),
    save: (doc) => call('PUT', '/api/calendar/' + encodeURIComponent(doc.id), JSON.stringify(doc)),
    remove: (id) => call('DELETE', '/api/calendar/' + encodeURIComponent(id), null, { 'X-Requested-With': 'ysa14' }),
    // Approve or decline the occurrences of a series that are still proposed (from a date on, or all): how many changed.
    decideSeries: (series, status, note, from) =>
      call('POST', '/api/calendar/series/' + encodeURIComponent(series) + '/decision', JSON.stringify({ status, note: note || null, from: from || null })),
    // Delete a series' occurrences from a date on (or all of them): how many.
    removeSeries: (series, from) =>
      call('DELETE', '/api/calendar/series/' + encodeURIComponent(series) + (from ? '?from=' + encodeURIComponent(from) : ''), null, { 'X-Requested-With': 'ysa14' }),
    // A flyer image (leaders): {id, url}. It is stored like member photos.
    uploadFlyer: (blob) => call('POST', '/api/photos', blob, { 'Content-Type': blob.type || 'image/jpeg', 'X-Requested-With': 'ysa14' }),
    get canEdit() {
      return !!(me && me.role === 'admin');
    },
    get canApprove() {
      return !!(me && me.superAdmin);
    },
  };

  // Bishopric messages (Mensajes tab): everyone reads the published ones; only the bishopric (SuperAdmin) writes them.
  const messages = {
    list: async () => ((await call('GET', '/api/bishopric-messages')) || []).map(clean),
    save: (doc) => call('PUT', '/api/bishopric-messages/' + encodeURIComponent(doc.id), JSON.stringify(doc)),
    remove: (id) => call('DELETE', '/api/bishopric-messages/' + encodeURIComponent(id), null, { 'X-Requested-With': 'ysa14' }),
    // The bishopric sent it from their own app (whatsapp, sms, email): the message as it is now (a draft gets published).
    sent: async (id, via) => clean(await call('POST', '/api/bishopric-messages/' + encodeURIComponent(id) + '/sent', JSON.stringify({ via }))),
    // A new public link; the old one stops working.
    newLink: async (id) => clean(await call('POST', '/api/bishopric-messages/' + encodeURIComponent(id) + '/new-link', null, { 'X-Requested-With': 'ysa14' })),
    // {emails, phones}: the active members', to send by email (BCC) or text message.
    recipients: async () => (await call('GET', '/api/bishopric-messages/recipients')) || { emails: [], phones: [] },
    get canWrite() {
      return !!(me && me.superAdmin);
    },
  };

  // The Missionary Mentorship Program, as the Mentoría tab uses it. The API gives each person only their part.
  const mentorship = {
    // {me: {role, personId, name, canManage, canPost}, people, goals (with checkIns), posts}
    get: async () => (await call('GET', '/api/mentorship')) || { me: { role: 'none' }, people: [], goals: [], posts: [] },
    savePerson: (doc) => call('PUT', '/api/mentorship/people/' + encodeURIComponent(doc.id), JSON.stringify(doc)),
    removePerson: (id) => call('DELETE', '/api/mentorship/people/' + encodeURIComponent(id), null, { 'X-Requested-With': 'ysa14' }),
    // 'sent', 'exists' (they already have a password) or 'failed'.
    invite: (id) => call('POST', '/api/mentorship/people/' + encodeURIComponent(id) + '/invite', null, { 'X-Requested-With': 'ysa14' }),
    remind: (id) => call('POST', '/api/mentorship/people/' + encodeURIComponent(id) + '/remind', null, { 'X-Requested-With': 'ysa14' }),
    // The roster, to enroll a member (the bishopric and leaders may read it).
    members: async () => ((await call('GET', '/api/members')) || []).map(clean),
  };

  window.claude = {
    use: async (name) => {
      await ready;
      if (!me) return null;
      if (name === 'user') return user;
      if (me.role === 'none') return null;
      if (name === 'db') return db;
      if (name === 'assets') return me.role === 'admin' ? assets : null;
      if (name === 'speakers') return me.role === 'admin' ? speakers : null;
      if (name === 'access') return me.superAdmin ? access : null;
      if (name === 'catalog') return catalog;
      if (name === 'sync') return me.role === 'admin' && !me.leader ? sync : null;
      if (name === 'callingHistory') return me.role === 'admin' && !me.leader ? callingHistory : null;
      if (name === 'goals') return goals;
      if (name === 'privacy') return privacy;
      if (name === 'addresses') return me.role === 'admin' && me.privateContact ? addresses : null;
      if (name === 'calendar') return calendar;
      if (name === 'messages') return messages;
      if (name === 'mentorship') return me.mentorship ? mentorship : null;
      if (name === 'appts') return me.appointments ? appts : null;
      return null;
    },
  };
})();
