# Шрифт главного меню

В игре используется TMP-ресурс OldNewspaperTypes SDF, исходный TTF в установке отсутствует. `OldNewspaperTypes-Cyrillic.ttf` — готовое расширение OldNewspaper Types Extended, а не сгенерированный в этом проекте шрифт. Исходный OldNewspaperTypes — Manfred Klein; страница расширения указывает профиль Daniil Yakowlew (damirap).

Источник расширения: https://myskotom.ru/tproduct/504619321-892154610702-oldnewspaper-types-extended
Файл получен из каталога https://fonts.oblch.ru/font/oldnewspapertypes/. Каталог относит файл к SIL OFL; вложенное описание лицензии и текст OFL сохранены рядом. Перед распространением стоит проверить права на производную версию у авторов: сведения различных каталогов об оригинале расходятся.

Контуры проверенных латинских букв идентичны исходному OldNewspaperTypes 1.0; все 66 букв русского алфавита присутствуют. Кириллица применяется как TMP fallback к OldNewspaperTypes, EB Garamond и Liberation Sans. Для Roboto Regular/Bold и Lato Semibold плагин создаёт временные TMP fallback из одноимённых встроенных Unity `Font`, если эти ресурсы загружены; исходный TMP asset остаётся первым и сохраняет латиницу. Другие декоративные гарнитуры игры требуют отдельной работы.

## EB Garamond и Liberation Sans

`EBGaramond-variable.ttf` — EB Garamond с кириллицей, полученный из [репозитория Google Fonts](https://github.com/google/fonts/tree/main/ofl/ebgaramond). В игровой сборке используется EB Garamond Variable SDF; семейство и ширины 14 проверенных латинских знаков совпадают, полная идентичность версии по контурам пока не подтверждена. Лицензия приведена в `EBGaramond-OFL.txt`.

`LiberationSans-Regular.ttf` — версия 2.00.1 из [репозитория Jasper Liberation Fonts](https://github.com/AtlasOfLivingAustralia/jasper-liberation-fonts-2.00.1). Она побайтно совпадает с файлом Liberation Sans, содержащимся в сборке Flick. Лицензия приведена в `Liberation-OFL.txt`. Оба шрифта содержат все 66 русских букв, включая Ё и ё.
