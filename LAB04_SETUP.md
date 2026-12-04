# TechLabVR — лабораторна 4: Hand Tracking

Робота продовжує наявний проєкт (Unity 6.3 LTS, XRI 3.2.1, OpenXR). Архів є доповненням до репозиторію після Merge lab-3, а не самостійним Unity-проєктом. Він не містить і не замінює ваші збережені сцени.

## Встановлення

1. Вийти з Play, зберегти сцену, закрити Unity. Переконатися, що зміни lab-3 закомічені та об'єднані з main.
2. Розпакувати архів. Відкрити PowerShell у папці з Apply-Lab04.ps1 (в адресному рядку Провідника ввести powershell).
3. Виконати `powershell -NoProfile -ExecutionPolicy Bypass -File .\Apply-Lab04.ps1`. За іншого шляху додати `-Target 'D:\UnityProjects\TechLabVR'`.
4. Відкрити TechLabVR_FinalGit через Unity Hub. Unity встановить XR Hands 1.6.1 через Package Manager. Якщо пакет вже встановлено, скрипт залишає його версію. Samples і Starter Assets не імпортувати.
5. У меню TechLab > Lab 04 вибрати Build or Open Hand Tracking Scene. Створюється копія Lab02 зі своїм скриптом рук, окремою сценою Lab04; Lab03 та її планшет залишаються у своїй сцені.
6. Перевірити Edit > Project Settings > XR Plug-in Management (Standalone): Initialize XR on Startup та OpenXR увімкнено. OpenXR > Hand Tracking Subsystem увімкнено (генератор намагається встановити цю опцію; за потреби увімкнути вручну). Зберегти існуючий Oculus Touch Controller Profile для попередніх робіт. Якщо меню не з'явилося, перевірити Console та імпорт XR Hands, не імпортувати samples.

## Meta XR Simulator

- Runtime enabled, Meta Quest 3. Inputs > Input settings > Left input / Right input: Hand (замість Controller). Можна залишити лише праву руку, якщо так зручніше. Перезапустити Play.
- За офіційними стандартними прив'язками Meta: 1 — Aim / відкрита рука, 2 — Poke, 3 — Pinch, 4 — Grab. ЛКМ також може перемикати позу Pinch на час утримання. Перевірити саме свої прив'язки в Input bindings > Hand actions. Переміщення/повороти — за налаштуваннями симулятора; піднести руку до деталі, а не лише навести погляд.
- На панелі діагностики OPENXR HAND TRACKING, L/R, OPEN/PINCH, HOLD, відстань пальців у мм. Якщо обидві руки not tracked, перевірити feature Hand Tracking Subsystem, режим Hand та активний Runtime, зупинити/запустити Play. Не підміняти цей тест desktop-режимом.
- Піднести пальці до синьої деталі, вибрати Pinch, перемістити до зеленого гнізда, повернути відкриту позу. Підтвердження: MODULE INSTALLED, SNAP YES. Знову щипком зняти модуль і перевірити MODULE REMOVED, потім встановити його повторно.
- Вибрати Poke, піднести кінчик вказівного пальця до TEST, відвести його. Лічильник має зрости. Доторкнутися до POWER, перевірити зміну OFF/ON. Провести кінчиком пальця по слайдеру; LOAD змінюється. Кнопки реагують на координати кінчика, а не на Grip/Trigger контролера.

## Desktop — лише допоміжна перевірка

Вийти з Play, вимкнути Initialize XR on Startup та Runtime симулятора. Play. Клікнути у Game. WASD — рух, миша — огляд, колесо — відстань руки, ЛКМ — щипок, ПКМ — імітація дотику, F8 — перезапуск, Esc — звільнити курсор. На панелі має бути DESKTOP HAND PREVIEW. Перед VR-перевіркою повернути Initialize XR on Startup і Runtime.

## Реалізація

Lab04Hands читає XRHandSubsystem.leftHand/rightHand та XRHandJoint.TryGetPose, відображає суглоби й сегменти пальців, обчислює відстань ThumbTip—IndexTip (32 мм — початок, 50 мм — завершення щипка), використовує XRI manual selection для XRGrabInteractable. Монтаж перевіряється через фактичний список обраних об'єктів XRSocketInteractor. Poke реалізований геометрично: перетин кінчиком пальця об'єму 3D-елемента, з перевіркою входу і виходу. Слайдер змінюється за локальною координатою X. Контролерні моделі/промені приховані лише в Lab04. Додано діагностику tracking loss; release при втраті трекінгу. Візуалізація рук — скелетна, не фотореалістична.

## Звіт і Git

Скріншоти: OPENXR HAND TRACKING і руки в Meta XR Simulator; PINCH/HOLD; MODULE INSTALLED; MODULE REMOVED; TEST і POWER ON; зміна LOAD; Hierarchy Lab04; Hand Tracking Subsystem; GitHub Merge lab-4. Фіксувати лише фактично перевірені результати.

Після перевірки: зберегти сцену, закрити Unity, git status, git add -A, git diff --cached --stat, git commit -m "Complete Lab 4: Hand tracking and pinch assembly", git push -u origin lab-4. Pull Request lab-4 -> main, Merge, не видаляти гілку.

## Документація

- https://docs.unity.cn/Packages/com.unity.xr.hands@1.6/api/UnityEngine.XR.Hands.OpenXR.html
- https://developers.meta.com/vr/documentation/unreal/xrsim-hand-tracking/

Вихідні файли перевірені статично, запуск і поведінка XR Hands потребують перевірки у вашій Unity та Meta XR Simulator.
