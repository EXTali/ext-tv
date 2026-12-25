<div dir="rtl" align="center">

<img src="ui/logo.png" width="130" alt="EXT TV">

# EXT TV

**قنوات العراق والعالم بمكان واحد**

Developed by **EXT Ali**

### [⬇ نزّل EXT TV لويندوز](https://github.com/EXTali/ext-tv/releases/latest/download/EXT-TV-Setup.exe)

ويندوز 10 و11، 64 بت. مجانية، بلا إعلانات، وبلا حساب.

<img src="docs/home.png" width="900" alt="الواجهة الرئيسية">

</div>

<div dir="rtl">

## شنو بيها

- **أكثر من 900 قناة مجانية** مرتبة: عراقية، كردية، أخبار، رياضة، أفلام، أطفال، وثائقي، أغاني، دينية، إذاعات، وحسب البلد.
- **بحث ذكي**: اكتب حروف من الاسم، أو غلط إملائي، أو بالإنكليزي، أو حتى والكيبورد مقلوب.
- **توقف وترجّع البث المباشر** لحد 40 دقيقة (حسب الجودة والمساحة الفارغة)، وبضغطة ترجع للمباشر.
- **مشغّلها داخلها**: ما تحتاج VLC ولا أي برنامج ثاني.
- **تصلّح نفسها**: إذا انقطع رابط قناة تدوّر رابط جديد لحالها.
- **تتحدث لحالها** بالخلفية.
- **مفضلتك أول الصفحة**: اضغط القلب على أي قناة، وتلگاها گدامك كل ما تفتح الأداة.
- آخر ما شفت، شاشة صغيرة فوق البرامج، مؤقت نوم، وإضافة قنواتك برابط.

## التثبيت

1. نزّل `EXT-TV-Setup.exe` وافتحه.
2. إذا طلعت شاشة ويندوز الزرگاء: **More info** وبعدها **Run anyway**. تطلع لأن الأداة جديدة وما عليها شهادة مدفوعة. (بعض الحاسبات الجديدة شغال بيها **Smart App Control**: هذا يمنع كل برنامج بلا شهادة، وما بيه زر تجاوز، فالأداة ما تتثبت عليها لهسه.)
3. اضغط **ثبّت الآن**. ما تحتاج صلاحيات مدير.

## الأزرار

| الزر | يسوي |
|---|---|
| مسافة | إيقاف وتشغيل |
| ← → | رجوع وتقديم 10 ثواني |
| ↑ ↓ أو عجلة الماوس | الصوت |
| F أو دبل كليك | ملء الشاشة |
| Page Up / Page Down | القناة السابقة والتالية |
| L | قائمة القنوات |
| M | كتم |
| Ctrl + F | البحث |

## الحقوق

الأداة ما تبث ولا تخزن أي قناة. تجمع روابط بث مجانية منشورة للعامة، وأسماء القنوات وشعاراتها ومحتواها لأصحابها. ما بيها قنوات مدفوعة أو مشفرة.
صاحب قناة وتريد تشيلها؟ افتح [طلب هنا](https://github.com/EXTali/ext-tv/issues) وتنشال.

</div>

---

## English

EXT TV is a free Windows app for watching 900+ free-to-air live channels (Iraqi, Kurdish, Arabic, Turkish and international) in one tidy place. Built-in player, no VLC needed, live pause and rewind, smart Arabic/Latin search, self-repairing links, and signed automatic updates.

**Privacy:** no account, no ads, no tracking. The app talks only to the channel servers, the public channel lists (GitHub and its jsDelivr mirror) and Microsoft: a small connection test, plus the WebView2 engine if it is missing.

**Content:** the app hosts and streams nothing. It links to publicly available free streams; paid or encrypted channels are not included. Channel owners can request removal by [opening an issue](https://github.com/EXTali/ext-tv/issues).

**Build:** `powershell -ExecutionPolicy Bypass -File build.ps1 -Version 1.0` (uses the C# compiler that ships with Windows).

**Credits:** [iptv-org](https://github.com/iptv-org/iptv), [Free-TV](https://github.com/Free-TV/IPTV), [hls.js](https://github.com/video-dev/hls.js) (Apache-2.0), Microsoft WebView2, IBM Plex Sans Arabic and Reem Kufi (OFL). See [`lib`](lib).

Developed by **EXT Ali**. See [LICENSE](LICENSE).
