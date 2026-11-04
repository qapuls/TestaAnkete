# 12. Rezerves kopēšanas un atjaunošanas instrukcija

## Glabāšanas politika

| Kopija | Glabāšanas termiņš |
|---|---|
| Ikdienas | 30 dienas |
| Iknedēļas | 6 mēneši |
| Ikmēneša | 5 gadi |

## A. Demonstrācijas / lokālā versija (SQLite)

Datubāze: `%LOCALAPPDATA%\ExamDesk\examdesk-demo.db`.

**Automātiski:** katrā programmas palaišanas reizē tiek izveidotas nepieciešamās kopijas mapē
`%LOCALAPPDATA%\ExamDesk\Backups\daily|weekly|monthly` un dzēstas kopijas, kuru termiņš beidzies.
Kopija tiek veidota ar SQLite Online Backup API — tā ir konsekventa arī tad, ja programma tobrīd raksta datus.

**Manuāli** (sistēmas administrators): **Iestatījumi → Rezerves kopijas un atjaunošana**

- **Izveidot kopiju tagad** — saglabā `.db` failu izvēlētajā vietā (ieteicams ārējā datu nesējā).
- **Atjaunot…** — izvēlieties `.db` failu. Programma pārbauda, vai tā ir ExamDesk datubāze, saglabā pašreizējās
  datubāzes drošības kopiju (`examdesk-demo.db.before-restore`), atjauno datus un restartējas.
- **Kopiju mape** — atver mapi ar automātiskajām kopijām.

## B. Centrālais serveris (PostgreSQL)

### Skripts `/usr/local/bin/examdesk-backup.sh`

```bash
#!/bin/bash
set -euo pipefail
DIR=/var/backups/examdesk
STAMP=$(date +%Y%m%d-%H%M%S)
mkdir -p $DIR/daily $DIR/weekly $DIR/monthly
FILE=$DIR/daily/examdesk-$STAMP.dump
sudo -u postgres pg_dump -Fc examdesk > "$FILE"
[ "$(date +%u)" = 7 ] && cp "$FILE" $DIR/weekly/
[ "$(date +%d)" = 01 ] && cp "$FILE" $DIR/monthly/
find $DIR/daily   -name '*.dump' -mtime +30   -delete
find $DIR/weekly  -name '*.dump' -mtime +183  -delete
find $DIR/monthly -name '*.dump' -mtime +1826 -delete
```

```bash
sudo chmod 700 /usr/local/bin/examdesk-backup.sh
echo '30 2 * * * root /usr/local/bin/examdesk-backup.sh' | sudo tee /etc/cron.d/examdesk-backup
sudo chmod 700 /var/backups/examdesk
```

Kopijas satur personas datus — tās jāšifrē, pārnesot uz citu vietu (piem. `gpg --symmetric` vai šifrēta krātuve), un
vismaz viena kopija jāglabā ārpus servera telpas (3-2-1 princips).

### Atjaunošana

```bash
sudo systemctl stop examdesk
sudo -u postgres dropdb examdesk
sudo -u postgres createdb -O examdesk examdesk
sudo -u postgres pg_restore -d examdesk --no-owner --role=examdesk /var/backups/examdesk/daily/examdesk-<datums>.dump
sudo systemctl start examdesk
curl http://127.0.0.1:5080/api/v1/health
```

## C. Atjaunošanas pārbaude (jāveic vismaz reizi ceturksnī)

1. Atjaunot jaunāko kopiju **testa** serverī vai atsevišķā datubāzē (`createdb examdesk_restore_test`).
2. Pārbaudīt, ka serveris startē un `/api/v1/health` atbild `ok`.
3. Pieteikties kā administrators un pārbaudīt: lietotāju skaitu, testu skaitu, pēdējos rezultātus, audita žurnāla pēdējo ierakstu.
4. Rezultātu ierakstīt testēšanas protokolā (datums, kopijas fails, pārbaudītājs, rezultāts).

Lokālās versijas atjaunošanas mehānisms (validācija, drošības kopija, atjaunošana) ir pārbaudīts izstrādes laikā;
skatīt [testēšanas protokolu](10-testesanas-protokols.md).
