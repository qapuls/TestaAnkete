# 11. Drošības audita pārskats

**Veids:** izstrādātāja iekšējs koda un konfigurācijas pārskats (nav neatkarīgs ārējs audits).
**Versija:** 1.0.0  **Datums:** 2026-11-04

## Kopsavilkums

Galvenie riski (nesankcionēta piekļuve, paroļu uzminēšana, SQL injekcija, rezultātu viltošana, laika ierobežojuma
apiešana, personas datu noplūde) ir novērsti servera pusē un pārklāti ar automātiskajiem testiem.
Kritiskas atvērtas problēmas nav konstatētas. Pirms ražošanas ieteicams neatkarīgs ielaušanās tests.

## Pārbaudītās jomas

| # | Joma | Atradums | Statuss |
|---|---|---|---|
| 1 | Paroļu glabāšana | bcrypt (faktors 12), sāls; atklāta teksta nav | ✔ |
| 2 | Brute force | 5 mēģinājumi → 15 min bloķēšana + IP pieprasījumu limits | ✔ |
| 3 | Lietotājvārdu uzskaitīšana | vienāda atbilde un laiks nezināmam lietotājam | ✔ |
| 4 | Sesiju žetoni | 256 biti, glabāts SHA-256, slīdošs termiņš, atsaukšana | ✔ |
| 5 | MFA | TOTP ar atkārtošanas aizsardzību; ieslēgšanai nepieciešams derīgs kods | ✔ |
| 6 | Autorizācija | lomu pārbaude katrā API metodē; svešiem mēģinājumiem `NotFound` | ✔ |
| 7 | SQL injekcija | tikai EF Core parametrizēti vaicājumi; nav neapstrādāta SQL ar lietotāja datiem | ✔ |
| 8 | Pareizo atbilžu noplūde | studenta klients pareizās atbildes saņem tikai pēc iesniegšanas un ja pārskatīšana atļauta | ✔ |
| 9 | Laika manipulācija | termiņš tiek pārbaudīts serverī; klienta pulkstenis tiek ignorēts | ✔ |
| 10 | Vienlaicīgas sesijas | unikāls indekss DB līmenī novērš sacensību stāvokli | ✔ |
| 11 | QR / piekļuves kodi | 8 simboli (32⁸ ≈ 10¹² kombināciju), derīguma termiņš, vienreizēja lietošana, atsaukšana, limits uz IP, neveiksmes žurnalētas | ✔ |
| 12 | Excel imports | izmēra limits, pilna validācija pirms rakstīšanas, teksta garuma limiti | ✔ |
| 13 | CSV/Excel eksports | formulu injekcija neitralizēta CSV | ✔ |
| 14 | Transporta drošība | HTTPS obligāts klientā; HSTS; TLS nginx | ✔ |
| 15 | Kļūdu informācija | bez steka trasēm; stabili kļūdu kodi | ✔ |
| 16 | Atkarības | NuGet ievainojamību pārbaude (`NU1903`): EF Core 10.0.0 izmantoja ievainojamu `SQLitePCLRaw.lib.e_sqlite3 2.1.11` → atjaunināts uz EF Core 10.0.14, brīdinājumu nav | ✔ labots |
| 17 | Audita žurnāls | visas TU 13 kategorijas; pieejams tikai sistēmas administratoram | ✔ |
| 18 | VDAR | anonimizācija, automātiski glabāšanas termiņi, QR bez personas datiem | ✔ |

## Atlikušie riski un ieteikumi

| Risks | Līmenis | Ieteikums |
|---|---|---|
| Lokālā demonstrācijas datubāze nav šifrēta | Zems (tikai fiktīvi dati) | Reālus datus glabāt tikai serverī |
| MFA administratoriem nav piespiedu kārtā obligāta | Vidējs | Organizatoriski pieprasīt; nākamajā versijā konfigurējams obligātums |
| TOTP noslēpums DB glabājas nešifrēts | Vidējs | Ierobežot DB piekļuvi; nākotnē šifrēt ar servera atslēgu (Data Protection API) |
| Studenta dators nav „bloķēts” testa laikā (citas programmas pieejamas) | Atkarīgs no procesa | Uzraudzība klasē vai atsevišķs kiosk režīms nākotnē |
| Sesijas žetons klienta atmiņā | Zems | Netiek saglabāts diskā; beidzas 8 h laikā |
| Rate limit pēc IP — viena NAT tīkla studenti dala limitu | Zems | Pielāgot `RateLimit:*` iestādes tīklam |
| Nav neatkarīga ielaušanās testa | Vidējs | Veikt pirms ražošanas ieviešanas |
