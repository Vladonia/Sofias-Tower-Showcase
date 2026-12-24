# Sofia’s Tower

Мобильный строительный кликер на Unity (C#, URP 2D). Строишь небоскрёб этаж за этажом, следишь, чтобы он не завалился, отбиваешься от дронов, тушишь пожары, перекрываешь газ и переживаешь землетрясения.

Игру назвал в честь своей кошки Софии, которая прожила со мной 13 лет - внутри титров есть отдельная вкладка в память о ней.

## Скриншоты

<table>
  <tr>
    <td><img src="https://github.com/user-attachments/assets/5872e502-78ad-4d0c-9eb2-aa8bf4b3b3c7" width="280" alt="Скриншот 1" /></td>
    <td><img src="https://github.com/user-attachments/assets/a2cf24fb-2b51-418f-9860-3c9183298fa8" width="280" alt="Скриншот 2" /></td>
  </tr>
  <tr>
    <td><img src="https://github.com/user-attachments/assets/eedfc880-6f10-459d-bd90-510f802c9184" width="280" alt="Скриншот 3" /></td>
    <td><img src="https://github.com/user-attachments/assets/0975cf27-e2f1-4606-ba11-3ee476bf77e0" width="280" alt="Скриншот 4" /></td>
  </tr>
  <tr>
    <td><img src="https://github.com/user-attachments/assets/66681c91-dd8f-4f2d-97d2-9f134a8f7668" width="280" alt="Скриншот 5" /></td>
    <td><img src="https://github.com/user-attachments/assets/0f9cfabc-bb0d-4de7-b62d-38556f519644" width="280" alt="Скриншот 6" /></td>
  </tr>
  <tr>
    <td><img src="https://github.com/user-attachments/assets/982b8385-8a8c-4570-ab04-e7840d015320" width="280" alt="Скриншот 7" /></td>
    <td><img src="https://github.com/user-attachments/assets/9d282c44-d74d-4d16-88d4-06b03f06b8d6" width="280" alt="Скриншот 8" /></td>
  </tr>
  <tr>
    <td><img src="https://github.com/user-attachments/assets/2e22a0dd-fad9-49ba-8ded-fbf06f57e86f" width="280" alt="Скриншот 9" /></td>
    <td><img src="https://github.com/user-attachments/assets/952f70c6-07e3-4e50-9081-f5f6c83acd6c" width="280" alt="Скриншот 10" /></td>
  </tr>
  <tr>
    <td><img src="https://github.com/user-attachments/assets/bf882532-7f8e-48fa-895b-d5af1b61db0a" width="280" alt="Скриншот 11" /></td>
    <td><img src="https://github.com/user-attachments/assets/df52f57e-434b-4906-bc67-1f2d08fb329e" width="280" alt="Скриншот 12" /></td>
  </tr>
  <tr>
    <td><img src="https://github.com/user-attachments/assets/5ce72696-ef4a-47b3-afed-b01146cd1c0a" width="280" alt="Скриншот 13" /></td>
    <td><img src="https://github.com/user-attachments/assets/c5a47264-f9d1-440f-8b44-00c0ebfbcb74" width="280" alt="Скриншот 14" /></td>
  </tr>
</table>

## Что внутри кода

В репозитории выложены скрипты проекта (`Scripts/`) без сцен, спрайтов и аудио.

- **Стройка и физика:** установка этажей, скрепление соседних блоков в единый монолит, расчёт урона и баланса башни.
- **Катастрофы и службы:** налёты дронов (отбиваются балконами ПВО), пожары, утечки газа, короткие замыкания, преступления и землетрясения. Для автоматизации можно построить Депо и качать Пожарную, Ремонтную и Газовую службы, а также Полицию.
- **Прогрессия и Престиж:** апгрейды внутри забега, сюжетные задания, сброс башни ради очков Престижа и постоянное дерево улучшений.
- **Сохранения:** автосейв активного забега каждые 30 секунд и при сворачивании приложения в JSON - сохраняются позиции, углы, здоровье, уровни, ПВО и сварные группы этажей.
- **Реклама и 12-дневный VIP-сезон:** вознаграждаемая реклама Yandex Mobile Ads (два раздельных блока), стакуемый буст x2, шкала сезона на 200 роликов с дневным лимитом 20 в шкалу, 10 чекпоинтов стартового капитала и перенос 10% сезонного бонуса в постоянный VIP.
- **Графика и оптимизация:** целевые 30 FPS под мобилки, светлая и тёмная темы, общий 2D Shader Graph под окна, блэкаут и трещины (точность `Single` под OpenGL ES 3.0).

## Стек

Unity, C#, URP 2D, Shader Graph, TextMeshPro, Unity Input System, Yandex Mobile Ads SDK.
