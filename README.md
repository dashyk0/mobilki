# Фото проводник и Уголки

Два учебных проекта на C# 14 и .NET 10. У каждого есть библиотека классов, консоль, окно Avalonia, приложение для Android и исполняемые тесты. Интерфейсы и инструкции на русском языке.

| Проект | Сценарий | Описание |
| --- | --- | --- |
| [Фото проводник](PhotoGuide/README.md) | Просмотр папок, миниатюры SQLite, поиск, избранное и слайд-шоу | [Снимок окна](docs/photo.png) |
| [Уголки](Corners/README.md) | Локальная игра и компьютерный соперник трёх уровней | [Снимок окна](docs/corners.png) |

[План защиты](docs/DEMO.md) · [Блокнот C#](Demo.ipynb) · [Проверки](docs/TESTING.md)

## Запуск на компьютере

Установите [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Откройте корневую папку в Visual Studio Code с C# Dev Kit либо файл `Projects.slnx` в Visual Studio 2026. Для первого восстановления пакетов нужен доступ к NuGet. Все команды в документации выполняются из корня репозитория.

```sh
dotnet build Projects.slnx -c Release
dotnet run --project PhotoGuide/Desktop -c Release -- --demo
dotnet run --project Corners/Desktop -c Release -- --new --mode computer
```

Окна запускаются по очереди из одного терминала. Без параметров восстанавливается последнее состояние. Клавиша F1 открывает справку. В VS Code можно выбрать «Терминал → Запустить задачу». Отдельные решения `PhotoGuide/PhotoGuide.slnx` и `Corners/Corners.slnx` содержат настольные и консольные проекты с тестами.

```sh
dotnet run --project PhotoGuide/Cli -- --shell
dotnet run --project Corners/Cli -- --new --mode local --play
```

## Android

Поддерживаются Android 8.0 и новее, архитектуры ARM64 и x86-64. Для готовых APK средства разработки на телефоне не нужны. Это учебные сборки с локальной тестовой подписью. Для публикации в магазине нужен собственный защищённый ключ.

Мобильные проекты используют нативные элементы Android на C# и общие библиотеки Core. В `AndroidShared/MobileActivity.cs` реализованы системные диалоги документов и базовые элементы интерфейса. На смартфоне и компьютере разные локальные хранилища. Партию можно перенести между устройствами файлом JSON. Сеанс фотографий содержит ссылки на папки и рассчитан на устройство, где они были выбраны.

Для сборки с исходников понадобятся JDK 21, Android SDK Platform 36, Build Tools 36.0.0 и Platform Tools. Их можно установить через Android SDK Manager. Укажите пути в переменных ANDROID_HOME и JAVA_HOME. Если Android отсутствует в Visual Studio, установите рабочую нагрузку через установщик либо выполните в терминале следующие команды.

```sh
dotnet workload install android
dotnet build Android.slnx -c Release
```

Готовые файлы с суффиксом `-Signed.apk` лежат в подкаталогах `PhotoGuide/Android/bin/Release/net10.0-android` и `Corners/Android/bin/Release/net10.0-android`. Параметр `EmbedAssembliesIntoApk` включает сборки в пакет. Для установки через ADB на подключённое тестовое устройство используйте `adb install -r путь-к-файлу.apk`.

## Структура

| Путь внутри каждого проекта | Содержимое |
| --- | --- |
| Core | Модели данных, правила операций и сохранение состояния |
| Desktop | Окно Avalonia и горячие клавиши |
| Cli | Параметры запуска и интерактивный режим |
| Android | Экран телефона и обработка касаний |
| Tests | Проверки логики и окон Avalonia через Headless |

В `PhotoGuide/Imaging` находится декодер SkiaSharp для ПК. Для мобильного клиента реализован декодер Android. Демонстрационные снимки хранятся в `PhotoGuide/Demo`. Папки bin и obj, базы данных и пользовательские настройки в Git не попадают.

## Проверка

```sh
dotnet run --project PhotoGuide/Tests -c Release
dotnet run --project Corners/Tests -c Release
```

Тестовые программы выводят OK для успешных проверок. При ошибке процесс завершается с ненулевым кодом. Каждый запуск использует временный профиль. Для примеров в Jupyter установите Polyglot Notebooks и выберите ядро C# в файле `Demo.ipynb`. Блокнот запускает те же консольные приложения через dotnet.
