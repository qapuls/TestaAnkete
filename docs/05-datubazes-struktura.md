# 5. Datubāzes struktūras apraksts

Datubāzes modelis ir definēts vienreiz (`src/ExamDesk.Data/ExamDbContext.cs`) un tiek izmantots gan demonstrācijas
versijā (SQLite), gan centrālajā serverī (PostgreSQL). Visi vaicājumi tiek veidoti ar EF Core, kas vienmēr izmanto
parametrizētu SQL. Visi laika zīmogi tiek glabāti UTC.

Shēmas versija tiek glabāta tabulā `Settings` (`Schema.Version`). Startējot programma automātiski atjaunina vecākas
datubāzes (1 → 2: kolonna `Tests.IsSharedTemplate`), saglabājot visus datus.

## ER pārskats

```
Users 1──* Sessions
Users 1──* Attempts *──1 Tests *──0..1 Categories
Tests 1──* Questions 1──* Options
Tests 1──* TestVersions
Tests 1──* AccessCodes 1──* AccessCodeRedemptions
Attempts 1──* AttemptAnswers
AuditLog (neatkarīga)          Settings (atslēga/vērtība)
```

## Tabulas

### Users — lietotāju konti

| Lauks | Tips | Apraksts |
|---|---|---|
| Id | int, PK | |
| Username | text(64), unikāls | mazajiem burtiem, `a-z 0-9 . _ @ -` |
| FullName | text(200) | vārds, uzvārds (personas dati) |
| Email | text(254), null | personas dati |
| StudentNumber | text(32), null, indekss | studenta ID (personas dati) |
| Role | int | 0 Student, 1 Teacher, 2 TestAdministrator, 3 SystemAdministrator |
| PasswordHash | text(100) | bcrypt (darba faktors 12); parole atklātā tekstā netiek glabāta |
| IsActive, DeactivatedAt | bool, datetime | deaktivizācija (sāk glabāšanas termiņu) |
| FailedLoginCount, LockoutUntil | int, datetime | brute-force aizsardzība (5 mēģinājumi → 15 min) |
| MustChangePassword | bool | jāmaina parole nākamajā pieteikšanās reizē |
| MfaEnabled, MfaSecret, PendingMfaSecret, LastMfaStep | | TOTP divfaktoru autentifikācija; `LastMfaStep` novērš koda atkārtotu izmantošanu |
| IsAnonymized | bool | personas dati dzēsti (VDAR) |
| CreatedAt, LastLoginAt | datetime | |

### Sessions — pieteikšanās sesijas

| Lauks | Apraksts |
|---|---|
| TokenHash (unikāls) | SHA-256 no nejauša 256 bitu žetona; pats žetons datubāzē netiek glabāts |
| UserId (FK, cascade) | |
| CreatedAt, LastSeenAt, ExpiresAt | slīdošs derīguma termiņš (8 h) |
| RevokedAt | iziešana / paroles maiņa / konta deaktivizācija |
| Client | IP adrese vai datora nosaukums |

### Categories — testu kategorijas
`Id`, `Name` (unikāls, 100), `Description` (500).

### Tests — testi

| Lauks | Apraksts |
|---|---|
| Title, Description, CategoryId (FK, SET NULL) | |
| TimeLimitMinutes | 0 = bez ierobežojuma |
| PassThresholdPercent | null = bez nokārtots/nenokārtots statusa |
| ShuffleQuestions, ShuffleAnswers | nejauša secība |
| AllowNavigation | atļauts atgriezties pie jautājumiem |
| AllowReview | studenti var apskatīt kļūdas |
| MaxAttempts | 0 = neierobežoti |
| QuestionsPerAttempt | 0 = visi, citādi nejauša izlase |
| IsPublished, OpenToAllStudents | publicēšana; `false` = tikai ar piekļuves kodu / QR |
| IsSharedTemplate | redzams citiem pasniedzējiem kopīgajā bibliotēkā kā veidne (shēmas versija 2) |
| CreatedById | autors; pasniedzējs drīkst mainīt tikai savus testus |
| AvailableFrom, AvailableUntil | pieejamības logs |
| Version | palielinās ar katru satura izmaiņu |
| IsDeleted | mīkstā dzēšana (rezultāti saglabājas) |

### Questions / Options — jautājumi un atbilžu varianti
`Questions`: `TestId` (FK, cascade), `ExternalId` (ID no Excel, indekss kopā ar TestId), `Text`, `Category`, `Explanation`, `OrderIndex`.
`Options`: `QuestionId` (FK, cascade), `Text`, `IsCorrect`, `OrderIndex`. Vairāk nekā viena pareizā atbilde = vairāku atbilžu jautājums.

### TestVersions — testu vēsture
`TestId`, `Version` (unikāls pāris), `CreatedAt`, `CreatedById`, `CreatedByName`, `SnapshotJson` — pilns testa saturs JSON formātā.

### AccessCodes / AccessCodeRedemptions — piekļuves kodi (QR)
`AccessCodes`: `TestId`, `Code` (8 simboli, unikāls, bez 0/O/1/I), `ValidUntil`, `MaxUses` (0 = neierobežoti), `UsedCount`, `IsRevoked`.
`AccessCodeRedemptions`: `AccessCodeId`, `UserId`, `AttemptId`, `RedeemedAt` — katrs students kodu var izmantot vienreiz.
QR kods satur tikai saiti `examdesk://join/<KODS>` — bez personas datiem.

### Attempts — testa mēģinājumi (rezultāti)

| Lauks | Apraksts |
|---|---|
| TestId, UserId (FK, RESTRICT) | |
| TestVersion, TestTitle | testa versija mēģinājuma brīdī |
| StartedAt, Deadline, FinishedAt | sākuma un beigu laiks; servera laiks ir noteicošais |
| Status | 0 InProgress, 1 Submitted, 2 TimedOut, 3 Abandoned |
| AllowNavigation | |
| SnapshotJson | studentam parādītie jautājumi (secība, varianti, pareizās atbildes) — rezultāti nemainās, ja testu vēlāk rediģē |
| CorrectCount, IncorrectCount, UnansweredCount, TotalQuestions, ScorePercent | aprēķinātais rezultāts |
| PassThresholdPercent, Passed | |
| AccessCodeId | |

Indeksi: `(UserId, Status)`, `StartedAt`, `TestId` un **unikāls filtrēts indekss** `IX_Attempts_OneActivePerUser`
(`UserId` kur `Status = 0`) — datubāze garantē, ka studentam vienlaikus ir tikai viena aktīva testa sesija.

### AttemptAnswers — atbildes
`AttemptId` (FK, cascade), `QuestionId` (unikāls pāris), `SelectedOptionIds` (CSV), `AnsweredAt`. Atbilde tiek saglabāta uzreiz pēc katras izvēles.

### AuditLog — audita žurnāls
`Timestamp` (indekss), `Category` (0 Authentication, 1 TestActivity, 2 Administration, 3 Content, 4 Security, 5 DataProtection),
`Action`, `Success`, `UserId`, `Username`, `Details`, `Client`. Pieejams tikai sistēmas administratoram.

### Settings — sistēmas iestatījumi
`Key` (PK), `Value`. Piemēri: `Schema.Version`, `Retention.LastRun`.

## Glabāšanas termiņi (automātiski, reizi diennaktī)

| Dati | Termiņš | Darbība |
|---|---|---|
| Deaktivizēti studentu konti | 12 mēneši | anonimizācija |
| Testu rezultāti | 5 gadi | dzēšana |
| Pieslēgšanās žurnāli (Authentication) | 12 mēneši | dzēšana |
| Administratoru / satura / testu aktivitātes žurnāli | 24 mēneši | dzēšana |
| Drošības un datu aizsardzības žurnāli | 5 gadi | dzēšana |
| Testu vēsturiskās versijas (izņemot pašreizējo) | 24 mēneši | dzēšana |
| Beigušās sesijas | 30 dienas | dzēšana |

Termiņus konfigurē serverī (`ExamDesk:Retention` failā `appsettings.json`).
