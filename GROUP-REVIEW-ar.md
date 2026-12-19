# مراجعة مجموعات الملفات مقابل src

اعتمد صاحب المشروع `src` مصدرًا أساسيًا. مجلدات المستودع تجمع ملفات من مواقع مختلفة على السيرفر وليست بالضرورة مسارات البناء أو التثبيت. هذا التقرير مرحلي؛ لا يكفي اكتشاف المراجع النصية لإثبات التفعيل أو عدم الاستخدام. لا يُنقل أي نظام أو يُحذف قبل فحص تهيئته وتبعياته والتجربة.

## ملفات C# الإضافية غير الموجودة في src

كل ملف أدناه موجود في المجموعة المرجعية، ولا توجد مطابقة لاسمه في ملفات C# الحالية ضمن src. قد يحمّله Studio أو Harmony أو كود خارجي بطرق غير مباشرة؛ لا يعني ذلك أنه غير مستخدم على السيرفر.

| الملف | مرجع صريح للاسم متبوعًا بنقطة داخل ملفات C# المرجعية الأخرى |
|---|---|
| `New folder/BattleKeep.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/BattleSize.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/EncounterTimer.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/FieldShare.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/GameWatch.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/Guards.cs` | `GameWatch.cs:135`, `GameWatch.cs:217`, `OwnerSync.cs:182`, `OwnerSync.cs:188`, `OwnerSync.cs:201`, `ScreenCheck.cs:48`, `ScreenCheck.cs:92`, `ScreenCheck.cs:129` |
| `New folder/HealthWatch.cs` | `LogGuard.cs:58`, `LogGuard.cs:94` |
| `New folder/LogGuard.cs` | `HealthWatch.cs:265` |
| `New folder/MemClean.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/NativeCrash.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/OwnerSync.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/PlayerHits.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/RealmCourt.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/RealmDiplomacy.cs` | `RealmCommands.cs:100`, `RealmCommands.cs:101`, `RealmCommands.cs:102`, `RealmCommands.cs:103`, `RealmCommands.cs:104`, `RealmCommands.cs:105`, `RealmCommands.cs:106`, `RealmCommands.cs:532` |
| `New folder/RealmEvents.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/RealmHerald.cs` | `RealmCommands.cs:579`, `RealmCommands.cs:655`, `RealmCommands.cs:672`, `RealmCommands.cs:682` |
| `New folder/RealmLetters.cs` | `RealmText.cs:316` |
| `New folder/SallySmart.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/SaveWatch.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/ScreenCheck.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/SiegeHelp.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/Stragglers.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/ThumbWatch.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/VoiceCache.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |
| `New folder/WorldTrim.cs` | لم يُعثر على استدعاء نصي مباشر في ملفات المجموعة الحالية |

## ملفات بأسماء مشتركة ومحتوى مختلف

لا تُستبدل نسخة src تلقائيًا: قد تحتوي إحداهما إصلاحات أو أنظمة غير موجودة في الأخرى. الإحصاء فرق أسطر فقط، وليس حكمًا على الأفضلية.

| الملف المرجعي | الملف الأساسي |
|---|---|
| `New folder/AdminClient.cs` | `src/system/AdminClient.cs` |
| `New folder/AdminHost.cs` | `src/system/AdminHost.cs` |
| `New folder/Battle.cs` | `src/system/Battle.cs` |
| `New folder/CoopClean.cs` | `src/system/CoopClean.cs` |
| `New folder/CrashRescue.cs` | `src/system/CrashRescue.cs` |
| `New folder/GameRules.cs` | `src/system/GameRules.cs` |
| `New folder/KingdomRules.cs` | `src/system/KingdomRules.cs` |
| `New folder/Life.cs` | `src/system/Life.cs` |
| `New folder/Looters.cs` | `src/system/Looters.cs` |
| `New folder/Maintenance.cs` | `src/system/Maintenance.cs` |
| `New folder/MissionGuard.cs` | `src/system/MissionGuard.cs` |
| `New folder/PartyHold.cs` | `src/system/PartyHold.cs` |
| `New folder/PlayerArchive.cs` | `src/system/PlayerArchive.cs` |
| `New folder/PlayerWatch.cs` | `src/system/PlayerWatch.cs` |
| `New folder/RealmClan.cs` | `src/system/RealmClan.cs` |
| `New folder/RealmCommands.cs` | `src/system/RealmCommands.cs` |
| `New folder/RealmCore.cs` | `src/system/RealmCore.cs` |
| `New folder/RealmOrders.cs` | `src/system/RealmOrders.cs` |
| `New folder/RealmStore.cs` | `src/system/RealmStore.cs` |
| `New folder/RealmText.cs` | `src/system/RealmText.cs` |
| `New folder/RealmUi.cs` | `src/system/RealmUi.cs` |
| `New folder/RealmWar.cs` | `src/system/RealmWar.cs` |
| `New folder/SafetyNet.cs` | `src/system/SafetyNet.cs` |
| `New folder/Succession.cs` | `src/system/Succession.cs` |
| `New folder/UiEscape.cs` | `src/system/UiEscape.cs` |
| `New folder/UiKeep.cs` | `src/system/UiKeep.cs` |
| `New folder/WorldBalance.cs` | `src/system/WorldBalance.cs` |
| `New folder/WorldRepair.cs` | `src/system/WorldRepair.cs` |

## فحص الواجهات والبيانات

- `XML/EscapeMenu.xml` موجودة كملف مرجعي، لكن لم يثبت أنها الواجهة المستخدمة في البناء الحالي؛ لا يكفي الملف وحده لتشخيص زر Esc.
- بيانات `json` قد تكون ملفات حالة العالم الحقيقية، وليست جزءًا آمنًا لإعادة تركيب المود على سيرفر آخر. لا تُحذف ولا تُنشر دون مراجعة الاعتماد والخصوصية.
- ملفات اللعبة، Coop وأدوات بناء Studio غير متوفرة هنا؛ فحص أسماء الملفات وXML لا يغني عن بناء C# 5 أو اختبار التوافق داخل اللعبة.

## ما أُنجز

- أُزيلت فقط نسخ C# الـ38 المطابقة بايتًا لملفات src، مع بقاء نسخ src. بقية الملفات محفوظة.
- المطلوب لاحقًا مقارنة الأنظمة المختلفة ملفًا بملف، وتحديد الاستدعاءات ومراجع البناء وقواعد التشغيل، ثم اقتراح الدمج أو الاستبعاد مع اختبار معزول.

## تحديث جولة الإصلاح

- `src/system/GameRules.cs`: لا يُحفظ وقت ملف القواعد إلا بعد نجاح تطبيقه؛ يبقى التغيير قابلًا لإعادة المحاولة عند طرح استثناء. هذا لا يضمن اكتشاف كل JSON غير الصحيح لأن المحلل الحالي متساهل ويحتاج مراجعة مستقلة.
- `src/system/RealmTrade.cs`: فشل بناء الطرق لا يسجل نجاحًا وهميًا، وفشل كتابة ملف الطرق يُسجّل ويُعاد بفاصل 30 ثانية بدل إخفائه. فشل إعادة البناء بعد بناء سابق يُعاد في يوم اللعبة التالي، وليس فورًا.
- في النسخ المرجعية توجد ميزات أحدث مثل حماية مهل `RealmOrders`، و`BattleKeep` و`SallySmart` و`FieldShare`، لكنها تعتمد على ملفات وتهيئة وتكامل غير متحقق منه. لم تُنسخ تلقائيًا ولم يُدّعَ إصلاحها.
- المستودع عام وملفات `json` تتضمن سجلات وحالة تشغيل يحتمل احتواؤها على بيانات لاعبين. يُنصح بمراجعة الخصوصية وتقييد الوصول ومعالجة تاريخ Git عند اللزوم؛ لم تُفحص محتوياتها أو تُحذف دون تحديد أثرها.
- هذه ليست مراجعة كاملة لكل منطق الملفات. لم تتوفر مراجع Bannerlord/Coop أو Studio أو بيئة التوأم؛ الفحص الذي أُجري لصياغة C# وXML ليس بناءً أو اختبارًا وظيفيًا.

## جولة فحص XML وC# وJSON

- فُحصت صياغة 234 ملف XML و51 ملف XSD بمحلل XML: لم يبقَ خطأ صياغة بعد تصحيح إعلان ترميز `XML2/task-before-system.xml` ليتوافق مع UTF-8 الفعلي. الملف نسخة مرجعية لمهمة ويندوز؛ يلزم التأكد من مكان استخدامه قبل تركيبه.
- فُحصت صياغة 119 ملف C# بمحلل tree-sitter (66 في src و53 مرجعًا): لم تظهر أخطاء نحوية. هذا ليس بناء C# 5 ولا يتحقق من الأنواع والمراجع أو سلوك Coop.
- فُحصت 67 ملف JSON و6 ملفات JSONL: ثلاثة ملفات إعدادات تحتوي تعليقات وتُقرأ بصيغة JSON5 لا JSON الصارمة، ويجب المحافظة عليها كما هي. `json/game-binaries.json` غير صالح ويبدو جزءًا مبتورًا؛ لم يُخترع محتواه ويجب استبداله بالأصل الكامل بعد معرفة وظيفته. جميع JSONL صالحة نحويًا.
- عُدّلت قراءة القواعد في `GameRules.cs` لرفض الجذر الذي ليس كائنًا بدل تحويله إلى قواعد فارغة. محلل Mj متساهل ولا يتحقق بعد من كل حالات JSON الفاسد، لذلك لا يعد هذا تحققًا شاملًا.
- عُدّل تسجيل الواجهات في `UiStart.cs` كي لا يتطلب وجود ملف شاشة معطلة عمدًا في `ui-off.txt`. يجب تجربة الشاشات المعطلة وتبعياتها في اللعبة.
- أضيف اختبار `python -m unittest discover -s tests -v` لفحص صياغة الملفات؛ يستثني ملفات JSON5 وملف snapshot المبتور من فحص JSON الصارم، مع اختبار بقية الملفات وسجلات JSONL.
- الفحص النحوي لكل الملفات لا يعني فحص منطقها ملفًا ملفًا، ولا يحسم مشكلة Esc في المدينة. لم تتوفر DLL اللعبة ومشروع Studio ومصادر Coop الأصلية أو بيئة الاختبار، ولم تُبنَ أو تُنشر نسخة.
