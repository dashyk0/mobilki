# mobilki

Николенко Дарья Романовна, 241-327

Два проекта по дисциплине «Разработка мобильных приложений» на C# и .NET 10. У каждого проекта своя библиотека классов, которую используют приложение для Android, окно на Avalonia и консоль.

[Скачать для Windows и Android](https://github.com/dashyk0/mobilki/releases/latest)

## Фото проводник — просмотр изображений

Выберите папку, найдите снимок по имени и формату или откройте слайд-шоу. Избранное и параметры просмотра сохраняются между запусками. Миниатюры хранятся в SQLite, поэтому при повторном открытии папки программа может использовать готовые изображения.

[Код](PhotoGuide) · [Устройство приложения](docs/photoguide.md) · [Примеры фотографий](PhotoGuide/Demo)

![Галерея с фильтрами, свойствами снимков и статистикой кэша](docs/photo.png)

## Уголки — настольная игра

Переведите свои фишки в противоположный угол раньше соперника. Можно играть вдвоём или против компьютера на одном из трёх уровней сложности. В новой партии выберите «Классику», «Зеркало», «Треугольник» или «Мини». Диагональные шаги и прыжки включаются отдельно от расстановки.

[Код](Corners) · [Правила и алгоритмы](docs/corners.md)

![Треугольная расстановка с доступными диагональными ходами](docs/triangle.png)

## Запуск

Для сборки нужен [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Выполняйте команды из корня репозитория.

| Что запустить | Команда |
|---|---|
| Окно «Фото проводника» | `dotnet run --project PhotoGuide/Desktop` |
| Консоль «Фото проводника» | `dotnet run --project PhotoGuide/Cli -- --demo --shell` |
| Окно «Уголков» | `dotnet run --project Corners/Desktop` |
| Игра вдвоём в консоли | `dotnet run --project Corners/Cli -- --new --mode local --play` |
| Проверка галереи | `dotnet run --project PhotoGuide/Tests` |
| Проверка игры | `dotnet run --project Corners/Tests` |

### Примеры команд

Поиск изображения и вывод текстовой миниатюры

```sh
dotnet run --project PhotoGuide/Cli -- --demo --search озер --format png --list
dotnet run --project PhotoGuide/Cli -- --demo --preview 1
```

Игра с диагоналями и сохранение первого прыжка

```sh
dotnet run --project Corners/Cli -- --new --mode local --layout triangle --diagonals on --move B1 D3 --save game.json
dotnet run --project Corners/Desktop -- --load game.json
```

В обоих окнах клавиша **F1** открывает справку. На Android 8.0 и выше установите APK из релиза для ARM64 или x86-64. Для самостоятельной сборки Android нужны рабочая нагрузка .NET Android, Android SDK 36 и JDK.

[Сценарии демонстрации](docs/DEMO.md) · [Тестирование](docs/TESTING.md) · [Примеры в Jupyter](Demo.ipynb)
