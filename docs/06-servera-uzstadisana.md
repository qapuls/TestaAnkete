# 6. Servera uzstādīšanas instrukcija

Pilnā (ne demo) versija strādā ar centrālo serveri. Serveris (`src/ExamDesk.Server`) ir ASP.NET Core REST API ar
PostgreSQL datubāzi. Tas izmanto **to pašu biznesa loģiku** (`ExamApi`), ko demo versija, tāpēc visi noteikumi
(lomas, laiks, vērtēšana, QR/piekļuves kodi, audits) darbojas vienādi — tikai dati glabājas servera datubāzē,
un visi datori un telefoni redz vienus un tos pašus testus, kodus un rezultātus.

```
ExamDesk (Windows) ─┐
                    ├─HTTPS (TLS 1.2/1.3)─► ExamDesk.Server :443 ──► PostgreSQL :5432 (tikai localhost)
ExamDesk (Android) ─┘        ▲
                    skolas tīkls vai ZeroTier virtuālais tīkls
```

## 1. Prasības

- Ubuntu Server 22.04 vai 24.04 LTS (x64), vismaz 2 vCPU, 4 GB RAM, 20 GB disks (100 vienlaicīgiem studentiem pietiek).
- Ieteicams šifrēts disks (Ubuntu instalācijā izvēlēties **LVM + LUKS šifrēšanu**).
- Internets instalācijas laikā (sistēmas pakotnēm).
- Domēna vārds **nav vajadzīgs** — serveris pats izveido savu HTTPS sertifikātu, un programma to pārbauda pēc pirksta nospieduma.

## 2. Servera pakotnes sagatavošana (Windows datorā)

```powershell
powershell -ExecutionPolicy Bypass -File installer\build-server.ps1
```

Rezultāts: `dist\ExamDesk-Server-1.0.0-linux-x64.tar.gz` (~52 MB). Tajā ir gatava serverprogramma (.NET jau iekšā,
atsevišķi nekas nav jāinstalē) un uzstādīšanas skripti no `deploy/ubuntu`.

Pārkopēt uz serveri, piemēram: `scp dist\ExamDesk-Server-1.0.0-linux-x64.tar.gz lietotajs@servera-ip:~`

## 3. Uzstādīšana (viena komanda)

```bash
tar xzf ExamDesk-Server-1.0.0-linux-x64.tar.gz
cd ExamDesk-Server
sudo bash install.sh                          # skolas tīkls
sudo bash install.sh --zerotier <tīkla ID>    # ZeroTier tīkls (skatīt 4. punktu)
sudo bash install.sh --domain exam.skola.lv --email it@skola.lv   # ja ir domēns (Let's Encrypt sertifikāts)
```

Skripts automātiski:

| Solis | Ko izdara |
|---|---|
| Pakotnes | PostgreSQL, OpenSSL, ufw ugunsmūris, fail2ban, automātiskie drošības atjauninājumi |
| Datubāze | izveido PostgreSQL lomu un datubāzi `examdesk` ar nejaušu 48 simbolu paroli; pieslēgšanās tikai no localhost; citiem DB lietotājiem piekļuve atņemta |
| Tabulas | serveris pirmajā palaišanā pats izveido visas tabulas un vēlāk pats atjaunina shēmu (`Schema.Version`) |
| Noslēpumi | `/etc/examdesk/examdesk.env` (tikai root, 600): DB parole un `Security__DataKey` — 256 bitu atslēga šifrētajiem laukiem |
| Pirmais administrators | `admin` ar nejaušu pagaidu paroli, kas parādās **tikai vienreiz** ekrānā un pirmajā pieteikšanās reizē jānomaina; pēc tam parole tiek izdzēsta no konfigurācijas faila |
| HTTPS | savs EC P-256 sertifikāts (10 gadi), serveris klausās portā 443; tiek parādīts SHA-256 pirksta nospiedums |
| Serviss | systemd serviss ar ierobežojumiem (nav root, `ProtectSystem=strict`, nevar rakstīt ārpus sava mapes, nav jaunu privilēģiju u.c.), automātiska restartēšana |
| Rezerves kopijas | katru nakti 02:30 šifrēta (AES-256) datubāzes kopija `/var/backups/examdesk`: 30 dienas, 26 nedēļas, 60 mēneši |
| Ugunsmūris | atļauts tikai SSH un 443 (ZeroTier režīmā 443 tikai no ZeroTier tīkla) |

Beigās skripts izdrukā: adresi, sertifikāta pirksta nospiedumu un administratora pagaidu paroli.

> **Svarīgi:** nokopējiet `/etc/examdesk/examdesk.env` un `/etc/examdesk/backup.key` drošā vietā ārpus servera
> (piem. šifrētā USB). Bez `backup.key` rezerves kopijas nevar atjaunot, bez `Security__DataKey` nevar nolasīt
> šifrētos 2FA noslēpumus.

Atkārtota palaišana (`sudo bash install.sh` ar jaunu pakotni) **atjaunina programmu** un saglabā datubāzi, paroles,
atslēgas un sertifikātu.

## 4. ZeroTier (ja serveris un studenti nav vienā tīklā)

ZeroTier izveido virtuālu lokālo tīklu caur internetu — serveris un visi datori/telefoni ir it kā vienā tīklā,
un serveri nav jāatver internetam.

1. Reģistrēties [my.zerotier.com](https://my.zerotier.com) → **Create A Network** → nokopēt **Network ID**
   (16 simboli). Atstāt tīklu **Private** (katru ierīci apstiprina administrators).
2. Uz servera: `sudo bash install.sh --zerotier <Network ID>`. Skripts uzinstalē ZeroTier, pievienojas tīklam un
   parāda servera *node ID*.
3. ZeroTier Central lapā sadaļā **Members** atzīmēt **Auth** pie servera. Skripts sagaida, kad serveris saņem
   ZeroTier IP adresi, un atver portu 443 **tikai** ZeroTier tīklam.
4. Katrā skolotāja/studenta datorā un telefonā uzinstalēt ZeroTier One, **Join Network** ar to pašu ID un
   ZeroTier Central apstiprināt ierīci (**Auth**).
5. ExamDesk programmā kā servera adresi norādīt `https://<servera ZeroTier IP>` (redzams ZeroTier Central pie servera).

Ja ZeroTier tika pievienots vēlāk: `sudo bash install.sh --zerotier <ID>` var palaist atkārtoti.

## 5. Programmas pieslēgšana serverim

**Windows:** pieteikšanās ekrānā **Savienojuma iestatījumi** (zobrats) → **Centrālais serveris** → adrese
(piem. `https://10.147.17.5`) → **Pārbaudīt savienojumu**.
**Android:** sākuma ekrānā **Servera savienojums** → adrese → **Pārbaudīt**.

Pirmajā reizē programma parāda servera sertifikāta pirksta nospiedumu. Salīdziniet to ar to, ko izdrukāja
`install.sh` (vai `sudo examdesk-ctl fingerprint`), un spiediet **Uzticēties**. Nospiedums tiek saglabāts, un
turpmāk programma pieslēdzas **tikai** serverim ar tieši šo sertifikātu — ja kāds tīklā mēģina izlikties par
serveri, savienojums tiek atteikts. Nospiedumu var arī iepriekš ierakstīt laukā **Sertifikāta nospiedums**.

Ja izmanto `--domain` režīmu ar Let's Encrypt, nospiedums nav vajadzīgs (lauku atstāj tukšu).

## 6. Kas piešķir lomas

Pašreģistrācijas nav — kontus veido tikai **Sistēmas administrators**:

1. Pirmais administrators (`admin`) tiek izveidots instalācijā ar pagaidu paroli.
2. Administrators sadaļā **Lietotāji** veido kontus pa vienam vai **Imports no Excel** (veidne: kolonnas
   Vārds Uzvārds, Lietotājvārds, Loma, E-pasts, Apliecības nr.). Loma: Students / Skolotājs / Testu administrators /
   Sistēmas administrators (tukša = Students).
3. Katram kontam tiek ģenerēta 16 simbolu pagaidu parole; administrators saņem Excel failu ar parolēm, izsniedz tās
   personīgi un failu izdzēš. Pirmajā pieteikšanās reizē parole jānomaina.
4. Lomu var mainīt tikai Sistēmas administrators; visas izmaiņas tiek ierakstītas audita žurnālā.

| Loma | Ko var darīt |
|---|---|
| Students | pildīt testus (arī ar QR / piekļuves kodu), redzēt savus rezultātus |
| Skolotājs | veidot testus, izsniegt QR/piekļuves kodus, redzēt savu testu rezultātus, eksportēt |
| Testu administrators | pārvaldīt visus testus un rezultātus |
| Sistēmas administrators | lietotāji, lomas, iestatījumi, audits |

QR kodi un piekļuves kodi glabājas servera datubāzē, tāpēc skolotāja izsniegtu kodu var noskenēt jebkurā telefonā
vai ievadīt jebkurā datorā, kas pieslēgts tam pašam serverim.

## 7. Ikdienas komandas

```bash
sudo examdesk-ctl status            # vai serveris strādā + nākamā rezerves kopija
sudo examdesk-ctl fingerprint       # sertifikāta nospiedums
sudo examdesk-ctl backup            # rezerves kopija tagad
sudo examdesk-ctl list-backups
sudo examdesk-ctl restore /var/backups/examdesk/daily/examdesk_2026-11-18_0230.dump.enc
sudo examdesk-ctl logs -f           # žurnāls
```

Atjaunošana pirms datu aizstāšanas automātiski izveido vēl vienu kopiju no pašreizējiem datiem.
Veselības pārbaude uzraudzībai: `GET /api/v1/health`.

## 8. Datu aizsardzība (kopsavilkums)

- Viss tīkla savienojums tikai HTTPS (TLS 1.2+); programma pārbauda sertifikātu vai tā nospiedumu.
- Paroles glabājas kā BCrypt jaucējvērtības (work factor 12), nekad atklātā tekstā.
- 2FA (TOTP) noslēpumi datubāzē šifrēti ar AES-256-GCM (`enc1:` formāts); atslēga ir tikai servera konfigurācijā.
- PostgreSQL pieejama tikai no paša servera; DB lietotājam nav superuser tiesību.
- Rezerves kopijas šifrētas ar AES-256 (atslēga `backup.key`).
- Pieteikšanās mēģinājumu ierobežošana (rate limit), konta bloķēšana, audita žurnāls, automātiska vecu datu dzēšana
  (`RetentionWorker`) pēc glabāšanas politikas.
- Serviss darbojas kā atsevišķs lietotājs `examdesk` ar systemd smilškasti; ugunsmūris atļauj tikai vajadzīgos portus.

Sīkāk: [9. dokuments](09-drosibas-konfiguracija.md), rezerves kopijas: [12. dokuments](12-rezerves-kopijas.md).

## 9. Slodzes prasība (100 vienlaicīgi studenti)

Automātiskais tests `Hundred_students_take_a_test_concurrently` palaiž 100 vienlaicīgus klientus pret īsto serveri
(pieteikšanās, testa sākšana, 15 atbildes, iesniegšana — 1800 pieprasījumi). Pirms ekspluatācijas atkārtojiet slodzes
testu pret produkcijas vidi ar PostgreSQL (skatīt [10. dokumentu](10-testesanas-protokols.md)).
