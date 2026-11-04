# 6. Servera uzstādīšanas instrukcija

Centrālais serveris (`src/ExamDesk.Server`) ir ASP.NET Core REST API. Tas izmanto **to pašu biznesa loģiku**
(`ExamApi`), ko demonstrācijas versija, tāpēc visi noteikumi (autorizācija, laiks, vērtēšana, audits) darbojas identiski.

Ieteicamā arhitektūra:

```
ExamDesk (Windows) ──HTTPS/TLS──► nginx :443 ──HTTP (lokāli)──► ExamDesk.Server 127.0.0.1:5080 ──► PostgreSQL :5432 (lokāli)
```

## 1. Prasības

- Ubuntu Server 24.04 LTS (x64), vismaz 2 vCPU, 4 GB RAM, 20 GB disks (100 vienlaicīgiem studentiem pietiek ar rezervi).
- Domēna vārds (piem. `exam.example.edu`) ar DNS ierakstu uz serveri.
- Atvērti porti: 22 (SSH, tikai no administratoru tīkla), 80 un 443.

## 2. Sistēmas pakotnes

```bash
sudo apt update && sudo apt upgrade -y
sudo apt install -y postgresql nginx certbot python3-certbot-nginx ufw
# .NET 10 ASP.NET Core runtime (Microsoft pakotņu repozitorijs vai Ubuntu backports)
sudo apt install -y aspnetcore-runtime-10.0
```

## 3. PostgreSQL

```bash
sudo -u postgres psql <<'SQL'
CREATE ROLE examdesk LOGIN PASSWORD 'ŠEIT_GARA_NEJAUŠA_PAROLE';
CREATE DATABASE examdesk OWNER examdesk ENCODING 'UTF8';
SQL
```

PostgreSQL pēc noklusējuma klausās tikai `localhost` — tā arī jāatstāj.

## 4. Lietotnes publicēšana un kopēšana

Izstrādātāja datorā:

```powershell
dotnet publish src/ExamDesk.Server -c Release -r linux-x64 --self-contained false -o publish/server
```

Serverī:

```bash
sudo useradd --system --home /opt/examdesk --shell /usr/sbin/nologin examdesk
sudo mkdir -p /opt/examdesk && sudo chown examdesk:examdesk /opt/examdesk
# nokopējiet publish/server saturu uz /opt/examdesk (scp / rsync)
```

## 5. Konfigurācija (noslēpumi — vides mainīgajos)

`/etc/examdesk/examdesk.env` (tiesības `600`, īpašnieks `root`):

```ini
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__ExamDesk=Host=localhost;Database=examdesk;Username=examdesk;Password=ŠEIT_GARA_NEJAUŠA_PAROLE;Maximum Pool Size=200
Bootstrap__AdminUsername=admin
Bootstrap__AdminPassword=Pagaidu#Parole2026!
```

`Bootstrap__AdminPassword` tiek izmantota **tikai** tad, ja datubāzē vēl nav neviena lietotāja; izveidotajam administratoram
pirmajā pieteikšanās reizē parole obligāti jāmaina. Pēc pirmās palaišanas šo rindu dzēsiet.

Pārējie iestatījumi (`appsettings.json`): sesijas ilgums, bloķēšanas slieksnis, glabāšanas termiņi, pieprasījumu limiti.
Kestrel klausās tikai `http://127.0.0.1:5080` — tieši no interneta nav pieejams.

## 6. systemd serviss

`/etc/systemd/system/examdesk.service`:

```ini
[Unit]
Description=ExamDesk API
After=network.target postgresql.service

[Service]
User=examdesk
WorkingDirectory=/opt/examdesk
ExecStart=/usr/bin/dotnet /opt/examdesk/ExamDesk.Server.dll
EnvironmentFile=/etc/examdesk/examdesk.env
Restart=always
RestartSec=5
NoNewPrivileges=true
ProtectSystem=strict
ProtectHome=true
PrivateTmp=true

[Install]
WantedBy=multi-user.target
```

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now examdesk
curl http://127.0.0.1:5080/api/v1/health      # {"status":"ok"}
```

Pirmajā palaišanā serveris pats izveido datubāzes shēmu.

## 7. nginx un TLS sertifikāts

`/etc/nginx/sites-available/examdesk`:

```nginx
server {
    listen 80;
    server_name exam.example.edu;
    location / {
        proxy_pass         http://127.0.0.1:5080;
        proxy_set_header   Host $host;
        proxy_set_header   X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header   X-Forwarded-Proto $scheme;
        client_max_body_size 30m;
    }
}
```

```bash
sudo ln -s /etc/nginx/sites-available/examdesk /etc/nginx/sites-enabled/
sudo nginx -t && sudo systemctl reload nginx
sudo certbot --nginx -d exam.example.edu --redirect      # derīgs Let's Encrypt sertifikāts + HTTP→HTTPS
```

Ieteicams `/etc/letsencrypt/options-ssl-nginx.conf` atstāt ar TLS 1.2/1.3. Serveris sūta HSTS galveni.

## 8. Ugunsmūris

```bash
sudo ufw default deny incoming
sudo ufw allow from <ADMIN_TĪKLS> to any port 22 proto tcp
sudo ufw allow 80,443/tcp
sudo ufw enable
```

## 9. Datorprogrammas pieslēgšana serverim

Programmā: pieteikšanās ekrānā **Savienojuma iestatījumi** (zobrata ikona) → **Centrālais serveris** →
adrese `https://exam.example.edu` → **Pārbaudīt savienojumu** → **Lietot**.
Programma pieņem tikai `https://` adreses (izņēmums — `localhost` izstrādei) un derīgu TLS sertifikātu.

## 10. Uzraudzība un atjaunināšana

- Žurnāli: `journalctl -u examdesk -f`.
- Veselības pārbaude: `GET /api/v1/health` (piemērota uzraudzības sistēmām).
- Atjaunināšana: apturēt servisu → aizstāt `/opt/examdesk` failus → palaist servisu. Datu glabāšanas politika tiek
  piemērota automātiski reizi diennaktī (fona process `RetentionWorker`).
- Rezerves kopijas: skatīt [12. dokumentu](12-rezerves-kopijas.md).

## 11. Slodzes prasība (100 vienlaicīgi studenti)

Automātiskais tests `Hundred_students_take_a_test_concurrently` palaiž 100 vienlaicīgus klientus pret īsto serveri
(pieteikšanās, testa sākšana, 15 atbildes, iesniegšana — 1800 pieprasījumi). Pirms ekspluatācijas atkārtojiet slodzes
testu pret produkcijas vidi ar PostgreSQL (skatīt [10. dokumentu](10-testesanas-protokols.md)).
