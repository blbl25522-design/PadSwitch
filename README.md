<p align="center"><img src="docs/icon.png" width="96" alt="PadSwitch icon"></p>

<h1 align="center">PadSwitch</h1>

<p align="center">
Turn any controller into an <b>Xbox</b> or <b>PS4</b> controller, see every pad's <b>battery</b>,<br>
and get past the <b>4-pad XInput limit</b>, in one simple window.
</p>

<p align="center" dir="rtl">
حوّل أي يد تحكم إلى يد <b>Xbox</b> أو <b>PS4</b>، وشاهد <b>بطارية</b> كل يد،<br>
وتجاوز حدّ <b>4 أيادٍ في XInput</b>، من نافذة واحدة بسيطة.
</p>

<p align="center">
<a href="https://github.com/blbl25522-design/PadSwitch/releases/latest"><img src="docs/download.png" width="320" alt="Download PadSwitch"></a>
</p>

<p align="center"><img src="docs/main-en-light.png" alt="PadSwitch main window"></p>
<p align="center"><img src="docs/profiles.png" width="420" alt="Profiles menu"> <img src="docs/settings.png" width="330" alt="Pad settings with the live motion test"></p>

---

## English

### What it does
- **Change the pad type:** per pad, choose Original, Xbox or PS4. PadSwitch creates a virtual pad of the chosen type.
- **Hide the original pad:** so it does not show up twice in games (needs HidHide).
- **Battery:** shown for every pad, including pads past the fourth.
- **Profiles:** All Xbox, All PS4, All original, a ready-made **Brawlhalla up to 8 players** profile, or save your current setup as your own named profile (for a pad or a game).
- **Profile shortcuts:** a keyboard shortcut (like Ctrl+Alt+1) or a pad button combination (two or more buttons). Works while PadSwitch is in the background; press it again to turn the profile off and go back to the setup before.
- **Pause:** the Pause button stops all conversion and shows the original pads without closing PadSwitch; Resume brings your setup back.
- **Motion (gyro):** the motion of PS4, PS5 and other pads with a sensor reaches the virtual PS4 pad, with a live test in the settings and a switch to turn it off.
- **A drawing of each pad:** Steam-style drawings for PS3, PS4, PS5, Xbox, Xbox 360, Switch Pro, Joy-Con (pair, left or right), Steam Controller, and a general one for other pads. Pressed buttons light up green in their place, and the whole card lights up so you know which number it is.
- **Both triggers on every Xbox pad:** pressing LT and RT together reads correctly on all Xbox pads, wired or with the wireless adapter, even past four pads.
- **Stick calibration:** fixes stick drift.
- **Button remapping:** swap buttons, turn a trigger into a button, or swap the sticks.
- **Rumble:** turn it off or set its strength per pad.
- **Light:** colour and brightness of the PS4 and PS5 light bar, and the brightness of the Xbox button.
- **Driver check:** at start PadSwitch checks ViGEmBus (copies and version), HidHide and other pad tools, and shows one plain warning when something will get in the way.
- **Player order:** each player presses A in turn; the virtual pads are plugged in that order, so games number the players the same way every time.
- **Tray icon:** closing the window keeps PadSwitch running next to the clock; Exit is in its right-click menu.
- **Steam Input:** Steam's own virtual pad is ignored, so pads are not shown twice.
- **Interface:** Arabic and English, light and dark mode, and start with Windows.
- **Unique PS4 pads:** with the Brawlhalla profile every virtual PS4 pad gets its own DualShock 4 id (from SDL's list), so games that mix up identical pads tell all 8 apart.
- **Control from other apps:** `PadSwitch.exe --profile "*ps4"`, `--hide on|off`, `--startup on|off`, `--mode Xbox|Ps4|Original <pad>`, `--rumble <percent> <pad>`, `--light <percent> <pad>` and `--show` reach the open PadSwitch (or start it in the tray). It writes its state and controllers to `%LOCALAPPDATA%\PadSwitch\status.txt`. [ConsoleMode-Arabic](https://github.com/blbl25522-design/ConsoleMode-Arabic) uses this to control PadSwitch from the couch.
- **Player order and companions from other apps:** `--order` starts "each player presses A" and `--order-stop` ends it (the status file shows `picking=2/4`). `--companion <exe>` lets another program read the real pads while PadSwitch hides them from games (it is added to HidHide next to PadSwitch and removed with it). While that program touches `%LOCALAPPDATA%\PadSwitch\mute.txt`, the virtual pads stay at rest, so a menu shown over a game does not move the game.

### Requirements
| What | Why | Download |
|---|---|---|
| Windows 10 or 11, 64-bit | | |
| **ViGEmBus** | creates the virtual pads (required) | [download page](https://github.com/nefarius/ViGEmBus/releases/latest) |
| **HidHide** | hides the original pads (optional, recommended) | [download page](https://github.com/nefarius/HidHide/releases/latest) |

Restart the PC after installing ViGEmBus and HidHide.

### Install and use
1. Download the latest `PadSwitch-v1.6.0.zip` from [Releases](../../releases/latest).
2. Unzip it anywhere.
3. Run `PadSwitch.exe` and pick **Xbox** or **PS4** for each pad.
4. Turn on **Hide converted original pads** so pads are not doubled in games.
5. Keep PadSwitch running while playing (closing the window keeps it in the tray).

### Notes
- **XInput limit:** XInput games only see 4 Xbox pads. Convert the rest to PS4 if the game supports PlayStation pads.
- **PS5 pads:** they convert to Xbox or PS4, because ViGEmBus has no virtual PS5 pad.
- **Settings:** saved in `%LOCALAPPDATA%\PadSwitch`.

### If a pad stays hidden from games
PadSwitch shows the pads again when it closes, even after a freeze or a forced close. If the PC shuts down while it runs, Windows shows them again at the next sign-in, even if PadSwitch was deleted. If a pad is still hidden:
1. Open PadSwitch and close it, or
2. Open **HidHide Configuration Client** and untick the pad in the **Devices** tab.

### Problem or idea?
Open a [new issue](../../issues/new/choose) and pick "Bug report" or "Feature request".

### Build from source
No SDK needed. The C# compiler and the Windows Runtime metadata ship with Windows 10/11.
```
build.cmd
```
Then put an x64 `SDL3.dll` next to `PadSwitch.exe` (from [SDL releases](https://github.com/libsdl-org/SDL/releases)).

Pad report: PadSwitch writes `%LOCALAPPDATA%\PadSwitch\pads.txt` with every pad and how it is read; attach it when reporting a pad problem.

Self-tests: `PadSwitch.exe --unittest out.txt` (logic only), `--selftest`, `--engine-test`, `--trigger-test`, `--window-test` and `--crash-test` with an output file (need ViGEmBus, `--crash-test` also HidHide; close PadSwitch first).

---

<div dir="rtl">

## العربية

### ماذا يفعل البرنامج
- **تحويل نوع اليد:** اختر لكل يد: الأصلية، أو Xbox، أو PS4. البرنامج ينشئ يدًا افتراضية بالنوع الذي اخترته.
- **إخفاء اليد الأصلية:** حتى لا تظهر اليد مرتين في الألعاب (يحتاج HidHide).
- **البطارية:** تظهر لكل الأيادي، حتى بعد اليد الرابعة.
- **البروفايلات:** الكل Xbox، الكل PS4، الكل أصلي، وبروفايل جاهز لـ **Brawlhalla حتى 8 لاعبين**، أو احفظ إعدادك الحالي كبروفايل باسمك (ليد معيّنة أو للعبة معيّنة).
- **اختصار لكل بروفايل:** من الكيبورد (مثل Ctrl+Alt+1) أو من اليد (زرّان أو أكثر معًا). يعمل والبرنامج في الخلفية، والضغط عليه مرة ثانية يُطفئ البروفايل ويعيد ما كان قبله.
- **إيقاف مؤقت:** زر «إيقاف» يوقف كل التحويل ويُظهر الأيادي الأصلية دون إغلاق البرنامج، و«تشغيل» يعيد إعدادك.
- **الحركة (Gyro):** حركة يد سوني 4 و5 (وأيادٍ أخرى فيها حساس) تصل إلى يد PS4 الافتراضية، مع تجربة حيّة في الإعدادات وخيار لإيقافها.
- **رسمة لكل يد:** رسومات بأسلوب ستيم لسوني 3 و4 و5، وXbox، وXbox 360، وSwitch Pro، وJoy-Con (زوج أو يسار أو يمين)، وSteam Controller، ورسمة عامة لباقي الأيادي. الزر الذي تضغطه يضيء بالأخضر في مكانه، والبطاقة كلها تضيء لتعرف رقم اليد.
- **الزنادان معًا في كل يد Xbox:** الضغط على LT وRT معًا يُقرأ صحيحًا في كل أيادي Xbox، بالسلك أو بالمستقبل اللاسلكي، حتى بعد اليد الرابعة.
- **معايرة العصا:** تصحّح انحراف العصا.
- **تعيين الأزرار:** بدّل أي زر بآخر، أو حوّل زنادًا إلى زر، أو بدّل العصوين.
- **الاهتزاز:** أوقفه أو اختر قوته لكل يد.
- **الإضاءة:** لون وسطوع شريط الإضاءة في يد سوني 4 و5، وسطوع زر Xbox.
- **فحص التعريفات:** عند التشغيل يفحص PadSwitch تعريف ViGEmBus (عدد نسخه وإصداره) وHidHide والبرامج الأخرى للأيادي، ويُظهر تحذيرًا واحدًا واضحًا إذا وُجد ما يعطّل التحويل.
- **ترتيب اللاعبين:** كل لاعب يضغط A على يده بالدور، فتوصَّل الأيادي الافتراضية بهذا الترتيب، وترقّم الألعاب اللاعبين بالترتيب نفسه كل مرة.
- **أيقونة بجانب الساعة:** إغلاق النافذة يُبقي PadSwitch شغالًا بجانب الساعة، والخروج من قائمة الزر الأيمن.
- **Steam Input:** يتجاهل البرنامج اليد الوهمية التي يصنعها Steam، فلا تظهر الأيادي مرتين.
- **الواجهة:** عربية وإنجليزية، ووضع فاتح وداكن، وخيار التشغيل مع ويندوز.
- **أيادي PS4 مميزة:** مع بروفايل Brawlhalla تأخذ كل يد PS4 افتراضية رقما خاصا من أرقام DualShock 4 في قائمة SDL، فتفرّق الألعاب بين الأيادي الثمانية.
- **التحكم من برامج أخرى:** الأوامر `PadSwitch.exe --profile "*ps4"` و`--hide on|off` و`--startup on|off` و`--mode Xbox|Ps4|Original <اليد>` و`--rumble <النسبة> <اليد>` و`--light <النسبة> <اليد>` و`--show` تصل إلى PadSwitch المفتوح (أو تشغّله بجانب الساعة)، ويكتب حالته وأياديه في `%LOCALAPPDATA%\PadSwitch\status.txt`. يستخدمها [ConsoleMode-Arabic](https://github.com/blbl25522-design/ConsoleMode-Arabic) للتحكم في PadSwitch من الكنب.
- **ترتيب اللاعبين وبرامج مرافقة:** الأمر `--order` يبدأ «كل لاعب يضغط A» و`--order-stop` ينهيه (ويظهر التقدم في ملف الحالة `picking=2/4`). والأمر `--companion <البرنامج>` يسمح لبرنامج آخر بقراءة الأيادي الحقيقية وهي مخفية عن الألعاب (يضاف إلى HidHide بجانب PadSwitch ويُزال معه). وما دام ذلك البرنامج يحدّث الملف `%LOCALAPPDATA%\PadSwitch\mute.txt` تبقى الأيادي الافتراضية ساكنة، فلا تتحرك اللعبة خلف قائمته.

### المتطلبات
| الشيء | لماذا | التحميل |
|---|---|---|
| Windows 10 أو 11 بنظام 64 بت | | |
| **ViGEmBus** | لإنشاء اليد الافتراضية (مطلوب) | [صفحة التحميل](https://github.com/nefarius/ViGEmBus/releases/latest) |
| **HidHide** | لإخفاء اليد الأصلية (اختياري، لكنه مهم) | [صفحة التحميل](https://github.com/nefarius/HidHide/releases/latest) |

بعد تثبيت ViGEmBus وHidHide، أعد تشغيل الكمبيوتر.

### التثبيت والاستخدام
1. حمّل آخر نسخة من صفحة [Releases](../../releases/latest)، وهي ملف `PadSwitch-v1.6.0.zip`.
2. فك الضغط في أي مجلد.
3. شغّل `PadSwitch.exe`، ثم اختر **Xbox** أو **PS4** لكل يد.
4. فعّل **إخفاء الأيدي الأصلية** حتى لا تتكرر اليد في الألعاب.
5. أبقِ البرنامج شغالًا أثناء اللعب (إغلاق النافذة يُبقيه بجانب الساعة).

### ملاحظات
- **حد XInput:** ألعاب XInput ترى 4 أيادي Xbox فقط. حوّل الباقي إلى PS4 إذا كانت اللعبة تدعم أيادي سوني.
- **أيادي سوني 5:** تُحوَّل إلى Xbox أو PS4، لأن ViGEmBus لا يدعم يد سوني 5 افتراضية.
- **حفظ الإعدادات:** تُحفظ في `%LOCALAPPDATA%\PadSwitch`.

### إذا بقيت يدك مخفية عن الألعاب
البرنامج يُظهر الأيادي وحده عند إغلاقه، وحتى إذا علِق أو أُغلق إجباريًا. وإذا انطفأ الجهاز وهو يعمل، يُظهرها ويندوز عند تسجيل الدخول التالي، حتى لو حذفت PadSwitch. وإذا بقيت مخفية رغم ذلك:
1. افتح PadSwitch ثم أغلقه، أو
2. افتح **HidHide Configuration Client** وأزل علامة ✓ عن اليد في تبويب **Devices**.

### مشكلة أو اقتراح؟
افتح [Issue جديدًا](../../issues/new/choose) واختر «مشكلة» أو «اقتراح ميزة».

</div>

---

<p align="center">
<img src="docs/main-ar-dark.png" width="49%" alt="Arabic, dark mode">
<img src="docs/settings.png" width="40%" alt="Pad settings">
</p>

## License
MIT. See [LICENSE](LICENSE). Third-party parts: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
