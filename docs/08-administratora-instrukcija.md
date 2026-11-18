# 8. Administratora instrukcija

## Lomas un tiesības

| Funkcija | Students | Pasniedzējs / uzraugs | Testu administrators | Sistēmas administrators |
|---|:-:|:-:|:-:|:-:|
| Pildīt testus, redzēt savus rezultātus | ✔ | | | |
| Pārskats, visu rezultātu apskate, meklēšana, eksports | | ✔ | ✔ | ✔ |
| Savu testu izveide, jautājumi, Excel imports, piekļuves kodi / QR | | ✔ | ✔ | ✔ |
| Kopīgošana kā veidne un veidņu kopēšana no kopīgās bibliotēkas | | ✔ | ✔ | ✔ |
| Visu (arī citu autoru) testu rediģēšana un dzēšana | | | ✔ | ✔ |
| Kategoriju dzēšana | | | ✔ | ✔ |
| Lietotāju pārvaldība, audita žurnāls, rezerves kopijas, datu aizsardzība | | | | ✔ |

Tiesības pārbauda serveris (un demonstrācijā — tas pats biznesa slānis); saskarnes paslēptās sadaļas nav vienīgā aizsardzība.

## Instalēšana

1. Palaidiet `ExamDesk-Setup-1.0.0-x64.exe` (pilnā versija darbam ar serveri; demonstrācijai bez servera — `ExamDeskDemo_Admin-Setup-1.0.0-x64.exe`). Instalatora valoda tiek noteikta pēc Windows valodas, to var mainīt.
2. Izvēlieties instalēšanas veidu (visiem lietotājiem — vajadzīgas administratora tiesības; vai tikai sev), mapi un
   vai izveidot saīsni darbvirsmā.
3. Instalators pievieno programmu izvēlnei Start, reģistrē `examdesk://` saites (QR kodiem) un atinstalēšanu
   (Windows **Iestatījumi → Programmas**). Jaunāka versija tiek instalēta pa virsu iepriekšējai, saglabājot datus.

Datus un iestatījumus atinstalēšana nedzēš: `%LOCALAPPDATA%\ExamDesk` (datubāze, kopijas, žurnāli),
`%APPDATA%\ExamDesk\settings.json`.

## Savienojums ar serveri

Pieteikšanās ekrānā → zobrata ikona → **Centrālais serveris** → `https://…` adrese → **Pārbaudīt savienojumu** → **Lietot**.
Lai mainītu savienojumu pēc pieteikšanās: **Iestatījumi → Savienojums → Mainīt savienojumu…**

## Testi

**Testi → Jauns tests** vai rediģēšanas ikona.

**Iestatījumi** cilnē: nosaukums, kategorija, apraksts, laika ierobežojums (0 = bez), nokārtošanas slieksnis (tukšs = bez
statusa), maksimālais mēģinājumu skaits (0 = neierobežoti), jautājumi vienā mēģinājumā (0 = visi, citādi nejauša izlase),
pieejamības periods, kā arī slēdži:
*Publicēts*, *Atvērts visiem studentiem* (izslēgts = tikai ar kodu/QR), *Nejauša jautājumu secība*,
*Nejauša atbilžu secība*, *Atļaut pārvietoties starp jautājumiem*, *Atļaut studentiem apskatīt kļūdas*.

**Jautājumi** cilnē: pievienot, dzēst, pārkārtot jautājumus; katram — ID, kategorija, teksts, 2–10 atbilžu varianti
(atzīmējiet pareizos; vairākas atzīmes = vairāku atbilžu jautājums) un paskaidrojums. Nospiediet **Saglabāt**.

Katra satura izmaiņa izveido jaunu versiju (**Versiju vēsture**). Studentu rezultāti vienmēr attiecas uz versiju, kuru viņi
pildīja, tāpēc testa rediģēšana nemaina vecos rezultātus. Testa dzēšana to paslēpj studentiem, rezultāti saglabājas.

## Kopīgā veidņu bibliotēka

Pasniedzēji veido un pārvalda **savus** testus; citu autoru testus viņi mainīt nevar.
Testa iestatījumos ieslēdziet **Kopīgot kā veidni citiem pasniedzējiem** — tests parādīsies cilnē **Kopīgā bibliotēka**.
Kolēģis nospiež **Izmantot kā veidni** un saņem savu nepublicētu kopiju (jautājumi un iestatījumi), ko var brīvi mainīt;
oriģināls paliek nemainīts. Cilnes: **Mani testi**, **Kopīgā bibliotēka** un administratoriem **Visi testi**.

## Excel imports

**Veidne:** Testi → **Excel veidne** (satur piemērus un lapu „Instructions”).

| ID | Question | Category | Option A | Option B | … Option J | Correct | Explanation |
|---|---|---|---|---|---|---|---|
| Q001 | Kura vienība mēra procesora frekvenci? | Aparatūra | Hercs | Baits | | A | … |
| Q002 | Kuras ir ievadierīces? | Aparatūra | Tastatūra | Monitors | Pele | A,C | |

- Kolonnu nosaukumi var būt arī latviski (`Jautājums`, `Kategorija`, `Atbilde A`, `Pareizā atbilde`, `Paskaidrojums`)
  vai krieviski (`Вопрос`, `Категория`, `Вариант A`, `Правильный ответ`, `Пояснение`).
- **Correct**: burti (`A`, `A,C`), numuri (`1;3`) vai precīzs atbildes teksts.
- **Jauns tests no faila:** Testi → **Importēt no Excel** (viens fails = viens tests).
- **Esošam testam:** Jautājumi → **Importēt (atjaunināt)** — jautājumi ar tādu pašu ID tiek atjaunināti, jauni pievienoti;
  **Importēt (aizstāt)** — visi jautājumi tiek aizstāti.
- Pirms importa fails tiek pilnībā pārbaudīts. Ja ir kļūdas (tukšs teksts, < 2 varianti, nav pareizās atbildes, atsauce
  uz tukšu variantu, dublēts ID, nederīgs fails), tiek parādīts saraksts ar rindu numuriem un **nekas netiek importēts**.
- **Eksportēt** saglabā testa jautājumus tajā pašā formātā — tos var rediģēt Excel un importēt atpakaļ.

## Piekļuves kodi un QR

Testa redaktors → **Piekļuve un QR kods**: izvēlieties derīguma laiku un maksimālo studentu skaitu (0 = neierobežoti) →
**Ģenerēt kodu**. Parādās 8 simbolu kods un QR kods; **Kopēt** / **Saglabāt QR** (PNG projektoram vai izdrukai).
Kodu var jebkurā brīdī **Atsaukt**. Katrs students kodu var izmantot tikai vienreiz; QR kodā nav personas datu.

## Rezultāti

**Rezultāti**: meklēšana pēc studenta (vārds, lietotājvārds, studenta ID), filtrs pēc testa un datuma.
Statistika: mēģinājumu skaits, vidējais, mediāna, nokārtojušo īpatsvars, labākais/zemākais un sadalījuma histogramma.
Dubultklikšķis vai **Pārskatīt** atver studenta atbildes. **Excel** / **CSV** eksportē filtrētos rezultātus
(ar sākuma un beigu laiku, ilgumu, punktiem un statusu).

## Lietotāji (sistēmas administrators)

**Lietotāji → Jauns lietotājs**: vārds, lietotājvārds, loma, e-pasts, studenta ID, sākotnējā parole
(**ģenerēt drošu paroli**) un *Mainīt paroli nākamajā pieteikšanās reizē*. Rediģējot var atiestatīt paroli
(visas lietotāja sesijas tiek pārtrauktas), deaktivizēt kontu, **Atbloķēt** pēc neveiksmīgiem mēģinājumiem un
**Anonimizēt** (neatgriezeniski dzēš personas datus, rezultāti paliek statistikai bez vārda).

## Divfaktoru autentifikācija

Administratoru kontiem stingri ieteicama: **Iestatījumi → Divfaktoru autentifikācija → Ieslēgt** → noskenējiet QR kodu
ar Microsoft/Google Authenticator → ievadiet 6 ciparu kodu → **Apstiprināt**.

## Audita žurnāls (sistēmas administrators)

Visi pieteikšanās mēģinājumi, bloķēšanas, testu sākšana un iesniegšana, administratoru darbības, testu satura
izmaiņas, piekļuves kodu noraidījumi, tiesību pārkāpumi, anonimizācija un glabāšanas politikas izpilde.
Filtri: kategorija, teksts, datums, *Tikai neveiksmes*. Citiem lietotājiem žurnāls nav pieejams.

## Datu aizsardzība

**Iestatījumi → Datu aizsardzība (VDAR)** rāda glabāšanas termiņus. Politika tiek piemērota automātiski reizi diennaktī;
**Piemērot politiku tagad** izpilda to uzreiz un parāda atskaiti. Rezerves kopijas — skatīt [12. dokumentu](12-rezerves-kopijas.md).

## Žurnāli problēmu gadījumā

Programmas žurnāls: `%LOCALAPPDATA%\ExamDesk\Logs\app-GGGGMMDD.log` (glabājas 30 dienas; **Iestatījumi → Atvērt žurnālus**).
