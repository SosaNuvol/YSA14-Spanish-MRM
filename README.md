# YSA14-Spanish-MRM

Bishopric tool for the Orem YSA 14th Ward (Spanish): meeting agendas, a callings board, future missionaries and new converts boards, and a ward directory with photos. The interface is in Spanish and English.

It runs at **https://ysa14.nuvol9.com**. The home page `/` is a public welcome page (it is what WhatsApp and other chat apps show as the link preview). The tool itself is at `/app` and needs a sign-in: with the NOAH identity server (identity.nuvol9.com), see [Sign-in](#sign-in). Cloudflare Access is no longer used.

> This repository is public. Never commit member data (rosters, exports), connection strings, passwords, `.dev.vars` or anything under `AI-Context/`. `.gitignore` already excludes `roster*.json`, `*.sql` outside `Database/`, `.dev.vars` and `AI-Context/`.

## Architecture

```
Browser ──► /  and static files: public welcome page and link preview (no member data)
        └─► /app, /api ──► Cloudflare Worker (ysa14.nuvol9.com): sign-in with NOAH (identity.nuvol9.com),
                               │  one session per browser, serves public/, forwards /api/* with the person's token
                               │
                               └─► Cloudflare Tunnel (api-ysa14.nuvol9.com)
                                     ──► ASP.NET Core API (.NET 10, IIS): checks the NOAH token on every call
                                     ──► SQL Server SOS_YSA14SP
```

| Piece | Folder | What it is |
|---|---|---|
| Database | `Database/` | SQL Server `SOS_YSA14SP`, schema `YSA`. Database-first: every change is a hand-written, idempotent migration in `Database/Migrations`, deployed with a wrapper in `Database/Scripts/deploy` (Dev first, then Prod). |
| API | `Source/` | ASP.NET Core API. Models are generated from the database by the AutoGenerator (AGC, `ysa14` profile). Responses use DSM envelopes from the `Source/Nuvol9-DSM` submodule. |
| Page | `public/` | The single-page app (`index.html`) and `api-client.js`, which connects it to the API. |
| Worker | `src/worker.js`, `src/auth.js`, `wrangler.toml` | Signs people in with NOAH (`/auth/*`), serves the welcome page at `/`, the tool at `/app`, and forwards `/api/*` to the API (`API_ORIGIN`) with the person's access token. Stores nothing: each browser's session is an encrypted cookie. |

### Who sees what

| Person | Sees |
|---|---|
| Bishopric, role `SuperAdmin` in `YSA.AppUsers` | Everything, can edit, and the **Accesos** tab: the access list |
| Clerks and other admins, role `Admin` | Everything, and can edit |
| Leaders, role `Leader` | Everything and can edit, except callings: no Llamamientos tab, no changes to callings or the calling catalog; sees current callings in the directory |
| Leader, Admin and SuperAdmin | The **Programa** tab (sacrament meeting program, one per Sunday): they prepare it during the week; only a `SuperAdmin` approves it, and once approved only a `SuperAdmin` changes, reopens or deletes it (`Roles.ProgramEditors`, policy `Programs`) |
| Bishopric (`SuperAdmin`) and clerks and secretaries (`Admin`) only | Put a member's photo on, change it or take it off (Miembros → the member → **Subir foto**). Leaders and Members can not (`Roles.MemberPhotoEditors`; the API refuses them); Leaders still upload event flyers. Nobody uploads their own photo |
| Role `Member` | The **Calendario** tab (approved events only; it opens there) and the ward directory: who holds which calling, with their photo, phone and email |
| Leader, Admin and SuperAdmin | The **Calendario** tab with every event: they propose events; only a `SuperAdmin` approves or declines them |
| Everyone signed in (Members included) | The **Mensajes** tab: the bishopric's published messages. Only a `SuperAdmin` writes, publishes, sends and deletes them, and sees drafts |
| SuperAdmin, and whoever has **Líder misional (ve Mentoría)** in Accesos (`YSA.AppUsers.CanSeeMentorship`) | The **Mentoría** tab: the mentorship program. Only a SuperAdmin enrolls and pairs people; the mission leader reads it |
| SuperAdmin, Admin (clerks) and the mission leader | The **Papeles** tab (mission papers): each future missionary's paperwork and forms, the doctors and dentists. Only a SuperAdmin approves providers; the mission leader never opens a medical form |
| People in the mentorship program (by the email they sign in with) | The **PMM app** at `/pmm`, with only their part of the program (see below). Someone in it who is not on the roster and not on the access list (an external manager) is role `None` in the bishopric tool, never a Member |
| Doctors and dentists of the mission papers the bishopric approved (by email) | The PMM app's **Papeles** tab only: the future missionaries who picked them, the blank forms, and uploading the completed ones and their invoices. Role `None` in the bishopric tool |
| Signed in but not on the list | With `Access:RequireListed` on: only a page that says to ask the bishopric. With it off: the directory, like a Member |

The API filters the data before it is sent, so hiding it in the page is not what keeps it private.

### Private phone, email and address

A member can keep their phone, email or address private (migration `20261226_1800_AlterYSA_MembersPrivacy`: `YSA.Members.PhonePrivate`, `EmailPrivate`, `AddressPrivate`). Then only the bishopric (SuperAdmin) and the clerks and secretaries (Admin) see it (`Roles.PrivateContactReaders`, `ICurrentUser.CanSeePrivateContact`): the ward directory (`vwDirectory`) leaves it out for Members, Leaders get the member without it (and a 🔒 *Privado* in its place), and in the mentorship program only the bishopric and the person see it.

- **The member** sets it in **Directorio → 🔒 Mi privacidad** (`GET/PUT /api/my-privacy`), on the member record(s) whose email is the one they sign in with. Without one, the page says to ask the secretaries.
- **The secretaries and the bishopric** see and change the 🔒 *Privado* boxes next to the phone, the email and the address in the member's dialog in Miembros.
- A Leader saving a member keeps the hidden values as they are, and can not lift the privacy.

### Agenda links

Each agenda has its own link: **🔗 Copiar enlace** at the bottom of the agenda copies `https://ysa14.nuvol9.com/app?agenda={id}`. It still needs a sign-in, and it opens only for people the app lets see agendas (SuperAdmin, Admin, Leader): the API decides, so a Member or someone not on the list never sees it. The link uses a query, not a hash, because a hash is lost on the way through the sign-in; the Worker keeps the query in `returnTo`, and the page turns it into `#agendas/{id}`, which is also what the address bar shows while an agenda is open (a reload keeps it).

### Ward calendar

The **Calendario** tab (`public/calendar.js`, API `/api/calendar`, table `YSA.CalendarEvents`, proxy `YSCE`, `CalendarFacade`) is the ward's activities calendar, in a month view and a list view (the default on phones).

- **Proposing**: Leaders, Admins and SuperAdmins add events with **+ Evento**: title, date, start and end time (no time: all day), place, who organizes it, the activity, and a flyer. A Leader's or Admin's event starts as **Pendiente de aprobación**.
- **Approving**: only a SuperAdmin (the bishopric) approves or declines an event, with an optional note for whoever proposed it. A yellow bar tells the bishopric how many events wait, and **Revisar** lists them. The API refuses a status change from anyone else. When a Leader or Admin changes an approved or declined event, it goes back to pending; the bishopric's note stays for them to read. Only a SuperAdmin deletes an approved event. An event the bishopric adds can be approved as it is saved.
- **Who sees what**: Members see only approved events, without notes or who proposed or decided them; the API filters them (`GET /api/calendar`), and a flyer is only served to a Member once its event is approved. Members open the app on the Calendario tab and still have the Directorio.
- **Recurring events**: **Se repite** makes a series: every week (family home evening on Mondays), every 2 weeks, or every month on the same weekday (first, second, third, fourth or last, e.g. the temple trip on the third Saturday), up to a year and 60 dates. Each date is its own row sharing `SeriesKey`, so each one has its own activity and its own approval. In an occurrence, **Aplicar también ... a las siguientes fechas** copies the title, times, place, organizer and flyer to the later dates (each keeps its activity). The bishopric can **Aprobar todas las pendientes de la serie** (`POST /api/calendar/series/{series}/decision`; dates already decided one by one keep that decision), and **Eliminar esta y las siguientes** removes the rest of a series (`DELETE /api/calendar/series/{series}?from=`).
- **Flyers and WhatsApp**: a flyer is an image kept in `YSA.Photos` (the page shrinks it to 1600 px JPEG first). On an approved event, **Compartir por WhatsApp** opens the phone's share sheet with the flyer and the details (in Spanish, with a link to the calendar); the person picks WhatsApp and the groups. Without file sharing (a computer), it opens `wa.me` with the text, and **Descargar flyer** saves the image to attach it. WhatsApp offers no way for a site to post into groups by itself, so nothing is sent from the server.

### Bishopric messages

The **Mensajes** tab (`public/messages.js`, API `/api/bishopric-messages`, table `YSA.BishopricMessages`, proxy `YSBM`, `BishopricMessagesFacade`, migration `20261225_1600_AddYSA_BishopricMessages`) is where the bishopric writes messages to the whole ward: a Christmas message, an Easter message, a thought for the week.

- **Writing** (SuperAdmin only): **+ Mensaje** opens the editor: a title (it is also the title of the link's preview card), the message and an optional signature (empty: "El obispado del Barrio YSA 14"). The message is Markdown, with a toolbar so nobody has to type symbols: **T1 / T2 / T3** (headings), **B**, *I*, bulleted and numbered lists, quotes (for a scripture), links, a divider, and **😊 Emoji** with a few dozen emoji for holidays and faith (the phone keyboard's emoji work too). The preview shows it **En la app** and **En WhatsApp**. On a phone, **Escribir** and **Vista previa** switch between the two. `public/markdown.js` renders it: it escapes all text and only builds headings, paragraphs, lists, quotes, rules, bold, italics and http(s) links, so typed HTML stays text.
- **Spanish and English** (migration `20261225_1800_AlterYSA_BishopricMessagesEnglish`, columns `TitleEn`, `BodyEn`): the editor's **Español / English** switch writes the same message in each language. Spanish is required; English is optional, but needs both a title and a text (the API refuses one without the other). Members read the version of the app's language, with a switch. The link opens in Spanish, with a switch; `?lang=en` opens it in English (its preview card too). **Enviar** picks **Español**, **English** or **Los dos** (Spanish first, then English, one link) for WhatsApp, the text message and email.
- **Who it's from**: the heading above the title follows the signature. Signed by the bishop ("El Obispo", "Bishop Sosa"), the app, the link's page, its preview card (`public/brand/mensaje-obispo-og.jpg`) and the text message say "Mensaje del obispo" / "Message from the bishop"; any other signature (or none) says "Mensaje del obispado".
- **Draft or published**: **Guardar borrador** keeps it for the bishopric only. **Publicar** makes it visible to everyone signed in, in the tab, and turns on its link. **Volver a borrador** takes it back (the link stops working too).
- **The link**: each published message has its own link, `https://ysa14.nuvol9.com/mensaje/{key}`, which anyone can open without signing in (`public/mensaje.html`, filled in by the Worker's `mensajePage`). Pasted in WhatsApp or a text message, it shows a preview card with the crest (`public/brand/mensaje-obispado-og.jpg`), the message's title and "Mensaje del obispado del Barrio YSA 14" with its first words. The page has **Compartir**, **Abrir en la app** (`/app#messages/{key}`) and **Imprimir**. The key is random and is not the row's id; **Nuevo enlace** replaces it, so an old link stops working. A draft, a deleted message or an old key answers "Este mensaje ya no está disponible".
- **Sending** (**Enviar**): nothing is sent from the server; it opens the bishopric's own apps, and records how it went out (`SentVia`, `SentDate`). Sending a draft publishes it first, so its link works.
  - **WhatsApp**: the **whole message**, in WhatsApp's own formatting (headings and **bold** as `*bold*`, *italics* as `_italics_`, quotes as `>`), signed, with the link at the end. On a phone it opens the share sheet, so the bishopric picks the ward's groups; on a computer `wa.me`, or **Copiar el texto para WhatsApp** to paste into a group.
  - **Mensaje de texto**: one short line with the link ("Mensaje de Navidad: mensaje del obispado del Barrio YSA 14 https://…"), since texting services charge per 160 characters (70 with accents) for each person. **Abrir Mensajes** opens the phone's Messages app with it; **Copiar los N números** copies the members' phones from Miembros.
  - **Correo**: opens the mail app with the whole message as plain text and every member's email from Miembros in **BCC** (`GET /api/bishopric-messages/recipients`, SuperAdmin only), so nobody sees the others' addresses. **Copiar los N correos** and **Copiar el texto** are there for mail apps that cut long `mailto:` links.
- **Who sees what** (the API filters): the bishopric sees everything, drafts too. Everyone else signed in sees only published messages, without who published them or how they were sent. The public link shows only the title, the message, the signature and the date.
- **Turning it on**: the public link uses the same key as `/cita` (`PUBLIC_KEY` on the Worker, `Booking__PublicKey` on the API), already set in production. Deploy the migration, then the API, then the Worker.

### Current address vs LCR

The member's address in **Miembros** is the current one, the one to trust. LCR's address is often out of date, so it
is kept apart on the member (`YSA.Members.LcrAddress*`, migration `20261226_1900_AlterYSA_MembersLcrAddress`):
`Import-LcrReports.ps1` writes each report row's address there (and still fills the current address only when the
member has none). Only the bishopric and the secretaries see it:

- **Miembros > 📍 Direcciones vs LCR** lists the members whose current address is not LCR's (case, accents,
  punctuation and the usual abbreviations such as "North Main Street" / "N Main St" do not count). Change it in LCR,
  then tap **Ya actualizado en LCR**: LCR's address becomes the current one until the next LCR reports say otherwise.
- Each member's address shows when, who and how it was last confirmed: typed in Miembros (`staff`), the new address
  from /cita applied with "Actualizar en Miembros" (`cita`), or "Confirmar dirección" when the member said on /cita it
  has not changed (`cita-same`). API: `POST /api/members/{id}/address-confirmed` `{how}` and
  `POST /api/members/{id}/lcr-updated`.

### Callings board: Sin respuesta (Unresponsive), the flag and each card's history

The **Llamamientos** board moves a calling through Propuesto, Aprobado (por extender), Extendido, Aceptado, Sostenido and Apartado. Beside them, with a dashed border, is **Sin respuesta** (*Unresponsive*, stage `noreply`, migration `20261227_1600_AlterYSA_CallingsNoReply`): people the bishopric can not reach or who do not answer. It is not a step: the arrows never move a card into it and it has no Completar. On an agenda, a callings item's "Del tablero" lists these people under their own heading when there are any.

- **The flag** (migration `20261227_1700_AddYSA_CallingHistory`, `YSA.Callings.IsUnresponsive`, `UnresponsiveDate`): **🔕 Sin respuesta** on a card marks the person as unresponsive while the card stays in its column (a 🔕 tag with the date; **✕** takes it off; the card's dialog has the same box). A flagged card gets **Pasar a «Sin respuesta»**. Moving a card into the bucket flags it too; **←** from the bucket takes it back to Aprobado, por extender and clears the flag. A page that sends no flag keeps it as it was.
- **History** (`YSA.CallingHistory`, `GET /api/callings/{id}/history`, SuperAdmin and Admin): the API records each card's creation, every stage change (from and to), flag and unflag, completion, release, reopening and deletion, with who did it (their email, shown as their name on the access list). **Historial** at the bottom of the card's dialog lists them. Cards from before 27 Dec 2026 have no recorded changes: the history shows when they were created (from the card itself, with who only when the app knew who was signed in, from 7 Dec 2026 on) and says older changes were not recorded.

### Sync with LCR (callings) and the sync history

**Llamamientos → Sincronizar con LCR** (`public/lcr-sync.js`, view `#lcrsync`, SuperAdmin and Admin only, like the callings board) keeps the app's current callings in step with LCR (Leader and Clerk Resources). LCR has no export for its callings, so the page reads the page itself:

1. **Copy the LCR page**: open [Callings by Organization](https://lcr.churchofjesuschrist.org/mlt/orgs?lang=eng) in LCR, in English, press Ctrl+A and Ctrl+C, and paste it into the box. **Comparar** reads it (organization, group, calling, person, sustained date) in the browser; LCR's text never goes to the server.
2. **Callings LCR has and the catalog does not** (mostly custom callings: co-chairs, committees) are settled first, one line each: **Agregar al catálogo en** a group (the page suggests the one with LCR's group or organization name, else *Otros llamamientos*), **Es…** an existing catalog calling (its English name becomes LCR's name, so the next sync matches it by itself; offered first when LCR's name ends with the catalog's, such as "Ward Temple and Family History Consultant"), or **Ignorar** (remembered in that browser). Priests Quorum President (the bishop) and the bishopric listed again under the Aaronic Priesthood are skipped.
3. **The changes**, each with a checkbox: **add** as serving (a done calling, set apart, *since* the sustained date) whoever LCR shows in a calling and the app does not; **mark done** a board card in progress for that same person and calling; fill an empty **since** date; raise a calling's **seats** when LCR has more people in it; **release** whoever the app shows serving in a calling LCR tracks but LCR no longer shows. Callings that exist only in the app (no LCR calling has their name, such as Wyoming Trek 2027 or Missionary Mentor) are never touched, and cards still in progress on the board stay as they are.
4. **Aplicar** saves the checked changes through the same API as the board, and records them in the sync history.

People are matched to Members the way `Import-LcrReports.ps1` does it: the full name; then every word LCR shows inside the member's given names and surnames (LCR's callings page often shortens names); then the preferred name. When several members fit, the line asks which one; when none does, the calling keeps only the name.

**The sync history** (`YSA.SyncRuns`, proxy `YSSR`, and its child `YSA.SyncChanges`; migration `20261226_1600_AddYSA_SyncHistory`; API `/api/sync-runs`, `SyncHistoryFacade`, policy `CallingsAdmin`) shows, under the same screen, every sync: where it came from, who ran it and when, how many changes of each kind, and with **Ver** each change: who, which calling or field, and from what to what. Sources:

- `lcr-callings`: the screen above (catalog callings added or renamed, seats, callings added, marked done, dated or released).
- `roster` and `lcr-members`: `Import-Roster.ps1` writes its own run in the same transaction as the import: every member added, and every member whose names, gender or age changed or whose empty phone, email, preferred name, birth date or address it filled, with the old and new values, and every active member the file does not have (*No está en el reporte*: left active, to review). `-SyncSource lcr-members` names the run for `Import-LcrReports.ps1`; `-SyncNotes` adds a note (never member data). `-WhatIf` records nothing, and before the migration is deployed the script runs as before.

A run is written once and never changed. It names members, so only SuperAdmin and Admin read it.

### Missionary Mentorship Program (PMM)

The **Programa de Mentoría Misional** (Missionary Mentorship Program): returned missionaries (**mentors**) help potential missionaries (**PMs**, often new members) prepare for a mission, and **external managers** (EMs) from Llamados a Servir (Called to Serve) support the mentors' groups. API `/api/mentorship` (`MentorshipFacade`), tables `YSA.MentorshipPeople` (proxy `YSMP`), `YSA.MentorshipGoals` (`YSMG`), `YSA.MentorshipCheckIns` (`YSMK`) and `YSA.MentorshipPosts` (`YSMS`), migration `20261214_1500_AddYSA_Mentorship`.

- **Enrolling and pairing** (bishopric only): in **Mentoría** (`public/mentorship.js`), **+ Persona** adds a manager, a mentor or a PM: a ward member (name, email, phone and gender come from Miembros) or anyone by name and email. A PM gets a mentor, and **a mentor only has PMs of their own gender** (the API refuses anything else; a mentor with PMs can not change gender or leave until they are moved). One mentor can have several PMs. A mentor's group gets a manager. **Enviar invitación** emails the NOAH sign-in invitation to the person's email, so external managers get an account without being on the access list. A PM who is a member goes on **Futuros misioneros** (a row is added at "Interesado" if they have none), with their mentor as who helps them prepare; the tab shows their stage there.
- **Who sees what** (the API filters; the pages only show what comes back): the bishopric sees and changes everything. The ward mission leader (**Líder misional (ve Mentoría)** in Accesos) sees the Mentoría tab and everything in it, read only. A **PM** sees themselves, their mentor and their mentor's manager, their own goals and their group's posts. A **mentor** sees themselves, their PMs and their manager, sets their PMs' goals and shares with their group. A **manager** sees the groups they are over (mentors and their PMs), sets goals for both, and shares with those groups. Nobody but the bishopric and the mission leader sees the bishopric's notes about a person or their stage on Futuros misioneros.
- **Goals**: title, kind (scriptures, Preach My Gospel, prayer, temple, church and callings, health, mission papers, service, other), details, target date, status (in progress, done, dropped). Whoever sees a goal (the PM included) records progress on it (**Registrar avance**: a dated note, and optionally marking it done); only the mentor, the manager or the bishopric set, change or delete it.
- **Individual ministering plan** (*Plan de Ministración Individual*, the Utah Area missionary brigades' paper form; migration `20261227_1500_AddYSA_MentorshipPlans`, table `YSA.MentorshipPlans`, proxy `YSMI`, API `GET`/`PUT /api/mentorship/plans/{personId}`, dialog `public/ministering-plan.js`): one per PM, opened with **Plan de ministración** next to the PM in the PMM app's **Metas** tab, or from the PM's card in Mentoría. It has the ward and stake; the *Ministrar, nutrir e invitar* steps, each dated when checked (visited and invited, parents/youth interviewed, ministering brothers assigned, invited to the missionary brigade, enrolled in mission and temple prep); *Ayudar al joven a progresar*, a status (good, in progress, needs help) and a note for each item of the spiritual, financial, emotional, social and physical areas; and the four written answers (biggest challenge, other personal and family challenges, the ministering plan for them and their family, family goals). The PM's mentor, their manager and the bishopric see and change it. The mission leader reads it without the **private** items (emotional health, anxiety or depression, illnesses being treated). The PM never sees it. **Worthiness is not kept**: the form leaves it to bishops and stake presidents. The weekly goals that reach the PM on WhatsApp are still the program goals.
- **Sharing**: mentors, managers and the bishopric share thoughts, scriptures (with the reference), videos (an `https` link) and pictures (stored in `YSA.Photos`, served at `/api/mentorship/photos/{id}` only to whoever sees the post) with a group. The app keeps them, and **Compartir por WhatsApp** opens the phone's share sheet with the text and the picture, so the person picks the group's WhatsApp chat (on a computer, `wa.me`). WhatsApp offers no way for a site to post into a group by itself, so posts are never sent from the server and cost nothing.
- **The PMM app** (`/pmm`: `public/pmm.html`, `pmm.js`, `pmm.webmanifest`): its own installable app (scope `/pmm`, its own icon on the phone), with the same NOAH sign-in as the bishopric tool. Tabs: **Metas**, **Compartido**, **Mi grupo** (contacts with a WhatsApp link). Spanish and English. It only calls `/api/mentorship`, never `/api/me`, so its users do not show up as access requests in Accesos. The bishopric and the mission leader can open it too (**Abrir la app PMM**) and see every group.
- **Weekly WhatsApp reminders** (migration `20261214_2000_AddYSA_MentorshipReminders`): every Monday at 15:00 UTC (8 AM in Denver in winter, 9 AM in summer) the Worker's cron (`wrangler.toml` `[triggers]`, `scheduled()` in `src/worker.js`) calls `POST /api/jobs/mentorship-reminders` with the job key. The API (`MentorshipReminders` in `Ysa14.Business/Services/WhatsApp.cs`) sends each PM and mentor who **agreed** a WhatsApp template with their first name, how many goals they have and the goals themselves (up to six, the rest counted as "y N más"): first the ones the bishop keeps for them in **Citas** (the member's **Metas** box, `YSA.MemberNotes` kind `goals`, one goal a line, when the person is a ward member), then their program goals in progress, without repeating one that is in both. They go only to the person's own phone, from the ward's WhatsApp business number through Meta's WhatsApp Cloud API (`WhatsAppCloudSender`). Nobody gets one until they agree: the person turns it on in the PMM app (**Mi grupo** → **Recordatorio semanal por WhatsApp**, with their number), or the bishopric checks it in the person's form with their permission. Nobody is reminded twice in 6 days; someone with no goals (in Citas or in progress in the program) or no valid number gets nothing. The bishopric sees on each person whether it is on and how the last one went (sent, no valid number, no goals in progress, or WhatsApp's error), and **Enviar recordatorio ahora** sends one right away to check it reaches them. Managers have no goals, so they get no reminders. Cost: Meta charges per utility message (about $0.0034 each in the US in December 2026), so a few dozen people a week cost well under $1 a month.

#### Mission papers (Papeles misionales)

Future missionaries (PMs) track their paperwork, pick a doctor and a dentist for their physical and dental exams, and
review them afterwards; the doctor or dentist uploads the completed form to the PM's profile and the clerks collect it.
Migration `20261228_2200_AddYSA_MissionPapers` (wrapper `Deploy_20261228_2200_YSA_MissionPapers.ps1`): tables
`YSA.MedicalProviders` (`YSMD`), `YSA.MedicalPractices` (`YSMO`), `YSA.MissionPapers` (`YSMR`), `YSA.MedicalForms`
(`YSMF`) and `YSA.MedicalProviderReviews` (`YSMV`). API `/api/mission-papers` (`MissionPapersFacade`), page
`public/mission-papers.js`: the **Papeles** tab of the PMM app, and the **Papeles** tab of the bishopric tool for the
bishopric, the clerks and the mission leader.

- **Doctors and dentists sign up** at `https://ysa14.nuvol9.com/proveedor` (`public/proveedor.html`, no sign-in; the
  Worker forwards `POST /proveedor/api` to `/api/public/proveedores` with `PUBLIC_KEY`, like `/cita`): doctor or dentist,
  name, credentials, license number and state, email, phone, languages, a note, and **one to six practices** (offices).
  The page says the same whether or not that email had already signed up. The bishopric and the clerks can also add one
  with **+ Médico o dentista** (Papeles → Médicos y dentistas), and copy the sign-up page's link from there.
- **The bishopric approves each one** (only a SuperAdmin): until then PMs do not see them. **Aprobar e invitar** emails
  the NOAH sign-in invitation; **No aprobar** (with a note) or **Quitar** also clears them as anyone's pick. A provider who
  is not on the access list is role `None` in the bishopric tool (never a Member) and only uses the PMM app.
- **The PM picks** an approved doctor and dentist, and the practice they will go to, seeing each one's stars, reviews,
  languages and offices. Their mentor and manager, the bishopric and the clerks can pick for them too.
- **The paperwork steps**, each with a date and a note: account and recommendation in the missionary portal, physical
  exam, dental exam, immunizations, photo, passport or ID, interviews with the bishop and the stake president,
  recommendation submitted, call received. The PM, their mentor and manager, the bishopric and the clerks change them;
  the mission leader reads them. An uploaded physical or dental form dates its step.
- **The forms**: the bishopric or the clerks upload the **blank** physical and dental forms (Papeles → Formularios en
  blanco); everyone in the program, providers included, downloads them. The provider sees **only the PMs who picked
  them** (name and email, not the rest of their papers) and uploads the completed form of their kind (a doctor the
  physical, a dentist the dental): a PDF, or a JPEG or PNG photo of the paper, up to 10 MB, stored in the database.
  **Only the bishopric, the clerks, the PM and the provider who uploaded it open a completed form**; mentors, managers
  and the mission leader only see that it arrived. A clerk's or the bishopric's first download marks it **Recogido**
  (who and when); a provider can remove their own upload until then.
- **Invoices**: the doctor or dentist a PM picked can also upload their **invoice** (Factura) to that PM's profile, the
  same way as a form (migration `20261229_1300_AlterYSA_MedicalFormsInvoice`, `Kind` `invoice` in `YSA.MedicalForms`).
  **Only the bishopric, the clerks and the provider who uploaded it see an invoice**: the PM, their mentor and manager
  and the mission leader do not even see that it exists. It does not date a step of the papers.
- **Reviews**: a PM rates a provider they picked (1 to 5 stars and a comment), one each, and can change or delete it.
  Others see reviews without the author; the bishopric and the clerks see who wrote it, and the bishopric can hide one.
- **Turning it on**: deploy the migration (Dev, then Prod after the merge), then the API, then the Worker (`/proveedor`
  is new in `run_worker_first`). `PUBLIC_KEY` and the NOAH invitation settings are already set in production.

#### WhatsApp reminders: setting them up

Until the API's WhatsApp settings are set, the switch does not show in the PMM app; until the job key is set on both the API and the Worker, the Monday run does nothing.

1. **Meta business and app.** In [Meta for Developers](https://developers.facebook.com/apps), create an app of type **Business** in the ward's Meta business portfolio and add the **WhatsApp** product. That creates a WhatsApp Business Account. Without business verification Meta lets a new number message up to 250 people a day, which is enough for the ward.
2. **The phone number.** In WhatsApp Manager, **Phone numbers** → **Add phone number**: a number that is **not** on the regular WhatsApp or WhatsApp Business apps (or delete it from the app first). Verify it by SMS or call. Use a display name like *Barrio YSA 14 PMM* (Meta reviews it). Copy its **Phone number ID**.
3. **Payment.** WhatsApp Manager → **Settings** → **Payment methods**: add a card. Messages are refused without one.
4. **The template.** WhatsApp Manager → **Message templates** → **Create template**: category **Utility**, name `pmm_recordatorio_semanal`, language **Spanish (es)**. Body:

   > Hola {{1}}, este es tu recordatorio semanal del Programa de Mentoría Misional. Tienes {{2}} meta(s) en curso: {{3}}. Abre la app PMM para registrar tu avance de esta semana.

   Add a **Visit website** button *Abrir la app PMM* → `https://ysa14.nuvol9.com/pmm`. Sample values: `Ana`, `2`, `Leer el Libro de Mormón; Ir al templo`. Wait until it is **Approved** (minutes to a day). Another name or language: set `WhatsApp__ReminderTemplate` / `WhatsApp__TemplateLanguage`.
5. **A permanent token.** Business settings → **Users** → **System users** → add one (Admin), **Assign assets**: the app (full control) and the WhatsApp account (full control). **Generate token** for the app, expiry **Never**, permissions `whatsapp_business_messaging` and `whatsapp_business_management`.
6. **The API (IIS app pool variables, never in appsettings):** `WhatsApp__AccessToken` (the token), `WhatsApp__PhoneNumberId`, and `Jobs__Key` (a long random string). Restart the app pool.
7. **The Worker:** `npx wrangler secret put JOB_KEY` with the same value as `Jobs__Key`, then `npx wrangler deploy` (that also registers the Monday cron).
8. **Check:** turn it on for yourself in the PMM app with a goal in progress (or goals in your Citas goals box), then **Enviar recordatorio ahora** on your row in Mentoría. If WhatsApp refuses, the reason shows there (for example `(132001) Template name does not exist in the translation` while the template is not approved yet).
9. **Citas reminders (two more templates).** The green **Recordatorio por WhatsApp** in an appointment sends from the same number once its templates are approved. Create both as category **Utility**, language **Spanish (es)**:
   - `cita_recordatorio`, body:

     > Hola, {{1}}.<br><br>Te recordamos tu cita {{2}} el {{3}}<br><br>Si no puedes llegar, avísanos por favor para darle el espacio a alguien más. ¡Gracias!<br><br>Secretaría del Barrio YSA 14

     Sample values: `Ana`, `con el obispo`, `martes 15 de diciembre a las 7:45 p. m.`
   - `cita_recordatorio_metas` (the bishop's, with the member's goals), body:

     > Hola, {{1}}.<br><br>Te recordamos tu cita {{2}} el {{3}}<br><br>Tus metas: {{4}}<br><br>Si no puedes llegar, avísanos por favor para darle el espacio a alguien más. ¡Gracias!<br><br>Secretaría del Barrio YSA 14

     Sample values as above and `Leer el Libro de Mormón; Ir al templo`.

   (Blank lines between paragraphs; no period after {{3}}, which already ends in "p. m.".) Both were submitted for review on Dec 15, 2026. Other names: `WhatsApp__AppointmentTemplate` / `WhatsApp__AppointmentGoalsTemplate`. Until they are approved, the button tells why WhatsApp refused and turns into **Abrir en WhatsApp**, which opens `wa.me` as before.

### Texts to memorize

The **Memorizar** tab (`public/memorize.js`) holds texts the ward learns by heart: Efesios 6:10–17 (the ward's motto, "La armadura de Dios") and José Smith's "El estandarte de la verdad". Everyone signed in sees it, Members included. Each text is in Spanish and English and follows the page's language; "Ver en inglés" shows the other one.

- **Leer**, **Primeras letras** (each word becomes its first letter) and **De memoria** (lines hidden; tap one to see it) to practice.
- **Proyectar** opens the text full screen for a projector: navy background, large text sized to fill the screen. Keys (a presentation clicker works): → / PageDown / space or a click shows the next hidden line, then the next text; ← goes back; 1 2 3 change the mode; L changes the language; Esc exits.

To add a text, add one entry to `DOCS` at the top of `public/memorize.js` (title, source and lines in `es` and `en`). There is no database or API behind it.

### Talk topics

In **Discursos → Temas**, Leaders, Admins and SuperAdmins keep a list of talk topics (`YSA.TalkTopics`, API `/api/topics`): a title and a description written in Markdown (headings, bold, italics, lists, quotes, rules, `[text](url)` and bare `https://…` links, which open with a click). The page's own small renderer (`md()` in `index.html`) escapes all text and only builds those tags, so typed HTML stays text and only http(s) links are allowed. Long descriptions show in a scrolling box. A talk gets a topic from the list in its dialog (`YSA.Talks.TalkTopicId`; the title is also kept in `Topic`, which the program and history show). **Enviar por WhatsApp** in the talk dialog saves the talk and opens `wa.me` with the invitation, the topic and its description (Markdown turned into WhatsApp's *bold* and _italics_), in Spanish, to the member's phone from Miembros (without a phone, WhatsApp asks which contact). Nothing is sent from the server.

### Confirmed talks

A talk's status is **Asignado** (asked), **Confirmado** (the speaker said yes), **Dado** or **No aceptó**. Choosing **Confirmado** in the talk dialog also asks **Orden en el programa**: **Primer discurso** or **Segundo discurso** (`YSA.Talks.Part` = `first` or `second`; prayers keep `opening` and `closing`). The page and the API refuse a confirmed talk without it, and only one person can be confirmed for each place on a Sunday (`UX_Talks_ConfirmedPart`).

Once confirmed, the speaker goes into that Sunday's **Programa** by themselves: the first confirmed talk into the first talk row (talk or youth speaker), the second into the second one, adding a talk row if the program has fewer. If the speaker was in the other place before, they are taken out of it. This happens when the talk is saved (if that Sunday's program exists and is not approved; an approved one is the bishopric's to change), when **+ Programa** creates the program or its date is changed to that Sunday, and with **Traer de Discursos**. The WhatsApp invitation says "el primer discurso" or "el segundo discurso".

### Appointments with the bishop

The **Citas** tab is for SuperAdmins and Admins only (the bishopric, clerks and secretaries; not Leaders, since the list says who meets the bishop and why), and for a counselor who receives appointments (only their own; see below). API: `/api/appointments` (`YSA.Appointments`, proxy `YSAP`), `/api/appointment-reasons` (`YSA.AppointmentReasons`) and `/api/appointment-schedule` (`YSA.AppointmentHours` and `YSA.AppointmentDays`), behind the `Appointments` policy (`Roles.AppointmentEditors`).

- **Próximas**: the next weeks' appointment days, each with who comes, at what time, for how long and why, and the free time left. **+ Cita** books someone (a member from Miembros or any name), proposes the first free time and the reason's usual length, and warns when the time is outside the day's hours or overlaps someone. **Recordatorio por WhatsApp** saves and sends the day and time in Spanish (never the reason) straight from the ward's WhatsApp number through the Cloud API (`POST /api/appointments/{id}/whatsapp`, template `cita_recordatorio`), to the phone typed on the appointment or else the member's phone in Miembros, without opening WhatsApp. The bishop also sees **Incluir sus metas** when the member has goals: then the member's goals go with it, one line joined by "; " (template `cita_recordatorio_metas`); secretaries and counselors never send goals. If WhatsApp is not set up on the API, the number is missing or WhatsApp refuses it, the dialog says why and the button becomes **Abrir en WhatsApp**, which opens `wa.me` with the same message, as before. **Imprimir** prints the list for the bishop.
- **☎ Confirmó**: the secretaries call each person before the appointment; when the person says they are coming, this button (on the cita in Próximas, or the box in the Citas dialog) marks it confirmed (`YSA.Appointments.ConfirmedAt`, `ConfirmedByUserId`). The bishop sees a green **✓ Confirmó** tag on the cita, in the printed list and in his notes; holding the mouse on the tag says who marked it and when. Changing the date or time takes the mark off, since the person confirmed the old time.
- **📝 Pedir el motivo** (ask for the reason): in the Citas dialog, **WhatsApp**, **Mensaje** or **Correo** saves the appointment and opens a message (in Spanish, from the secretary's own phone or email) to the phone or email typed on the appointment, or else the member's in Miembros. It has the person's private link (`/cita?t=...`), where they pick what the appointment is for from a drop-down of the reasons marked public; if they pick **Otro** they must write it in their own words (up to 500 characters). Their answer sets the appointment's reason and shows in the dialog (**La persona dijo para qué es**, with when), under the name in Próximas (📝) and in the printed list (`YSA.Appointments.ReasonDetail`, `ReasonAnsweredAt`; migration `20261221_1400_AddYSA_AppointmentReasonAnswer`, API `POST /api/public/citas/{token}/reason`). The length the secretaries booked does not change. They can change it again until the day of the appointment, unless the bishopric gave a reason that is not public (like a calling interview), which stays theirs. Every appointment now gets its link when saved (before, only those with a phone or email). If the dialog is open while the person answers, saving it puts back the reason it shows, so reopen it first.
- **Hno. / Hna.**: a small badge before each person's name (blue **Hno.** for a brother, pink **Hna.** for a sister) in Próximas, Solicitudes, Historial and the printed list, so the bishop knows who is coming. It comes from the member's gender in `YSA.Members.Gender` (filled by the roster import; `M`/`F`, `Male`/`Female`, `Masculino`/`Femenino` and `Hombre`/`Mujer` are understood). A member without it, or a name that is not on the roster, shows no badge; set it in the member's dialog in Miembros (**Hermano o hermana**).
- **Horario**: the usual weekly hours (seeded: Sunday 11:00-13:00, Tuesday and Thursday 19:30-21:30) and one-day changes: other hours (Sunday from 10:00), an extra day, or no appointments that day. "Horario de este día" on a day does the same.
- **Blocking a day** (Sin citas este día): in "Horario de este día" (or **+ Cambio de un día**), checking **Sin citas este día** lists the appointments still on that date (requested, proposed or scheduled). The bishop's are checked, a counselor's are not; saving cancels the checked ones (`PUT /api/appointment-schedule/days/{date}` with `cancel: [ids]`, in the same save) and adds "Cancelada: día sin citas (note)" to their notes. Nobody is messaged automatically: each cancelled one waits in **Solicitudes › Por avisar** (however it was booked), where **Avisar por WhatsApp / mensaje / correo** opens a message saying there are no interviews that day and linking to `/cita` to pick another time, sent to the appointment's phone or email or else the member's in Miembros. On the public page the blocked date shows as **Sin citas** with a line naming it (the day's note is never shown), a request for it is refused, and the person's link says the appointment was cancelled because of it.
- **Motivos**: the reasons, kept like the calling catalog (Spanish and English names, usual length, order, active). Seeded: temple recommend interview, follow-up visit, counseling, tithing declaration, calling interview, other.
- **Historial**: past appointments, with search and dates.

### Members ask for a cita (public page)

**https://ysa14.nuvol9.com/cita** (`public/cita.html`) lets anyone with the link or the QR code ask for an appointment, without signing in. It shows only the bishop's free times (never who comes or why) and the reasons marked public (`YSA.AppointmentReasons.IsPublic`; "Entrevista para un llamamiento" is not). The person picks the reason, day and time and leaves a name, phone or email, and how to be told (WhatsApp, text message or email). The request holds its time with status `requested`, and the person gets a private link (`/cita?t=...`) to see it, accept another time, or cancel.

**Phone, email and address** (migration `20261226_1700_AddYSA_AppointmentAddressCheck`): the request needs both a phone and an email, whichever way the person wants to be told (the page and the API refuse it without them). It also asks **¿Tenemos tu dirección actual?**: *Sí, no me he mudado* (`YSA.Appointments.AddressCurrent` = 1) or *Me mudé o no estoy seguro*, which asks for the street and city (at least), unit, state and postal code (`AddressCurrent` = 0, `NewAddressStreet1` … `NewAddressPostalCode`). The page is public and does not know who is typing, so it never shows the address on file and never changes `YSA.Members`. The secretaries see the new address in the Cita dialog (and 📍 in Próximas), next to the one in Miembros, and **Actualizar en Miembros** puts it on the member picked in Persona.

**Photo in the Cita dialog**: under Persona, the member's photo, with **Subir foto** / **Cambiar foto** / **Quitar foto** for the bishopric and the secretaries (as in Miembros: it is the member's photo and is saved on the member right away), so a member without a photo gets one when they come.

In Citas, **Solicitudes** lists what waits: **Confirmar y avisar**, **Proponer otra hora…** (status `proposed`; the person accepts it from the link) and **Rechazar y avisar**. Each button saves the status and opens the message in the person's channel (`wa.me`, `sms:` or `mailto:`), sent from the ward's own phone or email, never with the reason. **Enlace y QR** shares the link and prints a poster with the QR code (`public/brand/cita-qr.png`, with the ward's crest).

How it is wired: the Worker serves `/cita` and forwards only its calls (`/cita/api/*`) to the API's `/api/public/citas` (`PublicBookingFacade`, `[AllowAnonymous]`), with a shared key. The API answers 404 without the key, limits each visitor (60 reads a minute, 5 requests an hour), allows two waiting requests per phone or email, and links a request to a member only when exactly one member has that phone or email.

To turn it on (once):
1. Worker secret: `npx wrangler secret put PUBLIC_KEY` (a long random value). (The Worker also sends `ACCESS_CLIENT_ID` / `ACCESS_CLIENT_SECRET` as Cloudflare Access service token headers when they are set; nothing checks them now that Access is gone, and they are harmless.)
2. API: IIS app pool variable `Booking__PublicKey` with the same value as `PUBLIC_KEY`, then recycle. Optional: `Booking__Weeks` (4), `Booking__MinDaysAhead` (1), `Booking__MaxDaysAhead` (35), `Booking__MaxOpenPerContact` (2), `Booking__MaxPending` (40).

Without the key the page says there are no free times, and nothing else changes.

### Citas with the counselors

In **Accesos**, a SuperAdmin marks who is the **Primer consejero** and the **Segundo consejero** ("Recibe citas", `YSA.AppUsers.AppointmentHost` = `counselor1` or `counselor2`; one person each, only SuperAdmin, Admin or Leader). In the Citas dialog the secretaries then pick **Con**: the bishop (the default) or a counselor (`YSA.Appointments.HostUserId`). Próximas and Historial can be filtered by who receives the person, and the WhatsApp messages say "con el hermano ...".

A counselor sees the tab as **Mis citas**: only the appointments given to them (the API filters them, and refuses to change or delete anyone else's), and what they add stays theirs. The bishop (`CanReadNotes`) and the secretaries (Admin) still see every appointment. Only the bishop's own appointments take his free time, so a counselor's never closes a time on the public page.

The integration tests give the counselor codes to test users for a moment and put the real ones back at the end.

### The bishop's private notes

The **Notas** tab, and the private box in the Citas dialog, show only for a SuperAdmin whose `YSA.AppUsers.CanReadNotes` is 1 (the bishop). Secretaries, counselors, Leaders and Members never get them: `/api/notes` (`YSA.MemberNotes`, proxy `YSMN`, `MemberNotesFacade`) answers 403 to anyone else, and `/api/me` says `notes: true` only for the bishop.

- **Información personal** (`Kind = 'profile'`): one per member, not tied to an appointment. It saves itself as he types.
- **Notas** (`Kind = 'note'`): dated notes on a member, outside appointments.
- **Notas del obispo (privadas)** (`Kind = 'appointment'`): one per appointment, written in the Citas dialog during the appointment. The API ties it to the appointment's member, so the member's page in Notas shows it with the appointment's date, time and reason. The Citas dialog's other box is now "Notas para la secretaría", which everyone with Citas sees.
- **Metas** (`Kind = 'goals'`): one per member, the member's personal goals. The bishop keeps them in the Citas dialog (under the private notes, following the member picked in "Persona") and on the member's page in Notas (it saves itself), so they carry across all of that member's appointments. Besides the bishop, **only the member** reads them: in a read-only **Mis metas** tab (`GET /api/my-goals`) that appears for whoever signs in with the email the goals are shared with. That email (`YSA.MemberNotes.ShareEmail`) is taken from the member's email in Miembros each time the bishop saves the goals, and shown under the box; the page never sends it. So a secretary who changes a member's email in Miembros can not read that member's goals with it: the bishop sees the new email and the goals follow it only when the bishop saves them again. A member without an email in Miembros does not see them yet. The **counselors** (every SuperAdmin) read every member's goals too, never the other notes: `GET /api/member-goals` (read only), shown in the Citas dialog under the member picked in "Persona". Only the bishop changes them. Secretaries and Leaders never get them.
- **📝 Después de la cita** (after the appointment): a quick form for right after an appointment, on each appointment card from its day on (not on cancelled, declined or still-requested ones) and in the Citas dialog. It has four boxes and saves each one where it belongs: **Notas** and **Confesiones** go to the appointment's private note (the bishop only; confessions under a `## Confesiones` heading, the same heading the Markdown sync keeps in the private note), **Metas** to the member's goals, and **Seguimiento** to the member's follow up (the bishop and the counselors). A counselor sees the goals read only and the follow up; never the notes or confessions. It can mark the appointment **Atendida**. Nothing is recorded and nothing goes through AI: the Church's General Handbook asks that interviews not be recorded and that confidential member information not go into AI tools the Church does not manage.
- Members has a **Notas del obispo** button on each member, for the bishop only. On a phone he can dictate with the keyboard microphone.
- **Notes kept in Markdown files** are synced into the app with `Database/Scripts/import/Sync-MemberNotes.ps1`, one way, as often as the bishop likes (see [Syncing the bishop's Markdown notes](#syncing-the-bishops-markdown-notes)).
- **Who may grant it**: only someone who already has it, and only to a SuperAdmin (the Accesos tab shows the checkbox to him alone). Nobody without it can change the role of, or remove, someone who has it. The first grant is a script: `Database/Scripts/admin/Set-NotesAccess.ps1 -Email <email> -Environment Dev|Prod`.

### Syncing the bishop's Markdown notes

The bishop also keeps notes in Markdown files outside this repository (member data: never commit them here), one per member per interview day: `D:\CodeBaseYSA14\YYYYMM\YYYYMMDD\<Full name>.md` (a month folder may start with `_`). Each file has a `#` heading with the name, then sections such as `## Notes`, `## Goals` / `## Metas`, `## Confession`. `Sync-MemberNotes.ps1` (migration `20261223_0300_AddYSA_MemberNotesSource`: `YSA.MemberNotes.SourceFile`, `SourceHash`, `SyncedBodyHash`) loads them, and can run again whenever files are added or changed:

- Each file becomes one **dated note** (`Kind = 'note'`, the day of its folder) on the member's page in Notas: the whole file without the name heading, confessions included. Only the bishop sees it.
- The lines under **Personal Information / Personal Info / Contact Info** are added to the member's **Información personal** (`Kind = 'profile'`, only the bishop) the same way. The member's phone and email in Miembros are not changed.
- The lines under **Goals / Metas** are added to the member's **Metas** when they are not there yet. The sync never removes or rewords a goal; a goal taken out in the app only comes back if that file is edited again.
- Running it again adds new files, updates notes whose file changed, and leaves the rest. A synced note that was **edited in the app** is never overwritten: it is reported as a conflict. Notes written in the app are never touched, and nothing is written back to the files.
- The file name decides the member: the full name, the first name and first surname, or all its words in one member's names, accents and case ignored. Names that fit several members or none are skipped and listed in the report; `_mapping\member-aliases.csv` next to the notes (`Name,Member`: a name, or one file's path ending in `.md`, and the member's `YSME:` proxy or `SKIP`) settles them. The report (`_mapping\sync-report-<Environment>.csv`, next to the notes) has names, so it never goes into this repository.

```powershell
cd Database\Scripts\import
.\Sync-MemberNotes.ps1 -Environment Dev -WhatIf
.\Sync-MemberNotes.ps1 -Environment Dev
.\Sync-MemberNotes.ps1 -Environment Prod -ServerInstance SOLITMDB001 -CredentialName Prod -WhatIf
```

### Where roles live

- **Who has which role**: `YSA.AppUsers.Role`, one row per email, edited in the Accesos tab. `CK_AppUsers_Role` limits it to `SuperAdmin`, `Admin`, `Leader`, `Member`.
- **What each role may do**: in code. API: `Roles` and `ICurrentUser` (`Ysa14.Business/Security/CurrentUser.cs`), the policies in `Extensions/ServiceCollectionExtensions.cs` (`Admin`, `CallingsAdmin`, `Programs`, `Appointments`, `SuperAdmin`; the bishop's notes add the `CanReadNotes` flag on top of `SuperAdmin`) and the checks in the facades. Page: `public/api-client.js` (role flags) and `boot()` in `public/index.html` (which tabs show).
- **Adding a role**: a migration that widens `CK_AppUsers_Role`, the constant and its rights in the API, the label in `public/access-admin.js`, and what the page hides.

## Sign-in

People sign in with the **NOAH identity server** (`https://identity.nuvol9.com`, repository `quadradia/noahidentityserver`), with their email and a password. The Worker (`src/auth.js`) does it as the confidential client `ysa14-web` (authorization code + PKCE + secret):

- Each browser and phone gets its **own** session: an encrypted, HttpOnly cookie that holds that device's refresh token. Signing in on one device never signs out another.
- The access token lasts an hour and the Worker renews it quietly. The refresh token lasts 90 days without opening the app, and a year at most (the `ysa14-web` client's settings at the identity server).
- **Salir** (`/auth/logout`) signs out **this browser only**: it revokes this device's refresh token, clears its cookies and ends the identity server's session in this browser.
- Only members of the ward's tenant (`NOAH_TENANT_ID`) can sign in. People become members by **invitation**: giving someone access in **Accesos** emails them a link to create their password (role `ysa14-member` at the identity server). Their role in the app stays in `YSA.AppUsers`, as before.
- The API accepts the token only with the issuer `Noah:Authority`, audience `ysa14-api`, the ward's tenant and a **verified** email. Then it gives that email its role from `YSA.AppUsers`, as before.

The Worker signs people in with NOAH only when it has `NOAH_AUTHORITY`, `NOAH_CLIENT_ID`, `NOAH_TENANT_ID` (in `wrangler.toml`) and the secrets `NOAH_CLIENT_SECRET` and `SESSION_SECRET`. All are set in production.

### How it was switched on (December 2026)

1. **Identity server**: the `20261209_1945_AddYsa14Clients` migration in `quadradia/noahidentityserver` adds the clients `ysa14-web` and `ysa14-api-identity`, with the secrets `Ysa14WebSecret` and `Ysa14ApiIdentitySecret`.
2. **API** (IIS app pool variables): `Noah__Authority=https://identity.nuvol9.com`, `Noah__TenantId=<the NOAH_TENANT_ID in wrangler.toml>`, `Noah__InviteClientId=ysa14-api-identity`, `Noah__InviteClientSecret=<Ysa14ApiIdentitySecret>`.
3. **Invitations**: **Invitar a todos** in Accesos.
4. **Worker**: `NOAH_CLIENT_SECRET` (`Ysa14WebSecret`) and `SESSION_SECRET` (32+ random characters) as Worker secrets, then `npx wrangler deploy`. Set secrets from a file without a trailing newline (`cmd /c "npx wrangler secret put NAME < file"`); a secret piped from PowerShell gets a newline and the identity server then refuses it.
5. **Cloudflare Zero Trust**: the `ysa14` Access application was deleted. There is no Access application in front of the app or the API now.

`api-ysa14.nuvol9.com` is reachable through the Tunnel without Access. It is protected by the API itself: every route except `/api/public/citas` (which needs the shared key) refuses a request without a valid NOAH token for the ward's tenant.

**To roll back to Cloudflare Access**: recreate the Access application from the settings saved before it was deleted (`Deployments\cloudflare-access-ysa14-app-before-delete-20261210.md` on the deploy PC, not in git). The new application has a new audience tag, so update the API's `Access__Audience` and recycle. Then `npx wrangler secret delete SESSION_SECRET`, and the Worker goes back to Access mode. The API accepts both kinds of token.

### Managing access (the bishopric)

The **Accesos** tab (`public/access-admin.js`, API `/api/app-users`) is only shown to, and only answered for, `SuperAdmin`s. There they add a person by email with a role, change a role, or remove access. Adding someone (or letting them back in) also sends them the NOAH sign-in invitation; **Enviar invitación** sends it again, and **Invitar a todos** sends it to everyone with access. Everyone who signs in gets a row in `YSA.AppUsers`; people who are not on the list yet show under **Sin acceso**, so the bishopric can let them in with one click. Changes apply within a minute. Nobody can remove their own access or their own `SuperAdmin` role, so there is always at least one.

`Access:RequireListed` (IIS app pool variable `Access__RequireListed`, default off) makes that list the gate:

- **Off**: anyone who can sign in to the ward's NOAH tenant (only people who were invited) and is not on the list sees the directory.
- **On**: only emails with an active row may use the app.

To switch it on: set `Access__RequireListed=true` on the API's app pool and recycle it.

### Environments

| | Dev | Prod |
|---|---|---|
| Database | Local SQL Server, `SOS_YSA14SP`, Windows auth | Production SQL Server, `SOS_YSA14SP`, SQL login from a DPAPI-saved credential |
| When | While a PR is open | Only after the PR is merged, and only with the owner's explicit go |

## Link preview

When someone pastes https://ysa14.nuvol9.com in WhatsApp, iMessage, Facebook or Slack, the app fetches `/` and reads the Open Graph tags in `public/bienvenidos.html`: the title, the tagline (Efesios 6:11) and the image `public/og-image.jpg` (1200x630). That only works because `/` and the static files are outside any sign-in. Nothing at `ysa14.nuvol9.com` sits behind Cloudflare Access: `/app` sends people to `/auth/login` when they have no session, and `/api/*` answers 401 without one. Public on purpose: `/cita` and `/cita/api/*` (the public request page), `/mensaje/{key}` (one published bishopric message by its link), `/`, `/bienvenidos`, `/og-image.jpg`, icons, `/brand/*`, `index.html` and `api-client.js` (page code, already public on GitHub).

The data stays private: the API needs a valid NOAH sign-in token for every request and filters what each person sees. WhatsApp caches a preview for a while, so after a change test with a new link such as `https://ysa14.nuvol9.com/?v=2`.

## Install on a phone (PWA)

The site is a Progressive Web App, so the bishopric can add it to a phone's home screen and open it full screen with the ward crest as its icon.

- **iPhone (Safari)**: open https://ysa14.nuvol9.com/app, tap Share, then **Agregar a pantalla de inicio**. The installed app keeps its own cookies, so sign in once inside it.
- **Android (Chrome)**: open the same link; Chrome offers **Instalar app** (or use the ⋮ menu, **Agregar a la pantalla principal**).
- **Computer (Chrome, Edge)**: the install icon at the right of the address bar.

In `/app`, the gold **Instalar app** button in the header (`public/install.js`) does this for people: on Chrome and Edge it opens the browser's install prompt; on Android it always shows (Chrome only offers its prompt after a tap and some time on the page, and Samsung Internet and in-app browsers never do), opening the prompt when there is one and otherwise the menu steps for Chrome and Samsung Internet; on iPhone and iPad it shows the Safari steps. It hides itself once the app is installed or opened from the home screen.

The pieces, all in `public/`: `site.webmanifest` (name, start at `/app`, colours, icons including the maskable `icon-maskable-*.png`), the iOS `apple-mobile-web-app-*` tags in `index.html` and `bienvenidos.html`, and `sw.js`, the service worker. It stays out of sign-in and data on purpose: it never handles `/api/*`, `/cita/api/*`, `/auth/*`, `/cdn-cgi/*`, other hosts or anything but GET, and it never stores a page, so no member data is kept on the phone and "Salir" works at once. It keeps only icons and page code (page code network-first, so a deploy shows up right away) and `offline.html`, shown when there is no connection. When the cached static files change in a way installed apps must pick up, bump `VERSION` in `sw.js`.

## Running it locally

1. Start the API against Dev (see `Source/README.md`), on http://localhost:5094.
2. Point the Worker at it and start it:

```powershell
Set-Content .dev.vars "API_ORIGIN=http://localhost:5094"   # .dev.vars is gitignored
npx wrangler dev --port 8787
```

3. Open http://localhost:8787. Locally the API signs you in as `Access:DevEmail`. An email listed as Admin in `YSA.AppUsers` sees everything; any other email sees only the directory.

## Getting the code

The DSM library is a git submodule:

```bash
git clone --recurse-submodules https://github.com/SosaNuvol/YSA14-Spanish-MRM
# or, in an existing clone:
git submodule update --init
```

## Working on a change

1. Open a GitHub issue, then a PR whose body says `Closes #<issue>`.
2. Database changes: a migration in `Database/Migrations` plus a deploy wrapper in `Database/Scripts/deploy`. Deploy to Dev with `-WhatIf`, then for real, and run it twice (the second run must skip).
3. Regenerate the API models with AGC against Dev, then build and test the API.
4. Merge, then deploy Prod in the order database, API, Worker.
