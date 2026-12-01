TechLabVR — лабораторна робота №1 (оновлення за методичними вказівками)

1. ВІДКРИТТЯ
Це окрема копія вихідного проєкту; старий проєкт Unity 6.6 не видаляйте і не понижуйте його версію.
Unity Hub → Installs → встановіть Unity 6.3 LTS (цільова версія 6000.3.25f1).
Офіційна сторінка: https://unity.com/releases/editor/whats-new/6000.3.25f1
Додайте Android Build Support, Android SDK & NDK Tools та OpenJDK через Unity Hub.
Розпакуйте всю папку TechLabVR_Lab01_LTS, включно з прихованою папкою .git.
Рекомендоване розташування: C:\UnityProjects\TechLabVR_Lab01_LTS (поза OneDrive).
Unity Hub → Projects → Add → Add project from disk → виберіть цю папку.
Під час першого відкриття потрібен інтернет для завантаження пакетів. Генератор створює
сцену Assets/TechLab/Scenes/Lab01.unity, URP, матеріали, Prefab та камери.
Якщо сцена не відкрилася, відкрийте її в Project або виконайте TechLab → Build Lab 01 Scene.
Не запускайте повторне створення сцени після ручних змін без резервної копії.
TechLab → Check Lab 01 Setup покаже у Console стан URP, Android, Prefab, камери та Rigidbody.
Налаштуйте VS Code у Edit → Preferences → External Tools; розширення Unity від Microsoft.
У .vscode/settings.json уже додано параметр dotnet.preferCSharpExtension для попередження старих csproj.

2. ТЕСТУВАННЯ В GAME
WASD/стрілки — горизонтальний рух; Space/Left Shift — підйом/спуск; R — перезапуск.
Зберіть три зелені компоненти, потім перемістіть робота на синю станцію.
Сірі перешкоди — фізичні Collider. Червона зона повертає робота на старт.
Новий тест гравітації: праворуч біля старту є робочий стіл і помаранчева деталь.
Деталь падає на стіл на початку Play. Натисніть G, щоб повторити падіння.
Очікуване повідомлення: Workbench collision detected; у Console — Gravity test: specimen landed on the workbench.
Гравітація деталі справжня (Rigidbody.useGravity=true), а у робота вимкнена для руху за трьома осями.
Зробіть скриншоти падіння/приземлення, фіналу місії та налаштувань Android/URP.

3. GIT (локальний репозиторій уже включено)
main — попередній вихідний проєкт; lab-1 — оновлений вихідний проєкт; поточна гілка lab-1.
Це підготовлені коміти, а не запис ваших попередніх дій. Віддаленого репозиторію ще немає.
.gitignore виключає Library, Temp, Logs та інші відновлювані файли; Assets, Packages,
ProjectSettings і .meta залишаються під контролем. Згенеровані сцени/матеріали/налаштування
треба зберегти й закомітити ПІСЛЯ першого запуску й перевірки.
Найпростіше: встановіть GitHub Desktop, File → Add local repository, виберіть папку проєкту.
Після успішної перевірки та збереження сцени (Ctrl+S), вийдіть із Play Mode та закрийте Unity.
На lab-1 перегляньте Changes, зробіть commit згенерованих файлів, Publish repository / Publish branch.
Перейдіть на main, Branch → Merge into current branch → lab-1, потім Push origin.
Залиште гілку lab-1 для перевірки викладачем. Для наступної роботи створіть lab-2 від main.
Альтернатива через Git (за наявності налаштованих user.name/user.email):
    git status
    git branch
    git add -A
    git commit -m "Save generated Lab 01 assets after verification"
    git switch main
    git merge --no-ff lab-1 -m "Merge Lab 01"
Публікація на GitHub вимагає вашого акаунта й авторизації; не завантажуйте зайві приватні файли.

4. ЩО ЗМІНЕНО
Робочий стіл, Gravity_Test_Part, GravityDemo.cs, індикація результату і клавіша G;
цільова версія Unity 6.3 LTS, залежності URP 17.3 і Cinemachine 3.1.8;
стандартна система Input при її наявності, Git, .gitignore, текстова серіалізація Unity.
Попередня механіка робота, анімовані Prefab-деталі, теги, камери та місія збережені.
Архів містить вихідний проєкт з генератором, а не готовий виконуваний файл.
Статичну перевірку файлів і Git виконано. Unity Editor у середовищі підготовки недоступний,
тому компіляція і фактична робота нових змін потребують перевірки на вашому ПК.
