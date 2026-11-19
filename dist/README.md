# ExamDesk — kuru failu ņemt

| Fails | Kas tas ir | Kam |
|---|---|---|
| **ExamDesk-Setup-1.0.0-x64.exe** | **Galvenā versija** (Windows). Strādā ar skolas serveri un datubāzi. | Skolēniem, skolotājiem, administratoriem |
| ExamDeskDemo_Admin-Setup-1.0.0-x64.exe | Demo versija (Windows). Bez servera, ar izdomātiem datiem un gataviem kontiem. Administrators redz visu. | Lai apskatītu programmu |
| ExamDesk-1.0.0.apk | Android lietotne (tālrunim). Var strādāt ar serveri vai demo režīmā. | Skolēniem un skolotājiem tālrunī |
| ExamDesk-Server-1.0.0-linux-x64.tar.gz | Serveris (Ubuntu). Vajadzīgs galvenajai versijai. | Administratoram, vienreiz |

## Kā sākt

**1. Serveris (administrators, vienreiz)**

Ubuntu datorā:

```bash
tar xzf ExamDesk-Server-1.0.0-linux-x64.tar.gz
cd ExamDesk-Server
sudo bash install.sh
```

Beigās ekrānā būs **servera adrese** un **administratora pagaidu parole**. Pierakstiet tās.
Ja datori nav vienā tīklā ar serveri: `sudo bash install.sh --zerotier <tīkla ID>`.

**2. Programma datorā**

1. Palaidiet `ExamDesk-Setup-1.0.0-x64.exe`.
2. Ja Windows raksta „Windows aizsargāja jūsu datoru” — spiediet **Papildinformācija → Tomēr palaist**
   (programma nav parakstīta ar maksas sertifikātu, tā ir parasta parādība).
3. Pirmajā palaišanā ierakstiet servera adresi un spiediet **Pieslēgties**.
4. Piesakieties ar savu lietotājvārdu un paroli.

**3. Lietotāji**

Administrators piesakās kā `admin`, nomaina pagaidu paroli un sadaļā **Lietotāji** izveido kontus
(pa vienam vai **Imports no Excel**). Katrs saņem pagaidu paroli, ko pirmajā reizē nomaina.

## Demo versija

Palaidiet `ExamDeskDemo_Admin-Setup-1.0.0-x64.exe`. Serveris nav vajadzīgs.
Pieteikšanās ekrānā noklikšķiniet uz gatava konta (Sistēmas administrators, Skolotājs, Students u.c.).

## Vairāk

Pilna instrukcija: [docs/06-servera-uzstadisana.md](../docs/06-servera-uzstadisana.md)
