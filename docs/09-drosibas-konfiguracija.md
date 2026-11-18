# 9. Drošības konfigurācijas apraksts

## Autentifikācija

| Prasība (TU 11.2) | Realizācija |
|---|---|
| Lokālas paroles ≥ 12 simboli, lielais, mazais burts, cipars, speciālā rakstzīme | `PasswordPolicy` — pārbaude serverī (un saskarnē ar redzamu kontrolsarakstu) |
| Paroles netiek glabātas atklātā tekstā | bcrypt ar sāli, darba faktors 12 (`Security:BcryptWorkFactor`) |
| Bloķēšana pēc 5 neveiksmēm | `MaxFailedLogins = 5`, `LockoutDuration = 15 min`; bloķēšana tiek žurnalēta kā drošības incidents |
| MFA administratoriem | TOTP (RFC 6238, 6 cipari, 30 s), saderīgs ar Microsoft/Google Authenticator; koda atkārtota izmantošana bloķēta (`LastMfaStep`) |
| Lietotājvārda uzminēšana | Nezināmam lietotājam tiek veikta tāda pati bcrypt pārbaude un atgriezta tāda pati atbilde |
| Piespiedu paroles maiņa | `MustChangePassword` — līdz maiņai visi pārējie API izsaukumi tiek atteikti |

Izvēlētais autentifikācijas risinājums (TU 5): individuāls lietotāja konts ar paroli + TOTP MFA; testa piekļuvei —
vienreizējs, laikā ierobežots piekļuves kods / QR kods, kas darbojas **tikai pēc** pieteikšanās.
Microsoft Entra ID var pievienot vēlāk kā papildu pieteikšanās veidu `ExamApi.LoginAsync` līmenī, nemainot pārējo sistēmu.

## Sesijas

- Nejaušs 256 bitu žetons (`RandomNumberGenerator`); datubāzē glabājas tikai SHA-256 jaucējvērtība.
- Slīdošs derīgums 8 h (`ExamDesk:SessionLifetime`); iziešana, paroles maiņa, paroles atiestatīšana un konta
  deaktivizācija sesijas atsauc.
- Žetons tiek sūtīts tikai `Authorization: Bearer` galvenē pa HTTPS (nav sīkdatņu → CSRF nav attiecināms).

## Autorizācija

Katrs API izsaukums `ExamApi` iekšienē pārbauda sesiju un minimālo lomu (`Student < Teacher < TestAdministrator < SystemAdministrator`).
Studenti var piekļūt tikai saviem mēģinājumiem (svešs mēģinājums → `NotFound`). Pareizās atbildes un paskaidrojumi
studenta klientam netiek nosūtīti līdz testa beigām, un tikai tad, ja pārskatīšana atļauta. Tiesību pārkāpumi tiek
žurnalēti (`AccessDenied`).

## Testa izpildes drošība (TU 12)

| Prasība | Realizācija |
|---|---|
| Viena aktīva sesija | Unikāls filtrēts indekss `IX_Attempts_OneActivePerUser` + pārbaude kodā |
| Sākuma/beigu laiks | `StartedAt`, `FinishedAt`, `Deadline` — servera laiks |
| Laika ierobežojums | Servera pusē; atbildes pēc termiņa + 30 s tolerance tiek noraidītas, mēģinājums slēgts automātiski |
| Rediģēšanas aizliegums | Pēc iesniegšanas `SaveAnswer` → `AttemptClosed` |
| Atkārtotas kārtošanas kontrole | `MaxAttempts` |
| Rezultātu saglabāšana kļūdu gadījumā | Katra atbilde tiek saglabāta uzreiz; klients atkārto nesaglabātās atbildes; pamesti mēģinājumi tiek pabeigti pie termiņa ar saglabātajām atbildēm |
| Rezultātu integritāte | Mēģinājums glabā jautājumu momentuzņēmumu; testa rediģēšana neietekmē veco vērtējumu |

## Datu apmaiņa (TU 11.3)

- HTTPS: vai nu servera paša sertifikāts (EC P-256, skolas tīkls / ZeroTier), vai Let's Encrypt (domēna režīms); HSTS 365 dienas, HTTP → HTTPS novirzīšana.
- Klients atsakās pieslēgties `http://` adresei (izņemot `localhost` izstrādei).
- **Sertifikāta piesaiste (pinning):** pirmajā savienojumā programma parāda servera sertifikāta SHA-256 nospiedumu, lietotājs to salīdzina ar `examdesk-ctl fingerprint` un apstiprina. Pēc tam Windows un Android klients pieņem **tikai** šo sertifikātu (`RemoteBackend.CreateHandler`); ja nospiedums nesakrīt, savienojums tiek pārtraukts un parādīts brīdinājums. Bez nospieduma tiek prasīts OS uzticams sertifikāts. Testi `TlsPinningTests` pārbauda abus gadījumus pret īstu Kestrel serveri.
- Parametrizēti vaicājumi visur (EF Core); tests `Search_input_is_parameterized`.
- Servera validācija visiem ievaddatiem (garumi, formāti, diapazoni, atbilžu ID piederība jautājumam, viena/vairāku atbilžu noteikums).
- Pieprasījumu limiti uz IP: 600/min kopumā, 30/min pieteikšanās, paroles maiņas, MFA un koda ievadīšanas galapunktiem
  (`RateLimit:*`).
- Kļūdu atbildes satur tikai stabilu kodu — bez steka trasēm. Galvenes `X-Content-Type-Options: nosniff`, `Cache-Control: no-store`.
- Pieprasījuma izmērs ≤ 30 MB (Excel imports ≤ 20 MB).
- XSS: tīmekļa saskarnes nav; WPF teksts netiek interpretēts kā HTML. CSV eksportā neitralizēta formulu injekcija (`=`, `+`, `-`, `@`).

## Personas dati un VDAR (TU 11.1, 14)

- Personas dati: vārds, e-pasts, studenta ID, rezultāti, autentifikācijas dati. Demonstrācijas versijā tikai fiktīvi dati.
- QR kodos nav personas datu (`examdesk://join/<KODS>`).
- Anonimizācija pēc pieprasījuma (**Lietotāji → Anonimizēt**) un automātiski pēc glabāšanas termiņa.
- Automātiska dzēšana atbilstoši glabāšanas termiņiem (skatīt 5. dokumentu); darbības tiek žurnalētas (`RetentionRun`, `UserAnonymized`).
- Glabāšanas termiņi pirms ieviešanas jāsaskaņo ar organizācijas datu aizsardzības speciālistu.

## Datu šifrēšana glabāšanā

- 2FA (TOTP) noslēpumi datubāzē tiek šifrēti ar AES-256-GCM (`FieldProtector`, formāts `enc1:` + nonce + tag + šifrteksts). Atslēga `Security:DataKey` (256 biti) glabājas tikai servera vides failā `/etc/examdesk/examdesk.env` (600); produkcijā serveris bez atslēgas nestartējas. Vecie nešifrētie noslēpumi startējot tiek pāršifrēti automātiski.
- Paroles — bcrypt jaucējvērtības; sesiju žetoni — SHA-256 jaucējvērtības.
- Rezerves kopijas: `pg_dump` → AES-256 (`openssl enc -pbkdf2`, 200 000 iterācijas), atslēga `/etc/examdesk/backup.key`.
- Ieteicams servera diska šifrēšana (LUKS), lai fiziski nozagts disks neatklātu datubāzi.

## Lomu piešķiršana

Pašreģistrācijas nav. Pirmo Sistēmas administratoru izveido instalācija ar vienreiz parādītu pagaidu paroli. Visus pārējos kontus un lomas veido tikai Sistēmas administrators — pa vienam vai ar Excel importu (`ImportUsersAsync`, līdz 2000 rindām); katram kontam ģenerē 16 simbolu pagaidu paroli ar `MustChangePassword`. Imports tiek žurnalēts (`UsersImported`) ar skaitu pa lomām.

## Audita žurnāls (TU 13)

Kategorijas: Authentication, TestActivity, Administration, Content, Security, DataProtection.
Pieejams tikai sistēmas administratoram (servera pusē pārbaudīts).

## Servera cietināšana

- Automātiska uzstādīšana: `deploy/ubuntu/install.sh` (skatīt 6. dokumentu).
- Kestrel HTTPS 443 (vai tikai `127.0.0.1` aiz nginx domēna režīmā); PostgreSQL tikai `localhost`, DB lietotājs bez superuser tiesībām; ugunsmūris (ufw) atver tikai SSH un 443, ZeroTier režīmā 443 tikai ZeroTier saskarnei; fail2ban, automātiskie drošības atjauninājumi.
- systemd: atsevišķs lietotājs `examdesk`, `NoNewPrivileges`, `ProtectSystem=strict`, `ProtectHome`, `PrivateTmp`, `PrivateDevices`, `ProtectKernel*`, `RestrictNamespaces`, `RestrictAddressFamilies`, `UMask=0077`; ports 443 ar `CAP_NET_BIND_SERVICE`, nevis root.
- Noslēpumi vides failā ar tiesībām `600`, nevis repozitorijā.
- Sākotnējā administratora parole obligāti jāmaina pirmajā pieteikšanās reizē.

## Lokālā (demonstrācijas) versija

Dati `%LOCALAPPDATA%\ExamDesk` (aizsargā Windows lietotāja tiesības). Lokālās datubāzes fails nav šifrēts — produkcijā
reālus studentu datus jāglabā tikai centrālajā serverī.
