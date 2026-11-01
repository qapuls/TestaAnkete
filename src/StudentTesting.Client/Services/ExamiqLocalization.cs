using System.Globalization;

namespace StudentTesting.Client.Services;

public static class ExamiqLocalization
{
    private static readonly IReadOnlyDictionary<string, (string Lv, string Ru)> Translations =
        new Dictionary<string, (string Lv, string Ru)>(StringComparer.Ordinal)
        {
            ["Welcome"] = ("Laipni lūdzam", "Добро пожаловать"),
            ["WORKSPACE"] = ("DARBA VIDE", "РАБОЧЕЕ ПРОСТРАНСТВО"),
            ["APP SETTINGS"] = ("LIETOTNES IESTATĪJUMI", "НАСТРОЙКИ ПРИЛОЖЕНИЯ"),
            ["OFFLINE DEMO"] = ("BEZSAISTES DEMO", "ДЕМО-РЕЖИМ"),
            ["INSTITUTION CONNECTION"] = ("SAVIENOJUMS AR IESTĀDI", "ПОДКЛЮЧЕНИЕ К УЧЕБНОМУ ЗАВЕДЕНИЮ"),
            ["INSTITUTION SIGN IN"] = ("IESTĀDES AUTORIZĀCIJA", "ВХОД В УЧЕБНОЕ ЗАВЕДЕНИЕ"),
            ["ACCOUNT SECURITY"] = ("KONTA DROŠĪBA", "БЕЗОПАСНОСТЬ УЧЁТНОЙ ЗАПИСИ"),
            ["PROFILE"] = ("PROFILS", "ПРОФИЛЬ"),
            ["STUDENT"] = ("STUDENTS", "СТУДЕНТ"),
            ["SYSTEM ADMINISTRATOR"] = ("SISTĒMAS ADMINISTRATORS", "СИСТЕМНЫЙ АДМИНИСТРАТОР"),
            ["TEST ADMINISTRATOR"] = ("TESTU ADMINISTRATORS", "АДМИНИСТРАТОР ТЕСТОВ"),
            ["TEACHER / OBSERVER"] = ("PASNIEDZĒJS / NOVĒROTĀJS", "ПРЕПОДАВАТЕЛЬ / НАБЛЮДАТЕЛЬ"),
            ["ACCOUNT"] = ("KONTS", "АККАУНТ"),
            ["DEMO ·"] = ("DEMO ·", "ДЕМО ·"),
            ["DEMO · STUDENT"] = ("DEMO · STUDENTS", "ДЕМО · СТУДЕНТ"),
            ["DEMO · TEST IN PROGRESS"] = ("DEMO · PĀRBAUDES IZPILDE", "ДЕМО · ТЕСТ ВЫПОЛНЯЕТСЯ"),
            ["TEST IN PROGRESS"] = ("PĀRBAUDES IZPILDE", "ТЕСТ ВЫПОЛНЯЕТСЯ"),
            ["QR SCANNER"] = ("QR SKENERIS", "QR-СКАНЕР"),
            ["Try Demo"] = ("Izmēģināt demo", "Попробовать демо"),
            ["Connect to Institution"] = ("Pievienoties iestādei", "Подключиться к учебному заведению"),
            ["Choose how to continue"] = ("Izvēlieties, kā turpināt", "Выберите способ продолжить"),
            ["Timed tests"] = ("Testi ar laika ierobežojumu", "Тесты с таймером"),
            ["Instant results"] = ("Tūlītēji rezultāti", "Мгновенные результаты"),
            ["Private demo"] = ("Privāts demo režīms", "Локальный демо-режим"),
            ["Exams, made clearer."] = ("Pārbaudes darbi — vienkāršāk.", "Тестирование — понятно и просто."),
            ["A focused assessment app for students and educators. Start with a complete offline demo or connect to your institution."] =
                ("Pārdomāta pārbaudes darbu lietotne studentiem un mācībspēkiem. Izmēģiniet demo bez interneta vai pievienojieties savai iestādei.",
                 "Приложение для тестирования студентов и преподавателей. Начните с полноценного офлайн-демо или подключитесь к своему учебному заведению."),
            ["Choose how to continue"] = ("Izvēlieties, kā turpināt", "Выберите, как продолжить"),
            ["No server or internet required. Demo accounts, tests and results stay on this device."] =
                ("Serveris un internets nav vajadzīgs. Demo konti, testi un rezultāti tiek saglabāti šajā ierīcē.",
                 "Сервер и интернет не нужны. Демо-аккаунты, тесты и результаты сохраняются на этом устройстве."),
            ["No server or internet required. Demo accounts, tests and results stay on this device."] =
                ("Serveris un internets nav vajadzīgs. Demo konti, testi un rezultāti tiek saglabāti šajā ierīcē.",
                 "Сервер и интернет не нужны. Демо-аккаунты, тесты и результаты сохраняются на этом устройстве."),
            ["Demo data stays on this device and does not sync to your institution or other devices."] =
                ("Demo dati tiek glabāti tikai šajā ierīcē un netiek sinhronizēti ar iestādi vai citām ierīcēm.",
                 "Демо-данные хранятся только на этом устройстве и не синхронизируются с учебным заведением или другими устройствами."),
            ["Choose a demo account."] = ("Izvēlieties demo kontu.", "Выберите демо-аккаунт."),
            ["Select a role to open its workspace. No email or password is needed."] =
                ("Izvēlieties lomu, lai atvērtu tās darba vidi. E-pasts un parole nav nepieciešami.",
                 "Выберите роль, чтобы открыть соответствующее рабочее пространство. Почта и пароль не нужны."),
            ["Demo activity is saved locally on this device and is not shared or synchronized."] =
                ("Demo darbības tiek saglabātas tikai šajā ierīcē un netiek kopīgotas vai sinhronizētas.",
                 "Демо-действия сохраняются только на этом устройстве, не передаются и не синхронизируются."),
            ["Student"] = ("Students", "Студент"),
            ["Teacher / Observer"] = ("Pasniedzējs / novērotājs", "Преподаватель / наблюдатель"),
            ["Test Administrator"] = ("Testu administrators", "Администратор тестов"),
            ["System Administrator"] = ("Sistēmas administrators", "Системный администратор"),
            ["Take assigned tests, track scores and review answers."] =
                ("Pildiet piešķirtos testus, sekojiet rezultātiem un pārskatiet atbildes.",
                 "Проходите назначенные тесты, следите за результатами и разбирайте ответы."),
            ["Review student outcomes and export results."] =
                ("Pārskatiet studentu rezultātus un eksportējiet tos.",
                 "Просматривайте результаты студентов и экспортируйте их."),
            ["Create tests, import Excel and issue QR invites."] =
                ("Veidojiet testus, importējiet Excel failus un izsniedziet QR ielūgumus.",
                 "Создавайте тесты, импортируйте Excel-файлы и выдавайте QR-приглашения."),
            ["Explore all demo administration features."] =
                ("Izmēģiniet visas demo administrēšanas iespējas.",
                 "Изучите все демонстрационные функции администрирования."),
            ["Continue as Student"] = ("Turpināt kā studentam", "Продолжить как студент"),
            ["Continue as Teacher / Observer"] = ("Turpināt kā pasniedzējam / novērotājam", "Продолжить как преподаватель / наблюдатель"),
            ["Continue as Test Administrator"] = ("Turpināt kā testu administratoram", "Продолжить как администратор тестов"),
            ["Continue as System Administrator"] = ("Turpināt kā sistēmas administratoram", "Продолжить как системный администратор"),
            ["Create a local demo student"] = ("Izveidot lokālu demo studenta kontu", "Создать локальный демо-аккаунт студента"),
            ["Back to Welcome"] = ("Atpakaļ uz sākumu", "На экран приветствия"),
            ["Back to welcome"] = ("Atpakaļ uz sākumu", "Вернуться на экран приветствия"),
            ["Back to demo accounts"] = ("Atpakaļ uz demo kontiem", "Назад к демо-аккаунтам"),
            ["Create a demo student."] = ("Izveidojiet demo studenta kontu.", "Создайте демо-аккаунт студента."),
            ["This optional account is stored only on this device. It is not an institution account."] =
                ("Šis papildu konts tiek glabāts tikai šajā ierīcē. Tas nav iestādes konts.",
                 "Этот дополнительный аккаунт хранится только на устройстве и не является аккаунтом учебного заведения."),
            ["Create demo student"] = ("Izveidot demo studenta kontu", "Создать демо-аккаунт студента"),
            ["12+ characters with mixed character types"] =
                ("Vismaz 12 rakstzīmes, izmantojot dažādu veidu rakstzīmes",
                 "Не менее 12 символов разных типов"),
            ["Demo passwords are hashed and saved only in the local app database."] =
                ("Demo paroles tiek jauktas un saglabātas tikai lietotnes lokālajā datubāzē.",
                 "Демо-пароли хранятся в виде хеша только в локальной базе приложения."),
            ["INVITATION VERIFIED"] = ("IELŪGUMS APSTIPRINĀTS", "ПРИГЛАШЕНИЕ ПОДТВЕРЖДЕНО"),
            ["Name"] = ("Vārds", "Имя"),
            ["Full name"] = ("Vārds un uzvārds", "Имя и фамилия"),
            ["Email"] = ("E-pasts", "Электронная почта"),
            ["Password"] = ("Parole", "Пароль"),
            ["Confirm password"] = ("Apstipriniet paroli", "Подтвердите пароль"),
            ["The passwords do not match."] = ("Paroles nesakrīt.", "Пароли не совпадают."),
            ["Your learning space."] = ("Jūsu mācību vide.", "Ваше учебное пространство."),
            ["Your tests."] = ("Jūsu testi.", "Ваши тесты."),
            ["Your results."] = ("Jūsu rezultāti.", "Ваши результаты."),
            ["See what's next, continue an assigned test and keep track of your progress."] =
                ("Uzziniet, kas jādara tālāk, turpiniet testu un sekojiet savam progresam.",
                 "Узнайте, что делать дальше, продолжите назначенный тест и следите за прогрессом."),
            ["Open an assigned assessment or redeem an invitation code."] =
                ("Atveriet piešķirto pārbaudes darbu vai ievadiet ielūguma kodu.",
                 "Откройте назначенный тест или активируйте код приглашения."),
            ["Review your scores and revisit submitted answers."] =
                ("Pārskatiet rezultātus un iesniegtās atbildes.",
                 "Просматривайте результаты и ответы по завершённым тестам."),
            ["Find an assigned test or enter a QR invitation."] =
                ("Atrodiet piešķirto testu vai ievadiet QR ielūguma kodu.",
                 "Найдите назначенный тест или введите код QR-приглашения."),
            ["Review scores and see which answers need another look."] =
                ("Pārskatiet rezultātus un noskaidrojiet, kuras atbildes jāatkārto.",
                 "Посмотрите результаты и узнайте, какие ответы стоит повторить."),
            ["Open tests"] = ("Atvērt testus", "Открыть тесты"),
            ["View results"] = ("Skatīt rezultātus", "Посмотреть результаты"),
            ["JOIN A TEST"] = ("PIEVIENOTIES TESTAM", "ПЕРЕЙТИ К ТЕСТУ"),
            ["AVAILABLE TESTS"] = ("PIEEJAMIE TESTI", "ДОСТУПНЫЕ ТЕСТЫ"),
            ["YOUR RESULTS"] = ("JŪSU REZULTĀTI", "ВАШИ РЕЗУЛЬТАТЫ"),
            ["Invitation code"] = ("Ielūguma kods", "Код приглашения"),
            ["Paste the code from your QR invitation"] = ("Ielīmējiet QR ielūguma kodu", "Вставьте код из QR-приглашения"),
            ["Redeem code"] = ("Aktivizēt kodu", "Активировать код"),
            ["Scan QR"] = ("Skenēt QR kodu", "Сканировать QR-код"),
            ["Scan the QR code with a phone camera, then paste its invitation code here."] =
                ("Skenējiet QR kodu ar tālruņa kameru un ielīmējiet saņemto ielūguma kodu šeit.",
                 "Отсканируйте QR-код камерой телефона и вставьте полученный код приглашения сюда."),
            ["No tests available. Redeem an invitation code to unlock an assigned test."] =
                ("Testu nav. Ievadiet ielūguma kodu, lai piekļūtu piešķirtajam testam.",
                 "Доступных тестов нет. Активируйте код приглашения, чтобы открыть назначенный тест."),
            ["Completed tests and scores will appear here."] =
                ("Šeit būs redzami pabeigtie testi un rezultāti.",
                 "Здесь появятся завершённые тесты и результаты."),
            ["Review answers"] = ("Pārskatīt atbildes", "Разобрать ответы"),
            ["Start test"] = ("Sākt testu", "Начать тест"),
            ["Redeem code"] = ("Aktivizēt kodu", "Активировать код"),
            ["Invitation accepted: {0}."] = ("Ielūgums pieņemts: {0}.", "Приглашение принято: {0}."),
            ["Your workspace."] = ("Jūsu darba vide.", "Ваше рабочее пространство."),
            ["Manage assessments and review student progress."] =
                ("Pārvaldiet testus un pārskatiet studentu progresu.",
                 "Управляйте тестами и следите за успеваемостью студентов."),
            ["Results overview."] = ("Rezultātu pārskats.", "Обзор результатов."),
            ["Review student performance and export records."] =
                ("Pārskatiet studentu sniegumu un eksportējiet datus.",
                 "Анализируйте результаты студентов и экспортируйте данные."),
            ["Test library."] = ("Testu bibliotēka.", "Библиотека тестов."),
            ["Create, update and prepare assessments for students."] =
                ("Veidojiet, labojiet un sagatavojiet testus studentiem.",
                 "Создавайте, редактируйте и подготавливайте тесты для студентов."),
            ["Student results."] = ("Studentu rezultāti.", "Результаты студентов."),
            ["Filter submissions, review outcomes and export records."] =
                ("Filtrējiet iesniegumus, pārskatiet rezultātus un eksportējiet datus.",
                 "Фильтруйте отправленные работы, проверяйте результаты и экспортируйте данные."),
            ["Demo users."] = ("Demo lietotāji.", "Демо-пользователи."),
            ["Explore role-based accounts in this local workspace."] =
                ("Izmēģiniet dažādu lomu kontus šajā lokālajā vidē.",
                 "Изучите аккаунты с разными ролями в локальной среде."),
            ["Performance insights."] = ("Snieguma analīze.", "Аналитика результатов."),
            ["Review test activity and student outcomes."] =
                ("Pārskatiet testu aktivitāti un studentu rezultātus.",
                 "Анализируйте активность тестов и результаты студентов."),
            ["ACTIVE TESTS"] = ("AKTĪVIE TESTI", "АКТИВНЫЕ ТЕСТЫ"),
            ["SUBMISSIONS"] = ("IESNIEGTIE DARBI", "ОТПРАВЛЕННЫЕ РАБОТЫ"),
            ["DEMO ACCOUNTS"] = ("DEMO KONTI", "ДЕМО-АККАУНТЫ"),
            ["AVERAGE SCORE"] = ("VIDĒJAIS REZULTĀTS", "СРЕДНИЙ РЕЗУЛЬТАТ"),
            ["Scores will appear here after students submit their tests."] =
                ("Rezultāti būs redzami pēc tam, kad studenti iesniegs testus.",
                 "Результаты появятся после того, как студенты отправят тесты."),
            ["Based on {0} submitted test{1}."] = ("Pamatojoties uz {0} iesniegtajiem testiem.", "По {0} отправленным тестам."),
            ["Manage tests"] = ("Pārvaldīt testus", "Управлять тестами"),
            ["Review results"] = ("Pārskatīt rezultātus", "Просмотреть результаты"),
            ["Manage users"] = ("Pārvaldīt lietotājus", "Управлять пользователями"),
            ["Tests"] = ("Testi", "Тесты"),
            ["Results"] = ("Rezultāti", "Результаты"),
            ["Users"] = ("Lietotāji", "Пользователи"),
            ["Analytics"] = ("Analītika", "Аналитика"),
            ["Overview"] = ("Pārskats", "Обзор"),
            ["Settings"] = ("Iestatījumi", "Настройки"),
            ["Profile"] = ("Profils", "Профиль"),
            ["Institution"] = ("Iestāde", "Учебное заведение"),
            ["Institution account"] = ("Iestādes konts", "Аккаунт учебного заведения"),
            ["Local demo"] = ("Lokālais demo", "Локальное демо"),
            ["Sign out"] = ("Izrakstīties", "Выйти"),
            ["Exit demo"] = ("Iziet no demo", "Выйти из демо"),
            ["Your account."] = ("Jūsu konts.", "Ваша учётная запись."),
            ["Review the account currently open in Examiq."] =
                ("Pārskatiet Examiq pašlaik atvērto kontu.",
                 "Просмотрите аккаунт, открытый в Examiq."),
            ["Local demo account · stored on this device"] =
                ("Lokāls demo konts · saglabāts šajā ierīcē",
                 "Локальный демо-аккаунт · хранится на этом устройстве"),
            ["Institution account · Microsoft Entra ID"] =
                ("Iestādes konts · Microsoft Entra ID",
                 "Аккаунт учебного заведения · Microsoft Entra ID"),
            ["Institution account · Examiq"] =
                ("Iestādes konts · Examiq",
                 "Аккаунт учебного заведения · Examiq"),
            ["Change password"] = ("Mainīt paroli", "Изменить пароль"),
            ["Switch demo account"] = ("Mainīt demo kontu", "Сменить демо-аккаунт"),
            ["Make Examiq yours."] = ("Pielāgojiet Examiq sev.", "Настройте Examiq под себя."),
            ["Adjust how Examiq looks and how it stores local preferences."] =
                ("Pielāgojiet Examiq izskatu un lokālos iestatījumus.",
                 "Настройте внешний вид Examiq и локальные параметры."),
            ["Appearance"] = ("Izskats", "Внешний вид"),
            ["Examiq uses the theme selected here and does not follow the Windows or Android system theme."] =
                ("Examiq izmanto šeit izvēlēto motīvu, nevis Windows vai Android sistēmas motīvu.",
                 "Examiq использует выбранную здесь тему и не зависит от системной темы Windows или Android."),
            ["Light"] = ("Gaišs", "Светлая"),
            ["Dark"] = ("Tumšs", "Тёмная"),
            ["Light theme"] = ("Gaišais motīvs", "Светлая тема"),
            ["Dark theme"] = ("Tumšais motīvs", "Тёмная тема"),
            ["Light theme  ·  Selected"] = ("Gaišais motīvs · izvēlēts", "Светлая тема · выбрана"),
            ["Dark theme  ·  Selected"] = ("Tumšais motīvs · izvēlēts", "Тёмная тема · выбрана"),
            ["LANGUAGE"] = ("VALODA", "ЯЗЫК"),
            ["App language"] = ("Lietotnes valoda", "Язык приложения"),
            ["NOTIFICATIONS"] = ("PAZIŅOJUMI", "УВЕДОМЛЕНИЯ"),
            ["Show optional tips and demo notices"] = ("Rādīt papildu padomus un demo paziņojumus", "Показывать подсказки и демо-уведомления"),
            ["Important errors, security messages and test status are always shown."] =
                ("Svarīgi kļūdu, drošības un testa statusa paziņojumi vienmēr tiek rādīti.",
                 "Важные сообщения об ошибках, безопасности и статусе теста показываются всегда."),
            ["ACCOUNT"] = ("KONTS", "АККАУНТ"),
            ["This demo account does not authenticate with or synchronize to an institution."] =
                ("Šis demo konts nepieslēdzas iestādei un netiek ar to sinhronizēts.",
                 "Этот демо-аккаунт не подключается к учебному заведению и не синхронизируется с ним."),
            ["PRIVACY"] = ("PRIVĀTUMS", "КОНФИДЕНЦИАЛЬНОСТЬ"),
            ["Demo users, tests and results are stored in this app's local database on this device. They are not uploaded or synchronized."] =
                ("Demo lietotāji, testi un rezultāti tiek glabāti šīs lietotnes lokālajā datubāzē šajā ierīcē. Tie netiek augšupielādēti vai sinhronizēti.",
                 "Демо-пользователи, тесты и результаты хранятся в локальной базе приложения на этом устройстве. Они не загружаются на сервер и не синхронизируются."),
            ["Your institution manages production account data and test results. Contact its administrator for data access or deletion requests."] =
                ("Iestāde pārvalda produkcijas kontu datus un testu rezultātus. Lai piekļūtu datiem vai pieprasītu to dzēšanu, sazinieties ar administratoru.",
                 "Данные рабочих аккаунтов и результаты тестов контролирует учебное заведение. Для доступа к данным или запроса на удаление обратитесь к администратору."),
            ["APPLICATION"] = ("LIETOTNE", "ПРИЛОЖЕНИЕ"),
            ["LOCAL DEMO DATA"] = ("LOKĀLIE DEMO DATI", "ЛОКАЛЬНЫЕ ДЕМО-ДАННЫЕ"),
            ["Reset demonstration workspace"] = ("Atjaunot demo darba vidi", "Сбросить демо-среду"),
            ["Replace locally saved demo users, tests, invitations and results with the original sample data."] =
                ("Aizstāt lokāli saglabātos demo lietotājus, testus, ielūgumus un rezultātus ar sākotnējiem parauga datiem.",
                 "Заменить локальные демо-аккаунты, тесты, приглашения и результаты исходными демонстрационными данными."),
            ["Reset demo data"] = ("Atiestatīt demo datus", "Сбросить демо-данные"),
            ["Reset demo data?"] = ("Atiestatīt demo datus?", "Сбросить демо-данные?"),
            ["This permanently removes local demo changes and restores the original sample workspace."] =
                ("Šī darbība neatgriezeniski dzēsīs lokālās demo izmaiņas un atjaunos sākotnējo parauga vidi.",
                 "Это действие безвозвратно удалит локальные изменения и восстановит исходную демо-среду."),
            ["Reset data"] = ("Atiestatīt datus", "Сбросить данные"),
            ["Demo workspace restored to its original sample data."] =
                ("Demo darba vide ir atjaunota ar sākotnējiem datiem.",
                 "Демо-среда восстановлена до исходного состояния."),
            ["Demo data could not be reset: {0}"] = ("Neizdevās atiestatīt demo datus: {0}", "Не удалось сбросить демо-данные: {0}"),
            ["Back to Overview"] = ("Atpakaļ uz pārskatu", "Вернуться к обзору"),
            ["Back to Profile"] = ("Atpakaļ uz profilu", "Вернуться в профиль"),
            ["Cancel"] = ("Atcelt", "Отмена"),
            ["Continue"] = ("Turpināt", "Продолжить"),
            ["Confirm"] = ("Apstiprināt", "Подтвердить"),
            ["Yes"] = ("Jā", "Да"),
            ["No"] = ("Nē", "Нет"),
            ["TIME REMAINING"] = ("ATLICIS LAIKS", "ОСТАЛОСЬ ВРЕМЕНИ"),
            ["TIME REMAINING  ·  "] = ("ATLICIS LAIKS · ", "ОСТАЛОСЬ ВРЕМЕНИ · "),
            ["QUESTION"] = ("JAUTĀJUMS", "ВОПРОС"),
            ["Your answers are saved as you go. Once submitted, they cannot be changed."] =
                ("Atbildes tiek saglabātas darba gaitā. Pēc iesniegšanas tās vairs nevar mainīt.",
                 "Ответы сохраняются по мере прохождения. После отправки их нельзя изменить."),
            ["Previous"] = ("Iepriekšējais", "Назад"),
            ["Next question"] = ("Nākamais jautājums", "Следующий вопрос"),
            ["Submit test"] = ("Iesniegt testu", "Отправить тест"),
            ["Submit this test?"] = ("Iesniegt šo testu?", "Отправить тест?"),
            ["After submission, your answers cannot be changed."] =
                ("Pēc iesniegšanas atbildes vairs nevarēs mainīt.",
                 "После отправки ответы нельзя будет изменить."),
            ["Test submitted"] = ("Tests iesniegts", "Тест отправлен"),
            ["correct"] = ("pareizi", "верно"),
            ["Correct answer"] = ("Pareizā atbilde", "Правильный ответ"),
            ["Your answer"] = ("Jūsu atbilde", "Ваш ответ"),
            ["No answer"] = ("Nav atbildes", "Нет ответа"),
            ["Back to my tests"] = ("Atpakaļ pie testiem", "Вернуться к тестам"),
            ["Back to my results"] = ("Atpakaļ pie rezultātiem", "Вернуться к результатам"),
            ["CREATE TEST"] = ("IZVEIDOT TESTU", "СОЗДАТЬ ТЕСТ"),
            ["MANAGE TESTS"] = ("PĀRVALDĪT TESTUS", "УПРАВЛЯТЬ ТЕСТАМИ"),
            ["STUDENT RESULTS"] = ("STUDENTU REZULTĀTI", "РЕЗУЛЬТАТЫ СТУДЕНТОВ"),
            ["DEMO USER DIRECTORY"] = ("DEMO LIETOTĀJU SARAKSTS", "СПИСОК ДЕМО-ПОЛЬЗОВАТЕЛЕЙ"),
            ["CREATE ACCOUNT"] = ("IZVEIDOT KONTU", "СОЗДАТЬ АККАУНТ"),
            ["Test title"] = ("Testa nosaukums", "Название теста"),
            ["Duration in minutes"] = ("Ilgums minūtēs", "Длительность в минутах"),
            ["Maximum attempts"] = ("Maksimālais mēģinājumu skaits", "Максимальное число попыток"),
            ["Title"] = ("Nosaukums", "Название"),
            ["Time limit"] = ("Laika ierobežojums", "Лимит времени"),
            ["Attempts per student"] = ("Mēģinājumi vienam studentam", "Попыток на студента"),
            ["Require one-time QR invitation"] = ("Nepieciešams vienreizējs QR ielūgums", "Требовать одноразовое QR-приглашение"),
            ["Require QR invitation"] = ("Nepieciešams QR ielūgums", "Требовать QR-приглашение"),
            ["Create test"] = ("Izveidot testu", "Создать тест"),
            ["Save test settings"] = ("Saglabāt testa iestatījumus", "Сохранить настройки теста"),
            ["Import Excel"] = ("Importēt Excel", "Импортировать Excel"),
            ["Create QR"] = ("Izveidot QR kodu", "Создать QR-код"),
            ["Deactivate test"] = ("Deaktivizēt testu", "Деактивировать тест"),
            ["Deactivate this test?"] = ("Deaktivizēt šo testu?", "Деактивировать этот тест?"),
            ["Deactivate"] = ("Deaktivizēt", "Деактивировать"),
            ["No tests yet. Create one above."] = ("Testu vēl nav. Izveidojiet pirmo testu.", "Тестов пока нет. Создайте первый тест."),
            ["Create a QR invitation"] = ("Izveidot QR ielūgumu", "Создать QR-приглашение"),
            ["Choose how long this one-time code remains valid."] =
                ("Izvēlieties, cik ilgi būs derīgs šis vienreizējais kods.",
                 "Укажите срок действия одноразового кода."),
            ["Minutes (1–1440)"] = ("Minūtes (1–1440)", "Минуты (1–1440)"),
            ["Create invitation"] = ("Izveidot ielūgumu", "Создать приглашение"),
            ["Import questions"] = ("Importēt jautājumus", "Импортировать вопросы"),
            ["Select a test workbook (.xlsx)"] = ("Izvēlieties testa Excel failu (.xlsx)", "Выберите файл теста (.xlsx)"),
            ["Questions imported successfully."] = ("Jautājumi ir veiksmīgi importēti.", "Вопросы успешно импортированы."),
            ["CREATE ACCOUNT"] = ("IZVEIDOT KONTU", "СОЗДАТЬ АККАУНТ"),
            ["Student ID"] = ("Studenta ID", "ID студента"),
            ["Student ID (optional)"] = ("Studenta ID (nav obligāts)", "ID студента (необязательно)"),
            ["Choose role"] = ("Izvēlieties lomu", "Выберите роль"),
            ["Create account"] = ("Izveidot kontu", "Создать аккаунт"),
            ["Confirm temporary password"] = ("Apstipriniet pagaidu paroli", "Подтвердите временный пароль"),
            ["Temporary password (12+ characters)"] = ("Pagaidu parole (vismaz 12 rakstzīmes)", "Временный пароль (не менее 12 символов)"),
            ["Demo password"] = ("Demo parole", "Демо-пароль"),
            ["The passwords do not match."] = ("Paroles nesakrīt.", "Пароли не совпадают."),
            ["Account created."] = ("Konts ir izveidots.", "Аккаунт создан."),
            ["Settings saved."] = ("Iestatījumi saglabāti.", "Настройки сохранены."),
            ["Test created. Import an Excel question sheet to add its questions."] =
                ("Tests izveidots. Importējiet Excel failu ar jautājumiem, lai tos pievienotu.",
                 "Тест создан. Импортируйте Excel-файл с вопросами, чтобы добавить их."),
            ["Test settings saved."] = ("Testa iestatījumi saglabāti.", "Настройки теста сохранены."),
            ["Correct option"] = ("Pareizā atbilde", "Правильный вариант"),
            ["No results found."] = ("Rezultāti nav atrasti.", "Результаты не найдены."),
            ["Export CSV"] = ("Eksportēt CSV", "Экспортировать CSV"),
            ["Export Excel"] = ("Eksportēt Excel", "Экспортировать Excel"),
            ["Change password."] = ("Mainiet paroli.", "Измените пароль."),
            ["Use at least 12 characters with uppercase, lowercase, a number and a symbol."] =
                ("Izmantojiet vismaz 12 rakstzīmes: lielos un mazos burtus, ciparu un speciālo rakstzīmi.",
                 "Используйте не менее 12 символов: заглавные и строчные буквы, цифру и специальный символ."),
            ["Current password"] = ("Pašreizējā parole", "Текущий пароль"),
            ["New password"] = ("Jaunā parole", "Новый пароль"),
            ["Confirm new password"] = ("Apstipriniet jauno paroli", "Подтвердите новый пароль"),
            ["The new passwords do not match."] = ("Jaunās paroles nesakrīt.", "Новые пароли не совпадают."),
            ["Update password"] = ("Atjaunināt paroli", "Обновить пароль"),
            ["Password updated."] = ("Parole ir atjaunināta.", "Пароль обновлён."),
            ["Complete Microsoft sign-in"] = ("Pabeigt Microsoft pierakstīšanos", "Завершить вход через Microsoft"),
            ["Waiting for Microsoft sign-in approval..."] =
                ("Gaida Microsoft pierakstīšanās apstiprinājumu...",
                 "Ожидается подтверждение входа через Microsoft..."),
            ["Back"] = ("Atpakaļ", "Назад"),
            ["Back to Overview"] = ("Atpakaļ uz pārskatu", "Вернуться к обзору"),
            ["Back to server sign-in"] = ("Atpakaļ uz iestādes pierakstīšanos", "Назад ко входу в систему"),
            ["Connected server"] = ("Pievienotais serveris", "Подключённый сервер"),
            ["Institution API address"] = ("Iestādes API adrese", "Адрес API учебного заведения"),
            ["No address yet? Ask your institution administrator. Examiq does not connect to a demo or placeholder server."] =
                ("Vēl nav adreses? Jautājiet iestādes administratoram. Examiq nepievienojas demonstrācijas vai fiktīvam serverim.",
                 "Нет адреса? Обратитесь к администратору учебного заведения. Examiq не подключается к демонстрационному или фиктивному серверу."),
            ["Continue"] = ("Turpināt", "Продолжить"),
            ["Welcome back."] = ("Prieks jūs atkal redzēt.", "С возвращением."),
            ["Sign in with your individual institution account to continue."] =
                ("Lai turpinātu, pierakstieties ar savu iestādes kontu.",
                 "Чтобы продолжить, войдите с учётной записью учебного заведения."),
            ["Institution account"] = ("Iestādes konts", "Аккаунт учебного заведения"),
            ["Sign in"] = ("Pierakstīties", "Войти"),
            ["Connect your institution."] = ("Pievienojieties savai iestādei.", "Подключитесь к своему учебному заведению."),
            ["Use the secure Examiq connection address provided by your school or university."] =
                ("Izmantojiet drošo Examiq savienojuma adresi, ko nodrošina jūsu skola vai augstskola.",
                 "Используйте защищённый адрес Examiq, предоставленный вашей школой или университетом."),
            ["Institution API address"] = ("Iestādes API adrese", "Адрес API учебного заведения"),
            ["No address yet? Ask your institution administrator. Examiq does not connect to a demo or placeholder server."] =
                ("Vēl nav adreses? Jautājiet iestādes administratoram. Examiq nepievienojas demo vai fiktīvam serverim.",
                 "Нет адреса? Обратитесь к администратору. Examiq не подключается к демонстрационному или фиктивному серверу."),
            ["Welcome back."] = ("Prieks jūs atkal redzēt.", "С возвращением."),
            ["Sign in with your individual institution account to continue."] =
                ("Lai turpinātu, pierakstieties ar savu individuālo iestādes kontu.",
                 "Чтобы продолжить, войдите с индивидуальной учётной записью учебного заведения."),
            ["Connected server  ·  "] = ("Pievienotais serveris · ", "Подключённый сервер · "),
            ["Institution account"] = ("Iestādes konts", "Аккаунт учебного заведения"),
            ["Your password"] = ("Jūsu parole", "Ваш пароль"),
            ["OR SIGN IN WITH YOUR INSTITUTION ACCOUNT"] =
                ("VAI PIERAKSTIETIES AR IESTĀDES KONTU", "ИЛИ ВОЙДИТЕ С АККАУНТОМ УЧЕБНОГО ЗАВЕДЕНИЯ"),
            ["Microsoft 365 / Entra ID"] = ("Microsoft 365 / Entra ID", "Microsoft 365 / Entra ID"),
            ["Use the tenant and application IDs provided by your institution. No Microsoft password is stored in this app."] =
                ("Izmantojiet iestādes norādītos nomnieka un lietotnes ID. Microsoft parole šajā lietotnē netiek saglabāta.",
                 "Используйте ID клиента и приложения, предоставленные учебным заведением. Пароль Microsoft не сохраняется в приложении."),
            ["Tenant ID"] = ("Nomnieka ID", "ID клиента"),
            ["Application (client) ID"] = ("Lietotnes (klienta) ID", "ID приложения (клиента)"),
            ["Change institution address"] = ("Mainīt iestādes adresi", "Изменить адрес учебного заведения"),
            ["Local accounts are created by a system administrator. Student self-registration uses an assigned institution Microsoft account."] =
                ("Lokālos kontus izveido sistēmas administrators. Studentu pašreģistrācijai izmanto iestādes piešķirtu Microsoft kontu.",
                 "Локальные аккаунты создаёт системный администратор. Для самостоятельной регистрации студента используется аккаунт Microsoft, выданный учебным заведением."),
            ["Enter the tenant ID and public application client ID from your institution."] =
                ("Ievadiet iestādes norādīto nomnieka ID un publiskās lietotnes klienta ID.",
                 "Введите ID клиента и публичного приложения, предоставленные учебным заведением."),
            ["Complete Microsoft sign-in"] = ("Pabeigt Microsoft pierakstīšanos", "Завершить вход через Microsoft"),
            ["This device does not have a supported camera. Paste the invitation code instead."] =
                ("Šai ierīcei nav atbalstītas kameras. Tā vietā ielīmējiet ielūguma kodu.",
                 "На устройстве нет совместимой камеры. Вместо этого вставьте код приглашения."),
            ["Camera permission is needed to scan an invitation QR code."] =
                ("Lai skenētu QR ielūgumu, nepieciešama atļauja izmantot kameru.",
                 "Для сканирования QR-приглашения требуется разрешение на использование камеры."),
            ["Enter the code from your QR invitation."] =
                ("Ievadiet QR ielūguma kodu.", "Введите код из QR-приглашения."),
            ["Test complete."] = ("Tests pabeigts.", "Тест завершён."),
            ["ANSWER REVIEW"] = ("ATBILŽU PĀRSKATS", "РАЗБОР ОТВЕТОВ"),
            ["Correct answer"] = ("Pareizā atbilde", "Правильный ответ"),
            ["Your answer"] = ("Jūsu atbilde", "Ваш ответ"),
            ["Not answered"] = ("Nav atbildēts", "Нет ответа"),
            ["TEST RESULT"] = ("TESTA REZULTĀTS", "РЕЗУЛЬТАТ ТЕСТА"),
            ["In progress"] = ("Procesā", "В процессе"),
            ["Local demo workspace · Changes are saved on this device and are not synchronized."] =
                ("Lokālā demo vide · Izmaiņas tiek saglabātas šajā ierīcē un netiek sinhronizētas.",
                 "Локальная демо-среда · Изменения сохраняются на этом устройстве и не синхронизируются."),
            ["Create tests, import questions and manage QR invitations."] =
                ("Veidojiet testus, importējiet jautājumus un pārvaldiet QR ielūgumus.",
                 "Создавайте тесты, импортируйте вопросы и управляйте QR-приглашениями."),
            ["Filter submissions and export student results."] =
                ("Filtrējiet iesniegumus un eksportējiet studentu rezultātus.",
                 "Фильтруйте отправленные работы и экспортируйте результаты студентов."),
            ["Manage demo accounts and inspect each role."] =
                ("Pārvaldiet demo kontus un apskatiet katru lomu.",
                 "Управляйте демо-аккаунтами и изучайте доступные роли."),
            ["Production user accounts are managed by your institution administrator."] =
                ("Produkcijas kontus pārvalda jūsu iestādes administrators.",
                 "Рабочими аккаунтами управляет администратор учебного заведения."),
            ["The production user directory is managed by your institution administrator."] =
                ("Produkcijas lietotāju sarakstu pārvalda iestādes administrators.",
                 "Списком рабочих пользователей управляет администратор учебного заведения."),
            ["Create tests, import Excel and issue QR invites."] =
                ("Veidojiet testus, importējiet Excel failus un izsniedziet QR ielūgumus.",
                 "Создавайте тесты, импортируйте Excel-файлы и выдавайте QR-приглашения."),
            ["Manage your tests, invitations and student access."] =
                ("Pārvaldiet testus, ielūgumus un studentu piekļuvi.",
                 "Управляйте тестами, приглашениями и доступом студентов."),
            ["Review student performance and export records."] =
                ("Pārskatiet studentu sniegumu un eksportējiet datus.",
                 "Анализируйте результаты студентов и экспортируйте данные."),
            ["Manage assessments and review student progress."] =
                ("Pārvaldiet testus un pārskatiet studentu progresu.",
                 "Управляйте тестами и следите за успеваемостью студентов."),
            ["Create tests, update and prepare assessments for students."] =
                ("Veidojiet, labojiet un sagatavojiet testus studentiem.",
                 "Создавайте, редактируйте и подготавливайте тесты для студентов."),
            ["Create, update and prepare assessments for students."] =
                ("Veidojiet, labojiet un sagatavojiet testus studentiem.",
                 "Создавайте, редактируйте и подготавливайте тесты для студентов."),
            ["Create a test above."] = ("Izveidojiet testu augstāk.", "Создайте тест выше."),
            ["No tests yet. Create one above."] = ("Testu vēl nav. Izveidojiet pirmo testu.", "Тестов пока нет. Создайте первый тест."),
            ["Manage tests"] = ("Pārvaldīt testus", "Управлять тестами"),
            ["Review results"] = ("Pārskatīt rezultātus", "Просмотреть результаты"),
            ["Manage users"] = ("Pārvaldīt lietotājus", "Управлять пользователями"),
            ["Filter by student, email or test"] = ("Filtrēt pēc studenta, e-pasta vai testa", "Фильтр по студенту, почте или тесту"),
            ["Filter by student or email"] = ("Filtrēt pēc studenta vai e-pasta", "Фильтр по студенту или почте"),
            ["No matching submissions."] = ("Atbilstoši iesniegumi nav atrasti.", "Подходящие работы не найдены."),
            ["Export CSV"] = ("Eksportēt CSV", "Экспортировать CSV"),
            ["Export Excel"] = ("Eksportēt Excel", "Экспортировать Excel"),
            ["Copy invitation code"] = ("Kopēt ielūguma kodu", "Скопировать код приглашения"),
            ["Invitation code copied."] = ("Ielūguma kods nokopēts.", "Код приглашения скопирован."),
            ["One-time QR invitation created."] = ("Vienreizējs QR ielūgums izveidots.", "Одноразовое QR-приглашение создано."),
            ["ONE-TIME QR INVITATION"] = ("VIENREIZĒJS QR IELŪGUMS", "ОДНОРАЗОВОЕ QR-ПРИГЛАШЕНИЕ"),
            ["Can be redeemed once"] = ("Var izmantot vienu reizi", "Можно использовать один раз"),
            ["Import questions"] = ("Importēt jautājumus", "Импортировать вопросы"),
            ["Test created. Import an Excel question sheet to add its questions."] =
                ("Tests izveidots. Importējiet Excel failu ar jautājumiem, lai tos pievienotu.",
                 "Тест создан. Импортируйте Excel-файл с вопросами, чтобы добавить их."),
            ["Test settings saved."] = ("Testa iestatījumi saglabāti.", "Настройки теста сохранены."),
            ["Account created."] = ("Konts ir izveidots.", "Аккаунт создан."),
            ["Questions imported successfully."] = ("Jautājumi ir veiksmīgi importēti.", "Вопросы успешно импортированы."),
            ["Enter valid duration and attempt limits."] =
                ("Ievadiet derīgu ilgumu un mēģinājumu ierobežojumu.",
                 "Укажите допустимую длительность и лимит попыток."),
            ["Enter a title, duration from 1–600 minutes and 1–100 allowed attempts."] =
                ("Ievadiet nosaukumu, ilgumu no 1 līdz 600 minūtēm un 1–100 atļautos mēģinājumus.",
                 "Укажите название, длительность от 1 до 600 минут и от 1 до 100 попыток."),
            ["Choose an account role."] = ("Izvēlieties konta lomu.", "Выберите роль аккаунта."),
            ["Choose a validity period from 1 to 1440 minutes."] =
                ("Izvēlieties derīguma termiņu no 1 līdz 1440 minūtēm.",
                 "Выберите срок действия от 1 до 1440 минут."),
            ["Select a test workbook (.xlsx)"] =
                ("Izvēlieties testa Excel failu (.xlsx)", "Выберите файл теста (.xlsx)"),
            ["Your answers are saved as you go. Once submitted, they cannot be changed."] =
                ("Atbildes tiek saglabātas darba gaitā. Pēc iesniegšanas tās vairs nevar mainīt.",
                 "Ответы сохраняются по мере прохождения. После отправки их нельзя изменить."),
            ["Could not save your answer: "] = ("Neizdevās saglabāt atbildi: ", "Не удалось сохранить ответ: "),
            ["The account has an unsupported role. Contact an administrator."] =
                ("Kontam ir neatbalstīta loma. Sazinieties ar administratoru.",
                 "Для аккаунта назначена неподдерживаемая роль. Обратитесь к администратору."),
            ["Demo result not found."] = ("Demo rezultāts nav atrasts.", "Демо-результат не найден."),
            ["The new passwords do not match."] = ("Jaunās paroles nesakrīt.", "Новые пароли не совпадают."),
            ["Use at least 12 characters with uppercase, lowercase, a number and a symbol."] =
                ("Izmantojiet vismaz 12 rakstzīmes: lielos un mazos burtus, ciparu un speciālo rakstzīmi.",
                 "Используйте не менее 12 символов: заглавные и строчные буквы, цифру и специальный символ."),
            ["Password updated successfully."] = ("Parole veiksmīgi atjaunināta.", "Пароль успешно обновлён."),
            ["This permanently removes local demo changes and restores the original sample workspace."] =
                ("Šī darbība neatgriezeniski dzēsīs lokālās demo izmaiņas un atjaunos sākotnējo parauga vidi.",
                 "Это действие безвозвратно удалит локальные изменения и восстановит исходную демо-среду."),
            ["Demo workspace restored to its original sample data."] =
                ("Demo darba vide ir atjaunota ar sākotnējiem datiem.",
                 "Демо-среда восстановлена до исходного состояния."),
            ["Application information"] = ("Informācija par lietotni", "Сведения о приложении"),
            ["Demo account · stored on this device"] =
                ("Demo konts · saglabāts šajā ierīcē",
                 "Демо-аккаунт · хранится на этом устройстве"),
            ["Examiq could not open its saved demo data. Your data has not been reset. Try again later or contact support."] =
                ("Examiq neizdevās atvērt saglabātos demo datus. Tie nav atiestatīti. Mēģiniet vēlāk vai sazinieties ar atbalsta dienestu.",
                 "Не удалось открыть сохранённые демо-данные Examiq. Они не были сброшены. Повторите попытку позже или обратитесь в поддержку."),
            ["OR SIGN IN WITH YOUR INSTITUTION ACCOUNT"] =
                ("VAI PIERAKSTIETIES AR IESTĀDES KONTU", "ИЛИ ВОЙДИТЕ С АККАУНТОМ УЧЕБНОГО ЗАВЕДЕНИЯ"),
            ["Connected server  ·"] = ("Pievienotais serveris ·", "Подключённый сервер ·"),
            ["Paste the code from your QR invitation"] =
                ("Ielīmējiet QR ielūguma kodu", "Вставьте код из QR-приглашения"),
            ["Your password"] = ("Jūsu parole", "Ваш пароль"),
            ["Invitation accepted"] = ("Ielūgums pieņemts", "Приглашение принято"),
            ["Test complete."] = ("Tests pabeigts.", "Тест завершён."),
            ["One-time QR invitation created."] = ("Vienreizējs QR ielūgums izveidots.", "Одноразовое QR-приглашение создано."),
            ["Deactivate this test?"] = ("Deaktivizēt šo testu?", "Деактивировать этот тест?"),
            ["“{0}” will no longer be available to students."] =
                ("“{0}” studentiem vairs nebūs pieejams.", "«{0}» больше не будет доступен студентам."),
            ["Expires {0}  ·  Can be redeemed once"] =
                ("Derīgs līdz {0} · Var izmantot vienu reizi",
                 "Истекает {0} · Можно использовать один раз"),
            ["Invalid invitation"] = ("Nederīgs ielūgums", "Недействительное приглашение"),
            ["Signed in as"] = ("Pierakstījies kā", "Вы вошли как"),
            ["The account has an unsupported role. Contact an administrator."] =
                ("Kontam ir neatbalstīta loma. Sazinieties ar administratoru.",
                 "Для аккаунта назначена неподдерживаемая роль. Обратитесь к администратору."),
            ["Enter a valid server address, for example https://tests.example.edu."] =
                ("Ievadiet derīgu servera adresi, piemēram, https://tests.example.edu.",
                 "Введите корректный адрес сервера, например https://tests.example.edu."),
            ["The server address must use HTTPS."] =
                ("Servera adresei jāizmanto HTTPS.", "Адрес сервера должен использовать HTTPS."),
            ["Use HTTPS, or HTTP only for local development."] =
                ("Izmantojiet HTTPS; HTTP atļauts tikai lokālai izstrādei.",
                 "Используйте HTTPS; HTTP разрешён только для локальной разработки."),
            ["The server returned an empty active test."] =
                ("Serveris atgrieza tukšu aktīvo testu.", "Сервер вернул пустой активный тест."),
            ["The server returned an empty response."] =
                ("Serveris atgrieza tukšu atbildi.", "Сервер вернул пустой ответ."),
            ["Set the testing server address first."] =
                ("Vispirms norādiet testa servera adresi.", "Сначала укажите адрес сервера тестирования."),
            ["Enter a valid email and password."] =
                ("Ievadiet derīgu e-pastu un paroli.", "Введите корректный адрес почты и пароль."),
            ["Microsoft Entra sign-in is not configured on this server."] =
                ("Šajā serverī nav konfigurēta Microsoft Entra pierakstīšanās.",
                 "На сервере не настроен вход через Microsoft Entra."),
            ["This email is already linked to a different account. Contact a system administrator."] =
                ("Šis e-pasts jau ir piesaistīts citam kontam. Sazinieties ar sistēmas administratoru.",
                 "Этот адрес уже связан с другой учётной записью. Обратитесь к системному администратору."),
            ["This institution identity is already linked to another account."] =
                ("Šī iestādes identitāte jau ir piesaistīta citam kontam.",
                 "Эта учётная запись учебного заведения уже связана с другим аккаунтом."),
            ["An account with this institution identity or email already exists."] =
                ("Konts ar šo iestādes identitāti vai e-pastu jau pastāv.",
                 "Аккаунт с таким адресом или учётной записью учебного заведения уже существует."),
            ["This email is already linked to another account. Contact a system administrator."] =
                ("Šis e-pasts jau ir piesaistīts citam kontam. Sazinieties ar sistēmas administratoru.",
                 "Этот адрес уже связан с другой учётной записью. Обратитесь к системному администратору."),
            ["This institution identity or email is already linked to another account."] =
                ("Šī iestādes identitāte vai e-pasts jau ir piesaistīts citam kontam.",
                 "Эта учётная запись или почта уже связана с другим аккаунтом."),
            ["Provide a valid email, a display name up to 200 characters, and a student ID up to 128 characters."] =
                ("Norādiet derīgu e-pastu, vārdu līdz 200 rakstzīmēm un studenta ID līdz 128 rakstzīmēm.",
                 "Укажите корректную почту, имя длиной до 200 символов и ID студента длиной до 128 символов."),
            ["Password must be at least 12 characters and include uppercase, lowercase, a number, and a symbol."] =
                ("Parolei jābūt vismaz 12 rakstzīmes garai, un tajā jābūt lielajam un mazajam burtam, ciparam un simbolam.",
                 "Пароль должен содержать не менее 12 символов, включая заглавную и строчную буквы, цифру и специальный символ."),
            ["Invalid user role."] = ("Nederīga lietotāja loma.", "Недопустимая роль пользователя."),
            ["Enter a valid email address."] = ("Ievadiet derīgu e-pasta adresi.", "Введите корректный адрес электронной почты."),
            ["An account with this email already exists."] =
                ("Konts ar šo e-pasta adresi jau pastāv.", "Аккаунт с таким адресом уже существует."),
            ["Account not found."] = ("Konts nav atrasts.", "Аккаунт не найден."),
            ["Current password is incorrect."] = ("Pašreizējā parole nav pareiza.", "Текущий пароль неверен."),
            ["Invitation expiry must be between 1 and 1440 minutes."] =
                ("Ielūguma derīguma termiņam jābūt no 1 līdz 1440 minūtēm.",
                 "Срок действия приглашения должен быть от 1 до 1440 минут."),
            ["Active test not found."] = ("Aktīvs tests nav atrasts.", "Активный тест не найден."),
            ["Enter a valid invitation token."] = ("Ievadiet derīgu ielūguma kodu.", "Введите действительный код приглашения."),
            ["Invitation is invalid or its test is no longer available."] =
                ("Ielūgums nav derīgs vai tests vairs nav pieejams.",
                 "Приглашение недействительно или тест больше недоступен."),
            ["This invitation has expired."] = ("Šī ielūguma derīguma termiņš ir beidzies.", "Срок действия приглашения истёк."),
            ["This invitation has already been used."] = ("Šis ielūgums jau ir izmantots.", "Это приглашение уже использовано."),
            ["Available test not found."] = ("Pieejamais tests nav atrasts.", "Доступный тест не найден."),
            ["You already have an active test attempt."] =
                ("Jums jau ir aktīvs testa mēģinājums.", "У вас уже есть активная попытка теста."),
            ["The maximum number of attempts has been reached."] =
                ("Ir sasniegts maksimālais mēģinājumu skaits.", "Достигнуто максимальное число попыток."),
            ["Attempt not found."] = ("Mēģinājums nav atrasts.", "Попытка не найдена."),
            ["Answers are required."] = ("Nepieciešams iesniegt atbildes.", "Необходимо отправить ответы."),
            ["This attempt is no longer active."] = ("Šis mēģinājums vairs nav aktīvs.", "Эта попытка больше не активна."),
            ["The answers contain a question outside this test."] =
                ("Atbildēs ir jautājums, kas nav iekļauts šajā testā.",
                 "В ответах есть вопрос, которого нет в этом тесте."),
            ["Answers must be A, B, C, D, or null."] =
                ("Atbildēm jābūt A, B, C, D vai null vērtībai.",
                 "Ответы должны быть A, B, C, D или null."),
            ["This attempt has already been submitted."] =
                ("Šis mēģinājums jau ir iesniegts.", "Эта попытка уже отправлена."),
            ["The submission contains a question outside this test."] =
                ("Iesniegumā ir jautājums, kas nav iekļauts šajā testā.",
                 "В отправленных ответах есть вопрос, которого нет в этом тесте."),
            ["Submitted result not found."] = ("Iesniegtais rezultāts nav atrasts.", "Отправленный результат не найден."),
            ["Provide a title, duration from 1 to 600 minutes, and between 1 and 100 attempts."] =
                ("Norādiet nosaukumu, ilgumu no 1 līdz 600 minūtēm un 1–100 mēģinājumus.",
                 "Укажите название, длительность от 1 до 600 минут и от 1 до 100 попыток."),
            ["Upload an Excel file no larger than 10 MB."] =
                ("Augšupielādējiet Excel failu, kas nepārsniedz 10 MB.",
                 "Загрузите Excel-файл размером не более 10 МБ."),
            ["Only .xlsx files are supported."] = ("Atbalstīti tikai .xlsx faili.", "Поддерживаются только файлы .xlsx."),
            ["Test not found."] = ("Tests nav atrasts.", "Тест не найден."),
            ["The Excel workbook contains too much compressed data."] =
                ("Excel failā ir pārāk daudz saspiestu datu.",
                 "В книге Excel слишком много сжатых данных."),
            ["The uploaded file is not a valid Excel workbook."] =
                ("Augšupielādētais fails nav derīga Excel darbgrāmata.",
                 "Загруженный файл не является корректной книгой Excel."),
            ["The workbook must contain a 'Questions' worksheet."] =
                ("Darbgrāmatā jābūt lapai “Questions”.",
                 "В книге должен быть лист “Questions”."),
            ["A test may contain no more than 200 questions."] =
                ("Testā drīkst būt ne vairāk kā 200 jautājumu.",
                 "В тесте может быть не более 200 вопросов."),
            ["The worksheet contains no questions."] =
                ("Darblapā nav jautājumu.", "На листе нет вопросов."),
            ["Invalid test settings."] = ("Nederīgi testa iestatījumi.", "Некорректные настройки теста."),
            ["This demo invitation is invalid."] =
                ("Šis demo ielūgums nav derīgs.", "Это демо-приглашение недействительно."),
            ["This demo invitation has expired."] =
                ("Šī demo ielūguma derīguma termiņš ir beidzies.",
                 "Срок действия этого демо-приглашения истёк."),
            ["This demo invitation has already been used."] =
                ("Šis demo ielūgums jau ir izmantots.", "Это демо-приглашение уже использовано."),
            ["This test is inactive."] = ("Šis tests nav aktīvs.", "Этот тест неактивен."),
            ["Scan a valid invitation first, or the maximum number of attempts has been reached."] =
                ("Vispirms noskenējiet derīgu ielūgumu vai arī ir sasniegts maksimālais mēģinājumu skaits.",
                 "Сначала отсканируйте действительное приглашение или достигнуто максимальное число попыток."),
            ["This demo attempt is no longer active."] =
                ("Šis demo mēģinājums vairs nav aktīvs.", "Эта демо-попытка больше не активна."),
            ["This demo attempt has already been submitted."] =
                ("Šis demo mēģinājums jau ir iesniegts.", "Эта демо-попытка уже отправлена."),
            ["Enter a name and email address."] = ("Ievadiet vārdu un e-pasta adresi.", "Введите имя и адрес электронной почты."),
            ["Choose a valid account role."] = ("Izvēlieties derīgu konta lomu.", "Выберите допустимую роль аккаунта."),
            ["Use at least 12 characters with uppercase, lowercase, a number, and a symbol."] =
                ("Izmantojiet vismaz 12 rakstzīmes: lielos un mazos burtus, ciparu un speciālo rakstzīmi.",
                 "Используйте не менее 12 символов: заглавные и строчные буквы, цифру и специальный символ."),
            ["An account with this email already exists."] =
                ("Konts ar šo e-pasta adresi jau pastāv.", "Аккаунт с таким адресом уже существует."),
            ["The saved demo workspace is incomplete. Use the reset option in Demo Settings."] =
                ("Saglabātā demo darba vide nav pilnīga. Izmantojiet atiestatīšanu demo iestatījumos.",
                 "Сохранённая демо-среда повреждена. Используйте сброс в настройках демо."),
            ["Enter a test title up to 200 characters."] =
                ("Ievadiet testa nosaukumu, kas nepārsniedz 200 rakstzīmes.",
                 "Введите название теста длиной не более 200 символов."),
            ["Test duration must be from 1 to 600 minutes."] =
                ("Testa ilgumam jābūt no 1 līdz 600 minūtēm.",
                 "Длительность теста должна составлять от 1 до 600 минут."),
            ["Maximum attempts must be from 1 to 100."] =
                ("Mēģinājumu skaitam jābūt no 1 līdz 100.",
                 "Число попыток должно быть от 1 до 100."),
            ["A question is missing text, answer options, or a valid correct option (A-D)."] =
                ("Jautājumam trūkst teksta, atbilžu variantu vai derīgas pareizās atbildes (A–D).",
                 "В вопросе отсутствует текст, варианты ответа или правильный вариант (A–D)."),
            ["Invalid question data in row {0}. Expected question, four answers, and correct option A-D."] =
                ("Nederīgi dati {0}. rindā. Nepieciešams jautājums, četras atbildes un pareizā atbilde A–D.",
                 "Некорректные данные в строке {0}. Нужны вопрос, четыре варианта и правильный вариант A–D."),
            ["TIME REMAINING"] = ("ATLICIS LAIKS", "ОСТАЛОСЬ ВРЕМЕНИ"),
            ["Elapsed"] = ("Pagājis", "Прошло"),
            ["English"] = ("Angļu", "Английский"),
            ["Latvian"] = ("Latviešu", "Латышский"),
            ["Russian"] = ("Krievu", "Русский"),
            ["Version"] = ("Versija", "Версия"),
            ["Duration"] = ("Ilgums", "Длительность"),
            ["Minutes"] = ("Minūtes", "Минуты"),
            ["Attempts"] = ("Mēģinājumi", "Попытки"),
            ["Student"] = ("Students", "Студент"),
            ["Email"] = ("E-pasts", "Электронная почта"),
            ["Test ID"] = ("Testa ID", "ID теста"),
            ["Score"] = ("Rezultāts", "Результат"),
            ["Questions"] = ("Jautājumi", "Вопросы"),
            ["Started at"] = ("Sākuma laiks", "Время начала"),
            ["Submitted at"] = ("Iesniegšanas laiks", "Время отправки"),
            ["Demo results"] = ("Demo rezultāti", "Демо-результаты"),
            ["Loading"] = ("Notiek ielāde…", "Загрузка…"),
            ["Connecting…"] = ("Notiek savienojuma izveide…", "Подключение…"),
            ["Signing in…"] = ("Notiek pierakstīšanās…", "Выполняется вход…"),
            ["Saving…"] = ("Notiek saglabāšana…", "Сохранение…"),
            ["Working…"] = ("Notiek apstrāde…", "Выполнение…"),
            ["Microsoft Entra tenant ID"] = ("Microsoft Entra nomnieka ID", "ID клиента Microsoft Entra"),
            ["Public client application ID"] = ("Publiskās klienta lietotnes ID", "ID публичного клиентского приложения"),
            ["Continue with Microsoft 365"] = ("Turpināt ar Microsoft 365", "Продолжить с Microsoft 365"),
            ["Change institution address"] = ("Mainīt iestādes adresi", "Изменить адрес учебного заведения"),
            ["Try Demo"] = ("Izmēģināt demo", "Попробовать демо"),
            ["Back to my tests"] = ("Atpakaļ pie testiem", "Вернуться к тестам"),
            ["Scan invitation."] = ("Skenējiet ielūgumu.", "Отсканируйте приглашение."),
            ["Hold the QR code inside the frame."] = ("Novietojiet QR kodu rāmī.", "Поместите QR-код в рамку."),
            ["Cancel"] = ("Atcelt", "Отмена"),
            ["Review answer"] = ("Pārskatīt atbildi", "Разобрать ответ"),
            ["Answer review"] = ("Atbilžu pārskats", "Разбор ответов"),
            ["Your answers"] = ("Jūsu atbildes", "Ваши ответы"),
            ["Question"] = ("Jautājums", "Вопрос"),
            ["Completed"] = ("Pabeigts", "Завершено"),
            ["No answer selected"] = ("Atbilde nav izvēlēta", "Ответ не выбран"),
            ["Student"] = ("Students", "Студент")
        };

    public static IReadOnlyList<string> SupportedLanguages { get; } = ["EN", "LV", "RU"];

    public static string CurrentLanguage { get; private set; } = "EN";

    public static void Initialize()
    {
        var savedLanguage = Preferences.Default.Get("ui-language", string.Empty);
        if (string.IsNullOrWhiteSpace(savedLanguage))
        {
            var systemLanguage = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            savedLanguage = systemLanguage switch
            {
                "lv" => "LV",
                "ru" => "RU",
                _ => "EN"
            };
            Preferences.Default.Set("ui-language", savedLanguage);
        }
        SetLanguage(savedLanguage);
    }

    public static void SetLanguage(string language)
    {
        CurrentLanguage = SupportedLanguages.Contains(language, StringComparer.Ordinal) ? language : "EN";
        Preferences.Default.Set("ui-language", CurrentLanguage);
        var cultureName = CurrentLanguage switch
        {
            "LV" => "lv-LV",
            "RU" => "ru-RU",
            _ => "en-US"
        };
        var culture = CultureInfo.GetCultureInfo(cultureName);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    public static string LanguageLabel(string language) => language switch
    {
        "LV" => "Latviešu",
        "RU" => "Русский",
        _ => "English"
    };

    public static string Translate(string text)
    {
        if (CurrentLanguage == "EN" || string.IsNullOrEmpty(text))
            return text;
        if (Translations.TryGetValue(text, out var translation))
            return CurrentLanguage == "LV" ? translation.Lv : translation.Ru;
        if (text.StartsWith("DEMO · ", StringComparison.Ordinal))
            return $"{Translate("DEMO ·")} {Translate(text["DEMO · ".Length..])}";
        if (text.StartsWith("TIME REMAINING  ·  ", StringComparison.Ordinal))
            return $"{Translate("TIME REMAINING")}  ·  {text["TIME REMAINING  ·  ".Length..]}";
        if (text.StartsWith("Connected server  ·  ", StringComparison.Ordinal))
        {
            var address = text["Connected server  ·  ".Length..];
            return CurrentLanguage == "LV" ? $"Pievienotais serveris · {address}" : $"Подключённый сервер · {address}";
        }
        if (text.StartsWith("Server returned ", StringComparison.Ordinal))
        {
            var statusCodeText = text["Server returned ".Length..].Split(' ', 2)[0];
            var code = int.TryParse(statusCodeText, out var statusCode) ? statusCode : 0;
            return (CurrentLanguage, code) switch
            {
            ("LV", 401) => "Pierakstīšanās neizdevās. Pārbaudiet konta datus un mēģiniet vēlreiz.",
            ("RU", 401) => "Не удалось войти. Проверьте данные аккаунта и повторите попытку.",
            ("LV", 403) => "Jums nav atļaujas veikt šo darbību.",
            ("RU", 403) => "У вас нет разрешения на это действие.",
            ("LV", 404) => "Pieprasītais ieraksts vairs nav pieejams.",
            ("RU", 404) => "Запрошенная запись больше недоступна.",
            ("LV", 409) => "Darbība ir pretrunā ar pašreizējo stāvokli. Atsvaidziniet datus un mēģiniet vēlreiz.",
            ("RU", 409) => "Действие конфликтует с текущим состоянием. Обновите данные и повторите попытку.",
            ("LV", 503) => "Iestādes pakalpojums pašlaik nav pieejams. Mēģiniet vēlāk.",
            ("RU", 503) => "Сервис учебного заведения временно недоступен. Попробуйте позже.",
            ("LV", _) => $"Servera kļūda ({code}). Mēģiniet vēlāk vai sazinieties ar administratoru.",
            ("RU", _) => $"Ошибка сервера ({code}). Попробуйте позже или обратитесь к администратору.",
            _ => text
            };
        }
        if (text.StartsWith("Invitation accepted: ", StringComparison.Ordinal) && text.EndsWith(".", StringComparison.Ordinal))
        {
            var title = text["Invitation accepted: ".Length..^1];
            return CurrentLanguage == "LV" ? $"Ielūgums pieņemts: {title}." : $"Приглашение принято: {title}.";
        }
        if (text.StartsWith("“", StringComparison.Ordinal) && text.EndsWith("” will no longer be available to students.", StringComparison.Ordinal))
        {
            var title = text[1..^"” will no longer be available to students.".Length];
            return CurrentLanguage == "LV"
                ? $"“{title}” studentiem vairs nebūs pieejams."
                : $"«{title}» больше не будет доступен студентам.";
        }
        if (text.StartsWith("Expires ", StringComparison.Ordinal) && text.EndsWith("  ·  Can be redeemed once", StringComparison.Ordinal))
        {
            var expiry = text["Expires ".Length..^"  ·  Can be redeemed once".Length];
            return CurrentLanguage == "LV"
                ? $"Derīgs līdz {expiry} · Var izmantot vienu reizi"
                : $"Истекает {expiry} · Можно использовать один раз";
        }
        if (text.StartsWith("Signed in as ", StringComparison.Ordinal))
        {
            var name = text["Signed in as ".Length..].Split(" · ", 2)[0];
            return CurrentLanguage == "LV"
                ? $"Pierakstījies kā {name} · Lokāli parauga dati · Nav sinhronizēts."
                : $"Вы вошли как {name} · Локальные демо-данные · Не синхронизируется.";
        }
        if (text.StartsWith("Based on ", StringComparison.Ordinal) && text.EndsWith(" submitted tests.", StringComparison.Ordinal))
        {
            var count = text["Based on ".Length..^" submitted tests.".Length];
            return CurrentLanguage == "LV"
                ? $"Pamatojoties uz {count} iesniegtajiem testiem."
                : $"По {count} отправленным тестам.";
        }
        if (text.StartsWith("Based on ", StringComparison.Ordinal) && text.EndsWith(" submitted test.", StringComparison.Ordinal))
        {
            var count = text["Based on ".Length..^" submitted test.".Length];
            return CurrentLanguage == "LV"
                ? $"Pamatojoties uz {count} iesniegto testu."
                : $"По {count} отправленному тесту.";
        }
        if (text.EndsWith(" questions", StringComparison.Ordinal) && int.TryParse(text[..^" questions".Length], out var questionCount))
            return CurrentLanguage == "LV" ? $"{questionCount} jautājumi" : $"{questionCount} вопросов";
        if (text.Contains("  ·  Up to ", StringComparison.Ordinal) && text.EndsWith(" attempt(s)", StringComparison.Ordinal))
        {
            var parts = text.Split("  ·  ", StringSplitOptions.TrimEntries);
            if (parts.Length == 3)
            {
                var countText = parts[0][.." questions".Length];
                var durationText = parts[1][.." min".Length];
                var attemptsText = parts[2]["Up to ".Length..^" attempt(s)".Length];
                if (int.TryParse(countText, out var count) &&
                    int.TryParse(durationText, out var duration) &&
                    int.TryParse(attemptsText, out var attempts))
                {
                    return CurrentLanguage == "LV"
                        ? $"{count} jautājumi · {duration} min · Līdz {attempts} mēģinājumiem"
                        : $"{count} вопросов · {duration} мин · До {attempts} попыток";
                }
            }
        }
        if (text.StartsWith("Your answer  ·  ", StringComparison.Ordinal))
        {
            var answer = text["Your answer  ·  ".Length..];
            return CurrentLanguage == "LV" ? $"Jūsu atbilde · {Translate(answer)}" : $"Ваш ответ · {Translate(answer)}";
        }
        if (text.StartsWith("Correct answer  ·  ", StringComparison.Ordinal))
        {
            var answer = text["Correct answer  ·  ".Length..];
            return CurrentLanguage == "LV" ? $"Pareizā atbilde · {answer}" : $"Правильный ответ · {answer}";
        }
        if (text.StartsWith("Could not save your answer: ", StringComparison.Ordinal))
        {
            var detail = text["Could not save your answer: ".Length..];
            return CurrentLanguage == "LV"
                ? $"Neizdevās saglabāt atbildi: {Translate(detail)}"
                : $"Не удалось сохранить ответ: {Translate(detail)}";
        }
        if (text.StartsWith("Invalid question data in row ", StringComparison.Ordinal))
        {
            var detail = text["Invalid question data in row ".Length..];
            var rowNumber = detail.Split('.', 2)[0];
            return CurrentLanguage == "LV"
                ? $"Nederīgi dati jautājumu faila {rowNumber}. rindā."
                : $"Некорректные данные в строке {rowNumber} файла вопросов.";
        }
        if (text.StartsWith("Demo data could not be reset: ", StringComparison.Ordinal))
        {
            var detail = text["Demo data could not be reset: ".Length..];
            return CurrentLanguage == "LV"
                ? $"Neizdevās atiestatīt demo datus: {Translate(detail)}"
                : $"Не удалось сбросить демо-данные: {Translate(detail)}";
        }
        if (text.Contains("  ·  ", StringComparison.Ordinal))
            return text.Replace("In progress", Translate("In progress"), StringComparison.Ordinal);
        if (text.StartsWith("Unable to connect to the remote server", StringComparison.Ordinal) ||
            text.StartsWith("No connection could be made", StringComparison.Ordinal) ||
            text.StartsWith("The remote name could not be resolved", StringComparison.Ordinal))
        {
            return CurrentLanguage == "LV"
                ? "Neizdevās sasniegt iestādes serveri. Pārbaudiet savienojumu un mēģiniet vēlreiz."
                : "Не удалось связаться с сервером учебного заведения. Проверьте подключение и повторите попытку.";
        }
        if (text.StartsWith("Continue as ", StringComparison.Ordinal))
        {
            var role = text["Continue as ".Length..];
            return CurrentLanguage == "LV"
                ? $"Turpināt kā {Translate(role).ToLower(CultureInfo.GetCultureInfo("lv-LV"))}"
                : $"Продолжить как {Translate(role).ToLower(CultureInfo.GetCultureInfo("ru-RU"))}";
        }
        if (text.StartsWith("QUESTION  ", StringComparison.Ordinal))
        {
            var questionLabel = CurrentLanguage == "LV" ? "JAUTĀJUMS" : "ВОПРОС";
            return $"{questionLabel}{text["QUESTION".Length..]}";
        }
        if (text.StartsWith("You answered correctly to ", StringComparison.Ordinal))
        {
            var score = text["You answered correctly to ".Length..];
            var parts = score.Split(" out of ", 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && parts[1].EndsWith(" questions.", StringComparison.Ordinal))
            {
                var total = parts[1][.." questions.".Length];
                return CurrentLanguage == "LV"
                    ? $"Jūs atbildējāt pareizi uz {parts[0]} no {total} jautājumiem."
                    : $"Вы ответили правильно на {parts[0]} из {total} вопросов.";
            }
            return CurrentLanguage == "LV"
                ? $"Pareizi atbildēts: {score}"
                : $"Правильных ответов: {score}";
        }
        if (text.Contains(" correct  ·  ", StringComparison.Ordinal))
        {
            var segments = text.Split("  ·  ", 2, StringSplitOptions.TrimEntries);
            var score = segments[0].Split(" / ", 2, StringSplitOptions.TrimEntries);
            if (segments.Length == 2 && score.Length == 2 &&
                score[1].EndsWith(" correct", StringComparison.Ordinal))
            {
                var total = score[1][.." correct".Length];
                return CurrentLanguage == "LV"
                    ? $"Pareizi: {score[0]} no {total} · {segments[1]}"
                    : $"Верно: {score[0]} из {total} · {segments[1]}";
            }
        }
        return text;
    }
}
