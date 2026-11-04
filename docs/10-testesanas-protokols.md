# 10. Testēšanas protokols

**Versija:** 1.0.0  **Datums:** 2026-11-04  **Vide:** Windows 11 (x64), AMD Ryzen 7 7445HS, 15 GB RAM, .NET 10.0 SDK 10.0.403

## 1. Automātiskie testi

Komanda: `dotnet test --project tests/ExamDesk.Tests` — **46 testi, 46 nokārtoti, 0 kļūdu** (~20 s).

| Joma (TU 15) | Testi | Rezultāts |
|---|---|---|
| Paroļu politika, bcrypt | `PasswordPolicyTests` (8) | ✔ |
| MFA (RFC 6238 testa vektors, atkārtošanas aizsardzība, Base32) | `TotpTests` (3) | ✔ |
| Rezultātu aprēķināšana (precīza kopa, daļēja/lieka izvēle, neatbildēti, slieksnis, TU piemērs 10/20 = 50 %) | `ScoringTests` (3) | ✔ |
| Excel imports (veidne, LV galvenes, numuri/teksts kā pareizā atbilde, 6 kļūdu veidi, ne-Excel fails), CSV formulu injekcija | `ExcelImportTests` (5) | ✔ |
| QR kods (PNG, koda izgūšana, bez personas datiem) | `QrTests` (1) | ✔ |
| Autentifikācija un autorizācija (bloķēšana pēc 5, vienāda atbilde nezināmam lietotājam, lomas, sesiju beigas un atsaukšana, MFA, piespiedu paroles maiņa, SQL injekcija) | `AuthenticationTests` (7) | ✔ |
| Testa izpilde (pilns cikls, atbilžu iesaldēšana, viena aktīva sesija, atsākšana pēc avārijas, laika ierobežojums, pamesto mēģinājumu slēgšana, mēģinājumu limits, svešas atbildes, kodu derīgums/atkārtošana/limits/atsaukšana, pārskatīšanas atļauja) | `TestingFlowTests` (8) | ✔ |
| Administrēšana (versijas, vēsturisko rezultātu integritāte, Excel apvienošana/aizstāšana/pārbaude, glabāšanas termiņi, sevis bloķēšanas novēršana) | `AdministrationTests` (4) | ✔ |
| REST serveris caur `RemoteBackend` (studenta un administratora funkcijas) | `ServerTests` (2) | ✔ |
| **Slodze: 100 vienlaicīgi studenti** | `Hundred_students_take_a_test_concurrently` | ✔ |
| Rezerves kopijas: rotācija, atjaunošana, nederīga faila noraidīšana | `BackupTests` (1) | ✔ |
| Pasniedzēju testi: savu testu pārvaldība, aizliegums mainīt citu testus, kopīgošana un kopēšana, DB atjaunināšana 1 → 2 | `TeacherTests` (3) | ✔ |

### Slodzes tests

100 klienti vienlaikus pret ASP.NET Core serveri (atmiņā, SQLite): pieteikšanās → pieejamie testi → testa sākšana →
15 atbildes → iesniegšana (≈1800 HTTP pieprasījumi). Visi 100 mēģinājumi iesniegti, saglabātas 1500 atbildes, kļūdu nav.
Viss tests, ieskaitot servera startu un datu sagatavošanu, ilga ~21 s.
**Ierobežojums:** tests veikts ar SQLite izstrādes datorā. Pirms ekspluatācijas tas jāatkārto pret Ubuntu serveri ar
PostgreSQL un reālu tīklu.

## 2. Lietotāja saskarnes testēšana (manuāla)

| Scenārijs | Rezultāts |
|---|---|
| Pieteikšanās ar demonstrācijas kontiem, kļūdu ziņojumi | ✔ |
| Valodas maiņa LV/RU/EN pieteikšanās ekrānā un iestatījumos (bez restartēšanas, tiek saglabāta) | ✔ (atrasta un labota kļūda: klikšķus pārtvēra ritināšanas zona) |
| Windows valodas automātiska noteikšana pirmajā palaišanā | ✔ (krievu Windows → RU) |
| Gaišā / tumšā / Windows tēma | ✔ |
| Studenta sākuma lapa, testa sākšana, atbildes, navigācija, taimeris, autosaglabāšana, iesniegšana | ✔ |
| Rezultāta ekrāns („Jūs pareizi atbildējāt uz 4 no 15 jautājumiem (26,7%)”) | ✔ |
| Kļūdu analīze (zaļš / sarkans, „Jūsu atbilde”, „Nav atbildēts”, paskaidrojumi) | ✔ |
| Administratora pārskats, testi, redaktors (iestatījumi, jautājumi, piekļuve un QR, versijas) | ✔ |
| Rezultātu filtri, statistika, histogramma | ✔ |
| Lietotāju pārvaldība, audita žurnāls, iestatījumi | ✔ |
| Ekrāna izmēri: 1320×840 logs un maksimizēts; minimālais izmērs 1024×660 | ✔ |

UI pārbaudē labotas kļūdas: dubulta ievades lauku iekšējā atkāpe, sabrukušas darbību kolonnas tabulās,
mantots treknraksts cilnēs, cilņu saturs nebija pieejams UI Automation (pieejamības rīkiem), navigācija nereaģēja uz
tastatūru, paroles lauks nesasaistījās ar modeli, kodējuma bojājumi ikonās.

## 3. Instalēšana un atinstalēšana

| Pārbaude | Rezultāts |
|---|---|
| Instalators `ExamDesk-Setup-1.0.0-x64.exe` (53,6 MB, self-contained) — instalēšana „tikai sev” caur vedni | ✔ (lietotājs) |
| Programma izvēlnē Start, saīsne darbvirsmā, palaišana pēc instalēšanas | ✔ |
| Ieraksts Windows „Programmas” (DisplayName, versija, atinstalētājs) | ✔ |
| `examdesk://` protokola reģistrācija; saite atver programmu ar kodu | ✔ |
| Atjaunināšana pa virsu iepriekšējai versijai (klusā režīmā) | ✔ |
| Instalēšana visiem lietotājiem (administratora režīms) | ⚠ nav pārbaudīts |
| Atinstalēšana | ⚠ jāpārbauda pirms nodošanas |

## 4. Nepārbaudītas jomas (jāveic pirms ekspluatācijas)

- Slodzes tests ražošanas serverī ar PostgreSQL.
- PostgreSQL rezerves kopijas atjaunošana (skripts aprakstīts 12. dokumentā).
- Ārēja drošības testēšana (ielaušanās tests) — skatīt 11. dokumentu.
- Testēšana Windows 10 (pārbaudīts Windows 11).
