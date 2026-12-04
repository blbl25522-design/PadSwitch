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
<a href="https://github.com/blbl25522-design/PadSwitch/releases/latest"><img src="https://img.shields.io/badge/%E2%AC%87%20Download-PadSwitch%20for%20Windows-2ea44f?style=for-the-badge" alt="Download PadSwitch"></a>
</p>

<p align="center"><img src="docs/main-en-light.png" alt="PadSwitch main window"></p>

---

<div dir="rtl">

## العربية

### ماذا يفعل البرنامج
- **تحويل نوع اليد:** اختر لكل يد: الأصلية، أو Xbox، أو PS4. البرنامج ينشئ يدًا افتراضية بالنوع الذي اخترته.
- **إخفاء اليد الأصلية:** حتى لا تظهر اليد مرتين في الألعاب (يحتاج HidHide).
- **البطارية:** تظهر لكل الأيادي، حتى بعد اليد الرابعة.
- **رسمة حية لكل يد:** الزر الذي تضغطه يضيء بالأخضر في مكانه، والبطاقة كلها تضيء لتعرف رقم اليد.
- **معايرة العصا:** تصحّح انحراف العصا.
- **تعيين الأزرار:** بدّل أي زر بآخر، أو حوّل زنادًا إلى زر، أو بدّل العصوين.
- **الاهتزاز:** أوقفه أو اختر قوته لكل يد.
- **الإضاءة:** لون وسطوع شريط الإضاءة في يد سوني 4 و5، وسطوع زر Xbox.
- **الواجهة:** عربية وإنجليزية، ووضع فاتح وداكن، وخيار التشغيل مع ويندوز.

### المتطلبات
| الشيء | لماذا | التحميل |
|---|---|---|
| Windows 10 أو 11 بنظام 64 بت | | |
| **ViGEmBus** | لإنشاء اليد الافتراضية (مطلوب) | [صفحة التحميل](https://github.com/nefarius/ViGEmBus/releases/latest) |
| **HidHide** | لإخفاء اليد الأصلية (اختياري، لكنه مهم) | [صفحة التحميل](https://github.com/nefarius/HidHide/releases/latest) |

بعد تثبيت ViGEmBus وHidHide، أعد تشغيل الكمبيوتر.

### التثبيت والاستخدام
1. حمّل آخر نسخة من صفحة [Releases](../../releases/latest)، وهي ملف `PadSwitch-v1.0.zip`.
2. فك الضغط في أي مجلد.
3. شغّل `PadSwitch.exe`، ثم اختر **Xbox** أو **PS4** لكل يد.
4. فعّل **إخفاء الأيدي الأصلية** حتى لا تتكرر اليد في الألعاب.
5. أبقِ البرنامج مفتوحًا أثناء اللعب.

### ملاحظات
- **حد XInput:** ألعاب XInput ترى 4 أيادي Xbox فقط. حوّل الباقي إلى PS4 إذا كانت اللعبة تدعم أيادي سوني.
- **أيادي سوني 5:** تُحوَّل إلى Xbox أو PS4، لأن ViGEmBus لا يدعم يد سوني 5 افتراضية.
- **حفظ الإعدادات:** تُحفظ في `%LOCALAPPDATA%\PadSwitch`.

</div>

---

## English

### What it does
- **Change the pad type:** per pad, choose Original, Xbox or PS4. PadSwitch creates a virtual pad of the chosen type.
- **Hide the original pad:** so it does not show up twice in games (needs HidHide).
- **Battery:** shown for every pad, including pads past the fourth.
- **Live drawing of each pad:** pressed buttons light up green in their place, and the whole card lights up so you know which number it is.
- **Stick calibration:** fixes stick drift.
- **Button remapping:** swap buttons, turn a trigger into a button, or swap the sticks.
- **Rumble:** turn it off or set its strength per pad.
- **Light:** colour and brightness of the PS4 and PS5 light bar, and the brightness of the Xbox button.
- **Interface:** Arabic and English, light and dark mode, and start with Windows.

### Requirements
| What | Why | Download |
|---|---|---|
| Windows 10 or 11, 64-bit | | |
| **ViGEmBus** | creates the virtual pads (required) | [download page](https://github.com/nefarius/ViGEmBus/releases/latest) |
| **HidHide** | hides the original pads (optional, recommended) | [download page](https://github.com/nefarius/HidHide/releases/latest) |

Restart the PC after installing ViGEmBus and HidHide.

### Install and use
1. Download the latest `PadSwitch-v1.0.zip` from [Releases](../../releases/latest).
2. Unzip it anywhere.
3. Run `PadSwitch.exe` and pick **Xbox** or **PS4** for each pad.
4. Turn on **Hide converted original pads** so pads are not doubled in games.
5. Keep PadSwitch open while playing.

### Notes
- **XInput limit:** XInput games only see 4 Xbox pads. Convert the rest to PS4 if the game supports PlayStation pads.
- **PS5 pads:** they convert to Xbox or PS4, because ViGEmBus has no virtual PS5 pad.
- **Settings:** saved in `%LOCALAPPDATA%\PadSwitch`.

### Build from source
No SDK needed. The C# compiler and the Windows Runtime metadata ship with Windows 10/11.
```
build.cmd
```
Then put an x64 `SDL3.dll` next to `PadSwitch.exe` (from [SDL releases](https://github.com/libsdl-org/SDL/releases)).

Self-tests: `PadSwitch.exe --unittest out.txt` (logic only), `--selftest out.txt` and `--engine-test out.txt` (need ViGEmBus; close PadSwitch first).

---

<p align="center">
<img src="docs/main-ar-dark.png" width="49%" alt="Arabic, dark mode">
<img src="docs/settings.png" width="40%" alt="Pad settings">
</p>

## License
MIT. See [LICENSE](LICENSE). Third-party parts: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
