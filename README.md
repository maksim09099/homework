# Наш декор

Приложение для каталога обоев на C# и Avalonia. Поддерживает SQLite и MySQL 8.4. В начальной базе 20 товаров, 20 материалов и 80 строк состава.

**[Скачать для Windows x64](https://github.com/maksim09099/homework/raw/refs/heads/main/Windows/Wallpaper.exe)** · [Инструкция](Запуск.txt) · [ER-диаграмма](ER-diagram.pdf) · [SQL для MySQL](Wallpaper/Database/setup.sql)

![Каталог продукции](catalog.png)

## Запуск

В Windows откройте `Windows/Wallpaper.exe`. При первом запуске приложение создаст локальную копию SQLite. Для сборки из исходников с .NET 8 SDK выполните из корня проекта

```powershell
dotnet run --project Wallpaper/Wallpaper.csproj
```

Для подключения к MySQL откройте «База данных». На новом сервере можно создать базу через приложение или один раз выполнить `Wallpaper/Database/setup.sql` в Workbench. Изменения в SQLite и MySQL хранятся отдельно.

## Модули

1. [База данных](Wallpaper/Database) и импорт из пяти таблиц Excel.
2. [Каталог](Wallpaper/MainWindow.axaml) с поиском и [подсчётом стоимости материалов](Wallpaper/Product.cs).
3. [Добавление и редактирование](Wallpaper/MainWindow.axaml.cs) с проверкой полей и сохранением состава.
4. [Расход материалов](Wallpaper/MaterialsWindow.cs) и [расчёт закупки](Wallpaper/MaterialCalculator.cs) с учётом брака и складского остатка.

Превью товаров иллюстративные. Собственные фотографии можно загрузить в карточке товара.

## Проверки

```powershell
dotnet run --project Tests
dotnet run --project Integration
```

[Результаты проверок](Checks.txt). По умолчанию интеграционные тесты используют временную копию SQLite.
