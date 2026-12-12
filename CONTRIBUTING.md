# Участие в GlucoTray · Contributing

[Issues](https://github.com/oz666000-alt/GlucoTray/issues) · [Pull requests](https://github.com/oz666000-alt/GlucoTray/pulls)

Пишите по-русски или по-английски. Укажите версию Windows и приложения, шаги, ожидаемый и фактический результат. Не публикуйте данные детей, показания, имена, почту, пароли, ключи, файлы настроек или журналы. Уязвимости сообщайте автору приватно.

## Проверка на втором компьютере

1. На Windows 11 без GlucoTray запустите установщик из Releases. Если защита блокирует файл, остановитесь и запишите текст предупреждения.
2. Проверьте запуск, ярлык и доступ к меню значка. При желании используйте собственную учётную запись. Сверьте профиль и время измерения на телефоне. В отчёте достаточно «совпадает» или «не совпадает».
3. Выйдите из Windows и войдите снова. Подождите минуту. Проверьте, что появился один значок. Повторите проверку после сна. Не отключайте основные тревоги.
4. На тестовой машине проверьте удаление через установленные приложения. Настройки и сохранённый вход остаются в профиле Windows.

## Сборка · Build

On 64-bit Windows with the .NET Framework 4.x compiler, open PowerShell in the repository root. Run the build, then optionally launch the demo with synthetic readings.

```powershell
.\Build.ps1
.\build\GlucoTray-0.3.3.exe --demo
```

Сборка запускает самопроверки и тесты сетевых ошибок. Результаты находятся в папке build. Перед отправкой изменений проверьте, что не добавили локальные настройки и файлы сборки.

Use synthetic data only in tests and reports. Include Windows and app versions, steps, expected behavior and actual behavior. A second-PC test should cover a clean install, shortcuts, sign-in startup, resume and uninstall. Never post credentials, personal details, health data or raw logs.

## Nightscout и JugglucoNG

Предложите в Issues способ получения данных только для чтения. Приложите вымышленный пример ответа. Продумайте единицы, время измерения, пропуски и повторные записи. Для изменений откройте pull request с описанием проверки.

For a new provider, open an issue first with a synthetic payload. Cover unit conversion, timestamps, stale data and duplicates. Submit a focused pull request with test results.
