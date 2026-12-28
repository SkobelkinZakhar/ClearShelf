[English](README.md) · **Русский**

# <img src="site/logo.svg" width="32" alt=""> ClearShelf

Бесплатное приложение для Windows без рекламы. Показывает, что занимает место на диске, помогает удалить ненужные программы и проверить оставшиеся файлы.

**[Скачать для Windows без установки](https://github.com/SkobelkinZakhar/ClearShelf/releases/latest/download/ClearShelf.exe)** · [Установщик](https://github.com/SkobelkinZakhar/ClearShelf/releases/latest/download/ClearShelf-Setup.exe) · [Открыть сайт](https://skobelkinzakhar.github.io/ClearShelf/) · [Все версии](https://github.com/SkobelkinZakhar/ClearShelf/releases/latest)

![Список программ в ClearShelf](doc/clearshelf/preview.png)

## Как пользоваться

- **Программы.** Отметьте приложения и нажмите «Удалить выбранные». Проверьте список перед запуском.
- **Место на диске.** Раскройте папку, чтобы увидеть размеры вложенных папок и файлов.
- **Очистка.** Проверьте временные файлы и остатки программ. Крупные файлы выбирайте вручную.

В примере раскрываем Media → Exports и видим, что один ролик занимает 45 ГБ.

![Дерево папок на тестовом диске](doc/clearshelf/disk-demo.gif)

## В браузере

Откройте EXE один раз. ClearShelf сам настроит запуск с сайта в трее. Отключить его можно в настройках. Подключение на 15 минут и удаление программ подтверждаются на компьютере.

Без запущенного приложения на сайте можно проверить размер выбранной папки.

[Сообщить о проблеме](https://github.com/SkobelkinZakhar/ClearShelf/issues) · [Руководство](ClearShelf/README.md) · [Лицензия](ClearShelf/LICENSE) · [Компоненты BCU](NOTICE)

## Проверка загрузки

У Windows-сборок пока нет цифровой подписи. В папке загрузки выполните в PowerShell Get-FileHash .\ClearShelf.exe -Algorithm SHA256 и сравните результат с SHA256SUMS.txt из того же релиза. Совпадение подтверждает целостность файла. Код ClearShelf распространяется по [MIT](ClearShelf/LICENSE), компоненты BCU — по [Apache 2.0](Licence.txt) с [уведомлениями](NOTICE).
