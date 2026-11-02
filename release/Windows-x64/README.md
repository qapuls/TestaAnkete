# Examiq Demo 3.2 — Windows x64

Запустите `Examiq-Demo-Setup-x64.exe` и следуйте инструкциям. Права администратора не требуются. Можно выбрать папку установки и добавить ярлык на рабочий стол.

После запуска выберите роль на первом экране. Интернет, сервер и регистрация для демо не нужны. Данные сохраняются локально. Подключение Microsoft, MFA учреждения и синхронизация между компьютерами требуют настоящего сервера и настройки учреждения.

Приложение и установщик доступны на **English / Latviešu / Русский**. На первой установке приложение использует язык установщика; сохранённый пользователем выбор при обновлении сохраняется. Изменить язык можно на стартовом экране и в настройках. Содержимое тестов остаётся на языке автора.

**Latviešu:** palaidiet instalētāju, izvēlieties valodu un izpildiet norādījumus. Lietotnes sākuma ekrānā izvēlieties lomu. Demo darbojas bez servera un interneta. Lai veidotu testus, izvēlieties Pasniedzēju un atveriet Testi.

**English:** run the installer, choose a language and follow the instructions. Select a role on the app's first screen. The demo works without a server or internet connection. Choose Teacher and open Tests to create assessments.

Для проверки редактора выберите **Teacher / Observer → Tests → Create assessment**. Вкладки **Questions**, **Rules & access** и **Preview** позволяют вручную создавать вопросы четырёх типов, настраивать случайные варианты и проверять вид теста. Готовый пример: **Critical thinking · mixed-format practice**. Подробности находятся в `docs/ASSESSMENT-STUDIO.md` исходного проекта.

Установщик включает необходимые компоненты .NET и Windows App SDK. Минимальная версия ОС: Windows 10 1809 x64. Данные демо хранятся отдельно от файлов приложения и сохраняются при обновлении.

Установщик не подписан цифровым сертификатом издателя.

Пересборка: `tools/build-windows.ps1` из исходного проекта; требуются .NET 10 с MAUI Windows и Inno Setup 6. Фирменная графика включена в `installer/assets`; её исходник — `installer/Generate-Artwork.ps1`.
