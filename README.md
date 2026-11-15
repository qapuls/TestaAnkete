# ExamDesk — studentu testēšanas datorprogramma

ExamDesk ir Windows 10/11 (x64) darbvirsmas programma studentu testēšanai ar centralizēta servera atbalstu.
Lietotāja saskarne pieejama latviešu, krievu un angļu valodā (valodu var mainīt iestatījumos bez pārinstalēšanas).

## Gatavais instalators

`dist\ExamDesk-Setup-1.0.0-x64.exe` — self-contained instalators (.NET nav jāinstalē atsevišķi).
Pēc instalēšanas programma darbojas **demonstrācijas režīmā** ar lokālu SQLite datubāzi un fiktīviem testa datiem.

Demonstrācijas konti:

| Loma | Lietotājvārds | Parole |
|---|---|---|
| Sistēmas administrators | `admin` | `Admin#Demo2026` |
| Testu administrators | `testadmin` | `Tests#Demo2026` |
| Pasniedzējs / uzraugs | `teacher` | `Teach#Demo2026` |
| Students | `student` (un `student02` … `student09`) | `Study#Demo2026` |

## Android lietotne (APK)

`dist/ExamDesk-1.0.0.apk` — Android 7.0+ tālruņiem. Lejupielāde tālrunī:
<https://github.com/qapuls/TestaAnkete/raw/main/dist/ExamDesk-1.0.0.apk>
(Android jautās atļauju instalēt lietotnes no pārlūka — tā ir parasta prasība, instalējot ne no Google Play).

- **Studenti:** QR koda skenēšana ar kameru vai koda ievade, testa kārtošana (taimeris, automātiska saglabāšana, jautājumu saraksts), rezultāts un kļūdu pārskats, mani rezultāti.
- **Pasniedzēji un administratori:** pārskats, testu saraksts ar QR koda ģenerēšanu klasei (kopēt / kopīgot kodu), rezultātu meklēšana un atbilžu pārskats. Testu rediģēšana un Excel imports paliek datora lietotnē.
- `examdesk://join/KODS` saites un QR kodi atver lietotni arī no tālruņa parastās kameras.
- Demonstrācijas režīms (sava SQLite datubāze tālrunī, bez interneta) vai savienojums ar centrālo serveri (HTTPS).
- Valodas LV / RU / EN (tie paši valodu faili, kas datora lietotnei), gaišā / tumšā tēma.

Būvēšana (vajag `maui-android` workload, JDK un Android SDK):

```powershell
# vienmēr no tīras mapes: x64 (emulatora) un ARM būvējumu starprezultāti nedrīkst sajaukties
Remove-Item android/ExamDesk.Mobile/bin, android/ExamDesk.Mobile/obj -Recurse -Force -ErrorAction SilentlyContinue
dotnet publish android/ExamDesk.Mobile -f net10.0-android -c Release
# testēšanai Android emulatorā (x86_64): pievienot -p:EmulatorBuild=true
```

## Projekta struktūra

| Mape | Saturs |
|---|---|
| `src/ExamDesk.Core` | Domēna modelis, līgumi (DTO, `IExamBackend`), paroļu politika, bcrypt, TOTP (MFA), vērtēšana, Excel imports/eksports, QR kodi |
| `src/ExamDesk.Data` | EF Core datubāzes modelis (SQLite / PostgreSQL) un `ExamApi` — vienīgais biznesa loģikas slānis (autorizācija, bloķēšana, laiks, vērtēšana, audits, glabāšanas termiņi) |
| `src/ExamDesk.Client` | `LocalBackend` (demonstrācija, bez servera), `RemoteBackend` (HTTPS REST), lokālās rezerves kopijas |
| `src/ExamDesk.Server` | ASP.NET Core REST API serveris (Ubuntu Server LTS + PostgreSQL) |
| `src/ExamDesk.Desktop` | WPF lietotne (MVVM), tēmas, valodu faili `Languages/*.json` |
| `android/ExamDesk.Mobile` | .NET MAUI Android lietotne (studenti + pasniedzēji), izmanto tās pašas `Core` / `Data` / `Client` bibliotēkas |
| `tests/ExamDesk.Tests` | Vienību, integrācijas un slodzes testi (xUnit v3) |
| `installer` | Inno Setup skripts, latviešu valodas fails, instalatora attēli, būvēšanas skripts |
| `tools` | Logo / ikonas / instalatora attēlu ģenerators |
| `docs` | Piegādes dokumentācija |

## Būvēšana

Prasības: .NET 10 SDK, Inno Setup 6.

```powershell
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
```

Skripts palaiž testus, publicē self-contained win-x64 versiju (`publish\ExamDesk`) un izveido instalatoru mapē `dist`.

Tikai testi:

```powershell
dotnet test --project tests/ExamDesk.Tests
```

## Dokumentācija

| Nr. | Dokuments |
|---|---|
| 5 | [Datubāzes struktūras apraksts](docs/05-datubazes-struktura.md) |
| 6 | [Servera uzstādīšanas instrukcija](docs/06-servera-uzstadisana.md) |
| 7 | [Lietotāja instrukcija studentiem](docs/07-instrukcija-studentiem.md) |
| 8 | [Administratora instrukcija](docs/08-administratora-instrukcija.md) |
| 9 | [Drošības konfigurācijas apraksts](docs/09-drosibas-konfiguracija.md) |
| 10 | [Testēšanas protokols](docs/10-testesanas-protokols.md) |
| 11 | [Drošības audita pārskats](docs/11-drosibas-audits.md) |
| 12 | [Rezerves kopēšanas un atjaunošanas instrukcija](docs/12-rezerves-kopijas.md) |
