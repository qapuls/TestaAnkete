# ExamDesk

ExamDesk ir programma studentu testēšanai uz Windows 10/11 (x64) un Android. Pieejamas latviešu, krievu un angļu valodas. Programma darbojas gan bez servera demonstrācijas režīmā, gan ar centrālo serveri.

## Instalācija

**Windows** — divas atsevišķas programmas:

- `dist\ExamDesk-Setup-1.0.0-x64.exe` — **ExamDesk**, pilnā versija lietotājiem. Strādā ar skolas serveri un datubāzi; pirmajā palaišanā jāievada servera adrese.
- `dist\ExamDeskDemo_Admin-Setup-1.0.0-x64.exe` — **ExamDesk Demo**, demonstrācija bez servera: sava datubāze ar izdomātiem datiem un demo kontiem (arī administratoram, kurš redz visu).

Abas var uzstādīt vienā datorā.

.NET atsevišķi nav jāinstalē. Instalators nav parakstīts ar koda parakstīšanas sertifikātu, tāpēc Windows var parādīt brīdinājumu „Windows aizsargāja jūsu datoru” — jāspiež **Papildinformācija → Tomēr palaist**.

**Android:** `dist/ExamDesk-1.0.0.apk`

[Lejupielādēt APK](https://github.com/qapuls/TestaAnkete/raw/main/dist/ExamDesk-1.0.0.apk)

Atbalsta Android 7.0 un jaunākas versijas.

## Demonstrācijas konti

| Loma | Lietotājvārds | Parole |
|---|---|---|
| Administrators | `admin` | `Admin#Demo2026` |
| Testu administrators | `testadmin` | `Tests#Demo2026` |
| Pasniedzējs | `teacher` | `Teach#Demo2026` |
| Students | `student` | `Study#Demo2026` |

Pieejami arī konti no `student02` līdz `student09`.

## Pilnā versija ar serveri

Demonstrācijas režīmā dati glabājas katrā datorā atsevišķi. Pilnajā versijā visi datori un telefoni pieslēdzas vienam serverim ar PostgreSQL datubāzi, tāpēc testi, QR kodi, rezultāti un lietotāji ir kopīgi.

**Serveris (Ubuntu 22.04 / 24.04):** `dist/ExamDesk-Server-1.0.0-linux-x64.tar.gz`

```bash
tar xzf ExamDesk-Server-1.0.0-linux-x64.tar.gz
cd ExamDesk-Server
sudo bash install.sh
```

Skripts pats uzstāda datubāzi, HTTPS sertifikātu, pirmo administratoru, ugunsmūri un šifrētas rezerves kopijas. Ja serveris un datori nav vienā tīklā, var izmantot ZeroTier: `sudo bash install.sh --zerotier <tīkla ID>`.

Lietotājus un lomas veido tikai sistēmas administrators (arī ar Excel importu). Sīkāk: [Servera uzstādīšana](docs/06-servera-uzstadisana.md).

## Funkcijas

Studenti var pievienoties testiem ar QR kodu vai piekļuves kodu, pildīt testus un apskatīt rezultātus. Testiem ir taimeris un automātiska atbilžu saglabāšana.

Pasniedzēji var apskatīt testus, ģenerēt QR kodus un pārbaudīt studentu rezultātus. Testu rediģēšana un Excel imports pieejams Windows programmā.

Android lietotne atbalsta arī `examdesk://join/KODS` saites. Pieejama gaišā un tumšā tēma.

## Projekta struktūra

| Mape | Saturs |
|---|---|
| `src/ExamDesk.Core` | Modeļi, drošība, Excel, QR kodi |
| `src/ExamDesk.Data` | Datubāze un biznesa loģika |
| `src/ExamDesk.Client` | Lokālais un servera savienojums |
| `src/ExamDesk.Server` | REST API serveris |
| `src/ExamDesk.Desktop` | Windows lietotne |
| `android/ExamDesk.Mobile` | Android lietotne |
| `tests/ExamDesk.Tests` | Testi |
| `installer` | Instalatora faili |
| `deploy/ubuntu` | Servera instalācijas skripti |
| `tools` | Ikonas un attēli |
| `docs` | Dokumentācija |

## Būvēšana

Nepieciešams .NET 10 SDK un Inno Setup 6.

Windows instalatoru izveide (abas versijas):

```powershell
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
```

Servera pakotnes izveide Ubuntu:

```powershell
powershell -ExecutionPolicy Bypass -File installer\build-server.ps1
```

Android APK izveide (nepieciešams Android SDK, JDK un MAUI):

```powershell
Remove-Item android/ExamDesk.Mobile/bin, android/ExamDesk.Mobile/obj -Recurse -Force -ErrorAction SilentlyContinue
dotnet publish android/ExamDesk.Mobile -f net10.0-android -c Release
```

Testu palaišana:

```powershell
dotnet test --project tests/ExamDesk.Tests
```

## Dokumentācija

Visi dokumenti atrodas mapē `docs`.

- [Datubāzes struktūra](docs/05-datubazes-struktura.md)
- [Servera uzstādīšana](docs/06-servera-uzstadisana.md)
- [Instrukcija studentiem](docs/07-instrukcija-studentiem.md)
- [Administratora instrukcija](docs/08-administratora-instrukcija.md)
- [Drošības konfigurācija](docs/09-drosibas-konfiguracija.md)
- [Testēšanas protokols](docs/10-testesanas-protokols.md)
- [Drošības audits](docs/11-drosibas-audits.md)
- [Rezerves kopijas](docs/12-rezerves-kopijas.md)
