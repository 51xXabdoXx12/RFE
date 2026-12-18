# جرد أولي للملفات المرفوعة

**تحديث:** اختار صاحب المشروع `src` مصدرًا أساسيًا، وحُذفت 38 نسخة C# من `New folder` بعد التحقق من تطابقها حرفيًا مع نسخ `src`. الجدول أدناه يوثّق حالة الملفات عند استلامها قبل الحذف، وليس الحالة الحالية. الملفات المختلفة والإضافية محفوظة للمراجعة. لا توجد هنا أدوات بناء Studio للتحقق من مساراته.

هذا جرد آلي للملفات وليس مراجعة منطقية كاملة ملفًا ملفًا. الفحص الساكن لا يثبت الاستخدام؛ ملفات اللعبة وStudio قد تحمل الملفات بالاسم أو المسار. لا تحذف ملفات من السيرفر بناءً على هذا الجدول.

## ملاحظات مهمة

- نسختا C# تختلفان: `New folder` فيها 91 ملف C#، و`src` فيها 66؛ توجد 38 نسخة متطابقة بالبايت و28 اسمًا مشتركًا بمحتوى مختلف، إضافة إلى 25 ملفًا جديدًا. لا يجوز جمع المجلدين في بناء واحد دون حل تعريفات C# المكررة، ولا حذف أي مجموعة قبل تحديد مصدر بناء Studio.
- `XML2/task-before-system.xml`: الملف فعليًا UTF-8 ويعلن UTF-16، لذا يفشل محلل XML القياسي؛ لا يُعدّل حتى يُعرف مصدره واستخدامه.
- `json/game-binaries.json` لا يُحلّل كـ JSON كامل، ويبدو مبتورًا. ملفات الإعدادات الأخرى التي لم تُحلّل بصرامة قد تستخدم تعليقات JSONC، وهذا وحده ليس دليل فساد.
- ملفات الحالة والسجلات في json قد تتضمن بيانات اللاعبين والسيرفر؛ لا تُنشر ولا تُنسخ إلى بيئة تشغيل أو إلى تعديل السيرفر قبل مراجعة الخصوصية وتحديد الملفات اللازمة. الحذف من Git لا يمحو تاريخ المستودع.
- `XML/EscapeMenu.xml` شاشة منفصلة؛ هذا لا يثبت أنها المستخدمة في اللعبة الحالية أو سبب عطل Esc. لم تتوفر ملفات DLL اللعبة ومشروع البناء وCoop المطلوبة للتحقق.

## جرد كل ملف

الأحجام بالبايت. التطابق = SHA-256 للملف بالكامل؛ الاسم المشترك بمحتوى مختلف لا يعني أنه مكرر قابل للحذف.

| الملف | الحجم | الملاحظة الآلية |
|---|---:|---|
| `AUDIT-ar.md` | 17065 | يتطلب تحديد الاستخدام |
| `json/ages-seed.json` | 369 | JSON سليم شكليًا |
| `json/ages.json` | 8259 | JSON سليم شكليًا |
| `json/ai-hold.json` | 127 | JSON سليم شكليًا |
| `json/alerts.jsonl` | 964304 | يتطلب تحديد الاستخدام |
| `json/audit.jsonl` | 919928 | يتطلب تحديد الاستخدام |
| `json/bans.json` | 17 | JSON سليم شكليًا |
| `json/battle-balance.json` | 1471 | JSON سليم شكليًا |
| `json/battle-mix.json` | 308 | JSON سليم شكليًا |
| `json/build.json` | 77 | JSON سليم شكليًا |
| `json/catalog.json` | 160960 | JSON سليم شكليًا |
| `json/clan-armies.json` | 16 | JSON سليم شكليًا |
| `json/clans.json` | 59921 | JSON سليم شكليًا |
| `json/commands.json` | 347556 | JSON سليم شكليًا |
| `json/compat-mods.json` | 131193 | ليس JSON صارمًا؛ تحقق من JSONC أو التلف |
| `json/compat-records.json` | 15187 | JSON سليم شكليًا |
| `json/coodsz-server-tools.default.json` | 174 | JSON سليم شكليًا |
| `json/crash-signatures.json` | 286973 | JSON سليم شكليًا |
| `json/deaths.jsonl` | 1164507 | يتطلب تحديد الاستخدام |
| `json/deleted-characters.jsonl` | 4439 | يتطلب تحديد الاستخدام |
| `json/devices.json` | 3029 | JSON سليم شكليًا |
| `json/extents.json` | 160 | JSON سليم شكليًا |
| `json/fief-restore-done.json` | 126 | JSON سليم شكليًا |
| `json/fief-restore.json` | 7493 | JSON سليم شكليًا |
| `json/game-binaries.json` | 49152 | ليس JSON صارمًا؛ تحقق من JSONC أو التلف |
| `json/health.json` | 14374 | JSON سليم شكليًا |
| `json/hero-guard.json` | 545 | JSON سليم شكليًا |
| `json/heroes.json` | 367788 | JSON سليم شكليًا |
| `json/index-BuiKHMpD.js` | 3628606 | يتطلب تحديد الاستخدام |
| `json/index.js` | 784173 | يتطلب تحديد الاستخدام |
| `json/kingdom-revive-done.json` | 385 | JSON سليم شكليًا |
| `json/kingdom-revive.json` | 749 | JSON سليم شكليًا |
| `json/kingdom-shield.json` | 10856 | JSON سليم شكليًا |
| `json/known-players.json` | 21191 | JSON سليم شكليًا |
| `json/launchers.json` | 25923 | JSON سليم شكليًا |
| `json/logCleanWorker.js` | 210 | يتطلب تحديد الاستخدام |
| `json/logReport-Biw6-gzG.js` | 2438978 | يتطلب تحديد الاستخدام |
| `json/lord-archive.jsonl` | 372285 | يتطلب تحديد الاستخدام |
| `json/lord-trim-plan.json` | 62 | JSON سليم شكليًا |
| `json/mod-config.default.json` | 16693 | مطابق: `json/mod-config.json`; ليس JSON صارمًا؛ تحقق من JSONC أو التلف |
| `json/mod-config.json` | 16693 | مطابق: `json/mod-config.default.json`; ليس JSON صارمًا؛ تحقق من JSONC أو التلف |
| `json/mutes.json` | 2 | JSON سليم شكليًا |
| `json/net-slim.json` | 384 | JSON سليم شكليًا |
| `json/Newtonsoft.Json.dll` | 708896 | يتطلب تحديد الاستخدام |
| `json/notes.json` | 85 | JSON سليم شكليًا |
| `json/package.json` | 1146 | JSON سليم شكليًا |
| `json/players.json` | 6169 | JSON سليم شكليًا |
| `json/prices.json` | 33 | JSON سليم شكليًا |
| `json/realm-convoys.json` | 526 | JSON سليم شكليًا |
| `json/realm-diplomacy.json` | 25850 | JSON سليم شكليًا |
| `json/realm-events.json` | 32262 | JSON سليم شكليًا |
| `json/realm-ledger.json` | 18263 | JSON سليم شكليًا |
| `json/realm-orders.jsonl` | 4774272 | يتطلب تحديد الاستخدام |
| `json/realm-player-orders.json` | 2 | JSON سليم شكليًا |
| `json/realm-routes.json` | 39789 | JSON سليم شكليًا |
| `json/realm.json` | 68216 | JSON سليم شكليًا |
| `json/recreated.json` | 1551 | JSON سليم شكليًا |
| `json/repair.json` | 5183 | JSON سليم شكليًا |
| `json/restart-warnings.json` | 229 | JSON سليم شكليًا |
| `json/rules-live.json` | 19070 | JSON سليم شكليًا |
| `json/rules-schema.json` | 163557 | JSON سليم شكليًا |
| `json/rules-status.json` | 1000 | JSON سليم شكليًا |
| `json/rules.json` | 169 | JSON سليم شكليًا |
| `json/sally-cooldowns.json` | 173 | JSON سليم شكليًا |
| `json/save-stats.json` | 1337 | JSON سليم شكليًا |
| `json/schedule.json` | 12 | JSON سليم شكليًا |
| `json/server.json` | 224 | JSON سليم شكليًا |
| `json/studio-project.json` | 2593516 | JSON سليم شكليًا |
| `json/studio-settings.json` | 99 | JSON سليم شكليًا |
| `json/System.Text.Json.dll` | 731424 | يتطلب تحديد الاستخدام |
| `json/terrain-info.json` | 73 | JSON سليم شكليًا |
| `json/terrain.json` | 907165 | JSON سليم شكليًا |
| `json/test-mode.json` | 412 | JSON سليم شكليًا |
| `json/testers.json` | 281 | JSON سليم شكليًا |
| `json/twin-engine.js` | 44483 | يتطلب تحديد الاستخدام |
| `json/vk_swiftshader_icd.json` | 106 | JSON سليم شكليًا |
| `json/warnings.json` | 223 | JSON سليم شكليًا |
| `json/world-limits.json` | 970 | JSON سليم شكليًا |
| `json/world-snapshot.json` | 1005622 | JSON سليم شكليًا |
| `json/world-start.json` | 14430 | JSON سليم شكليًا |
| `json/world.json` | 57103 | JSON سليم شكليًا |
| `New folder/AdminClient.cs` | 40600 | اسم مشترك بمحتوى مختلف: `src/system/AdminClient.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/AdminHost.cs` | 203560 | اسم مشترك بمحتوى مختلف: `src/system/AdminHost.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/Battle.cs` | 127284 | اسم مشترك بمحتوى مختلف: `src/system/Battle.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/BattleAi.cs` | 28498 | مطابق: `src/system/BattleAi.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/BattleKeep.cs` | 9458 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/BattleMix.cs` | 11978 | مطابق: `src/system/BattleMix.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/BattleProbe.cs` | 15447 | مطابق: `src/system/BattleProbe.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/BattleSize.cs` | 4211 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/ClanReport.cs` | 9117 | مطابق: `src/system/ClanReport.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/CoopClean.cs` | 6443 | اسم مشترك بمحتوى مختلف: `src/system/CoopClean.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/CrashReport.cs` | 30207 | مطابق: `src/system/CrashReport.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/CrashRescue.cs` | 15484 | اسم مشترك بمحتوى مختلف: `src/system/CrashRescue.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/cs.pak` | 743351 | يتطلب تحديد الاستخدام |
| `New folder/Custom.cs` | 1782 | مطابق: `src/Custom.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/EncounterTimer.cs` | 9633 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/FairHits.cs` | 10201 | مطابق: `src/system/FairHits.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/FieldShare.cs` | 14693 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/GameRules.cs` | 35144 | اسم مشترك بمحتوى مختلف: `src/system/GameRules.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/GameWatch.cs` | 13532 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/Garrisons.cs` | 12119 | مطابق: `src/system/Garrisons.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/Guards.cs` | 30838 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/HealthWatch.cs` | 23130 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/HeroAges.cs` | 21198 | مطابق: `src/system/HeroAges.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/HeroBirthSync.cs` | 11309 | مطابق: `src/system/HeroBirthSync.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/HeroCard.cs` | 25039 | مطابق: `src/system/HeroCard.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/HeroGuard.cs` | 20474 | مطابق: `src/system/HeroGuard.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/HideoutWatch.cs` | 5416 | مطابق: `src/system/HideoutWatch.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/index-Dt-DeHUQ.css` | 88813 | يتطلب تحديد الاستخدام |
| `New folder/JoinSync.cs` | 30153 | مطابق: `src/system/JoinSync.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/KingdomRules.cs` | 89294 | اسم مشترك بمحتوى مختلف: `src/system/KingdomRules.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/Life.cs` | 44184 | اسم مشترك بمحتوى مختلف: `src/system/Life.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/LogGuard.cs` | 4862 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/Looters.cs` | 15884 | اسم مشترك بمحتوى مختلف: `src/system/Looters.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/Maintenance.cs` | 28287 | اسم مشترك بمحتوى مختلف: `src/system/Maintenance.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/MemClean.cs` | 6472 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/Microsoft.CodeAnalysis.CSharp.dll` | 7079200 | يتطلب تحديد الاستخدام |
| `New folder/MissionGuard.cs` | 5892 | اسم مشترك بمحتوى مختلف: `src/system/MissionGuard.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/ModuleCheck.cs` | 5446 | مطابق: `src/system/ModuleCheck.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/NativeCrash.cs` | 12170 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/NetInterest.cs` | 18694 | مطابق: `src/system/NetInterest.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/NetSlim.cs` | 42851 | مطابق: `src/system/NetSlim.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/OmCheck.cs` | 6756 | مطابق: `src/system/OmCheck.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/OwnerSync.cs` | 11408 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/PartyHold.cs` | 16052 | اسم مشترك بمحتوى مختلف: `src/system/PartyHold.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/PlayerArchive.cs` | 9232 | اسم مشترك بمحتوى مختلف: `src/system/PlayerArchive.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/PlayerHits.cs` | 5917 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/PlayerWatch.cs` | 13634 | اسم مشترك بمحتوى مختلف: `src/system/PlayerWatch.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/PriceRules.cs` | 2588 | مطابق: `src/PriceRules.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/Quiet.cs` | 7372 | مطابق: `src/system/Quiet.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/Realm.cs` | 24291 | مطابق: `src/system/Realm.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmClan.cs` | 34020 | اسم مشترك بمحتوى مختلف: `src/system/RealmClan.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmCommands.cs` | 46006 | اسم مشترك بمحتوى مختلف: `src/system/RealmCommands.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmCore.cs` | 26379 | اسم مشترك بمحتوى مختلف: `src/system/RealmCore.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmCourt.cs` | 9293 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmDiplomacy.cs` | 75713 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmEvents.cs` | 16287 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmHeirs.cs` | 8437 | مطابق: `src/system/RealmHeirs.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmHerald.cs` | 11720 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmLetters.cs` | 44030 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmOrders.cs` | 33072 | اسم مشترك بمحتوى مختلف: `src/system/RealmOrders.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmPolitics.cs` | 14831 | مطابق: `src/system/RealmPolitics.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmSpend.cs` | 8247 | مطابق: `src/system/RealmSpend.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmStore.cs` | 32483 | اسم مشترك بمحتوى مختلف: `src/system/RealmStore.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmText.cs` | 42131 | اسم مشترك بمحتوى مختلف: `src/system/RealmText.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmTrade.cs` | 7467 | مطابق: `src/system/RealmTrade.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmUi.cs` | 74630 | اسم مشترك بمحتوى مختلف: `src/system/RealmUi.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RealmWar.cs` | 34479 | اسم مشترك بمحتوى مختلف: `src/system/RealmWar.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RenownRules.cs` | 1588 | مطابق: `src/RenownRules.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/Rules.cs` | 8930 | مطابق: `src/Rules.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/RulesGate.cs` | 1431 | مطابق: `src/system/RulesGate.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/SafetyNet.cs` | 13191 | اسم مشترك بمحتوى مختلف: `src/system/SafetyNet.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/SallySmart.cs` | 5881 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/SaveStats.cs` | 8513 | مطابق: `src/system/SaveStats.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/SaveWatch.cs` | 7934 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/ScreenCheck.cs` | 7032 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/SiegeHelp.cs` | 4293 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/SkillRules.cs` | 4650 | مطابق: `src/SkillRules.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/Slots.cs` | 63943 | مطابق: `src/system/Slots.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/SpawnFix.cs` | 7076 | مطابق: `src/system/SpawnFix.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/Stragglers.cs` | 12812 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/SubModule.cs` | 2554 | مطابق: `src/SubModule.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/Succession.cs` | 6189 | اسم مشترك بمحتوى مختلف: `src/system/Succession.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/Tactics.cs` | 62940 | مطابق: `src/system/Tactics.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/ThumbWatch.cs` | 8768 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/TwinFeed.cs` | 67961 | مطابق: `src/system/TwinFeed.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/UiEscape.cs` | 7091 | اسم مشترك بمحتوى مختلف: `src/system/UiEscape.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/UiKeep.cs` | 2941 | اسم مشترك بمحتوى مختلف: `src/system/UiKeep.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/UiStart.cs` | 115756 | مطابق: `src/system/UiStart.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/VoiceCache.cs` | 5930 | صياغة C# محلّلة؛ لم يُترجم |
| `New folder/WorldBalance.cs` | 43356 | اسم مشترك بمحتوى مختلف: `src/system/WorldBalance.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/WorldFlow.cs` | 5576 | مطابق: `src/system/WorldFlow.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/WorldLimits.cs` | 21815 | مطابق: `src/system/WorldLimits.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/WorldRepair.cs` | 47776 | اسم مشترك بمحتوى مختلف: `src/system/WorldRepair.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `New folder/WorldTrim.cs` | 18984 | صياغة C# محلّلة؛ لم يُترجم |
| `README.md` | 5 | يتطلب تحديد الاستخدام |
| `src/Custom.cs` | 1782 | مطابق: `New folder/Custom.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/PriceRules.cs` | 2588 | مطابق: `New folder/PriceRules.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/RenownRules.cs` | 1588 | مطابق: `New folder/RenownRules.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/Rules.cs` | 8930 | مطابق: `New folder/Rules.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/SkillRules.cs` | 4650 | مطابق: `New folder/SkillRules.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/SubModule.cs` | 2554 | مطابق: `New folder/SubModule.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/AdminClient.cs` | 194438 | اسم مشترك بمحتوى مختلف: `New folder/AdminClient.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/AdminHost.cs` | 207235 | اسم مشترك بمحتوى مختلف: `New folder/AdminHost.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/Battle.cs` | 127409 | اسم مشترك بمحتوى مختلف: `New folder/Battle.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/BattleAi.cs` | 28498 | مطابق: `New folder/BattleAi.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/BattleMix.cs` | 11978 | مطابق: `New folder/BattleMix.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/BattleProbe.cs` | 15447 | مطابق: `New folder/BattleProbe.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/ClanReport.cs` | 9117 | مطابق: `New folder/ClanReport.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/CoopClean.cs` | 7773 | اسم مشترك بمحتوى مختلف: `New folder/CoopClean.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/CrashReport.cs` | 30207 | مطابق: `New folder/CrashReport.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/CrashRescue.cs` | 15657 | اسم مشترك بمحتوى مختلف: `New folder/CrashRescue.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/FairHits.cs` | 10201 | مطابق: `New folder/FairHits.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/GameRules.cs` | 35179 | اسم مشترك بمحتوى مختلف: `New folder/GameRules.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/Garrisons.cs` | 12119 | مطابق: `New folder/Garrisons.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/HeroAges.cs` | 21198 | مطابق: `New folder/HeroAges.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/HeroBirthSync.cs` | 11309 | مطابق: `New folder/HeroBirthSync.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/HeroCard.cs` | 25039 | مطابق: `New folder/HeroCard.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/HeroGuard.cs` | 20474 | مطابق: `New folder/HeroGuard.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/HideoutWatch.cs` | 5416 | مطابق: `New folder/HideoutWatch.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/JoinSync.cs` | 30153 | مطابق: `New folder/JoinSync.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/KingdomRules.cs` | 91005 | اسم مشترك بمحتوى مختلف: `New folder/KingdomRules.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/Life.cs` | 44756 | اسم مشترك بمحتوى مختلف: `New folder/Life.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/Looters.cs` | 16726 | اسم مشترك بمحتوى مختلف: `New folder/Looters.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/Maintenance.cs` | 29586 | اسم مشترك بمحتوى مختلف: `New folder/Maintenance.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/MissionGuard.cs` | 8527 | اسم مشترك بمحتوى مختلف: `New folder/MissionGuard.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/ModuleCheck.cs` | 5446 | مطابق: `New folder/ModuleCheck.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/NetInterest.cs` | 18694 | مطابق: `New folder/NetInterest.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/NetSlim.cs` | 42851 | مطابق: `New folder/NetSlim.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/OmCheck.cs` | 6756 | مطابق: `New folder/OmCheck.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/PartyHold.cs` | 17696 | اسم مشترك بمحتوى مختلف: `New folder/PartyHold.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/PlayerArchive.cs` | 9154 | اسم مشترك بمحتوى مختلف: `New folder/PlayerArchive.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/PlayerWatch.cs` | 19062 | اسم مشترك بمحتوى مختلف: `New folder/PlayerWatch.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/Quiet.cs` | 7372 | مطابق: `New folder/Quiet.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/Realm.cs` | 24291 | مطابق: `New folder/Realm.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/RealmClan.cs` | 11685 | اسم مشترك بمحتوى مختلف: `New folder/RealmClan.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/RealmCommands.cs` | 38285 | اسم مشترك بمحتوى مختلف: `New folder/RealmCommands.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/RealmCore.cs` | 26360 | اسم مشترك بمحتوى مختلف: `New folder/RealmCore.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/RealmHeirs.cs` | 8437 | مطابق: `New folder/RealmHeirs.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/RealmOrders.cs` | 31108 | اسم مشترك بمحتوى مختلف: `New folder/RealmOrders.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/RealmPolitics.cs` | 14831 | مطابق: `New folder/RealmPolitics.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/RealmSpend.cs` | 8247 | مطابق: `New folder/RealmSpend.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/RealmStore.cs` | 28974 | اسم مشترك بمحتوى مختلف: `New folder/RealmStore.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/RealmText.cs` | 39813 | اسم مشترك بمحتوى مختلف: `New folder/RealmText.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/RealmTrade.cs` | 7467 | مطابق: `New folder/RealmTrade.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/RealmUi.cs` | 61921 | اسم مشترك بمحتوى مختلف: `New folder/RealmUi.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/RealmWar.cs` | 27780 | اسم مشترك بمحتوى مختلف: `New folder/RealmWar.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/RulesGate.cs` | 1431 | مطابق: `New folder/RulesGate.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/SafetyNet.cs` | 15556 | اسم مشترك بمحتوى مختلف: `New folder/SafetyNet.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/SaveStats.cs` | 8513 | مطابق: `New folder/SaveStats.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/Slots.cs` | 63943 | مطابق: `New folder/Slots.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/SpawnFix.cs` | 7076 | مطابق: `New folder/SpawnFix.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/Succession.cs` | 6959 | اسم مشترك بمحتوى مختلف: `New folder/Succession.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/Tactics.cs` | 62940 | مطابق: `New folder/Tactics.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/TwinFeed.cs` | 67961 | مطابق: `New folder/TwinFeed.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/UiEscape.cs` | 7112 | اسم مشترك بمحتوى مختلف: `New folder/UiEscape.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/UiKeep.cs` | 3622 | اسم مشترك بمحتوى مختلف: `New folder/UiKeep.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/UiStart.cs` | 115756 | مطابق: `New folder/UiStart.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/WorldBalance.cs` | 37412 | اسم مشترك بمحتوى مختلف: `New folder/WorldBalance.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/WorldFlow.cs` | 5576 | مطابق: `New folder/WorldFlow.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/WorldLimits.cs` | 21815 | مطابق: `New folder/WorldLimits.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `src/system/WorldRepair.cs` | 51072 | اسم مشترك بمحتوى مختلف: `New folder/WorldRepair.cs`; صياغة C# محلّلة؛ لم يُترجم |
| `XML/ar_functions.xml` | 731 | XML سليم شكليًا |
| `XML/ArmiesPanel.xml` | 30642 | XML سليم شكليًا |
| `XML/ArmyManagementRightPanel.xml` | 3861 | XML سليم شكليًا |
| `XML/ArmyTuple.xml` | 7131 | XML سليم شكليًا |
| `XML/atmosphere.xml` | 4962 | XML سليم شكليًا |
| `XML/AttributeInspectPopup.xml` | 7342 | XML سليم شكليًا |
| `XML/AurChooserWait.xml` | 4167 | XML سليم شكليًا |
| `XML/AurChooserWaitLite.xml` | 4010 | XML سليم شكليًا |
| `XML/AurClanLordTuple.xml` | 1693 | XML سليم شكليًا |
| `XML/AurClanMembers.xml` | 20161 | XML سليم شكليًا |
| `XML/AurCover.xml` | 6090 | XML سليم شكليًا |
| `XML/AurelionAdmin.xml` | 231305 | XML سليم شكليًا |
| `XML/AurelionCulture.xml` | 10241 | XML سليم شكليًا |
| `XML/AurelionRealm.xml` | 67897 | XML سليم شكليًا |
| `XML/AurelionSlots.xml` | 6673 | XML سليم شكليًا |
| `XML/AurelionSpriteData.xml` | 206989 | XML سليم شكليًا |
| `XML/AurelionUi.xml` | 11366 | XML سليم شكليًا |
| `XML/AurelionV5.xml` | 35077 | XML سليم شكليًا |
| `XML/AurelionV6.xml` | 39368 | XML سليم شكليًا |
| `XML/AurEncounterBar.xml` | 13304 | XML سليم شكليًا |
| `XML/AurInvStrip.xml` | 2579 | XML سليم شكليًا |
| `XML/AurLoadingWindow.xml` | 10216 | XML سليم شكليًا |
| `XML/AurLoadingWindowLite.xml` | 10059 | XML سليم شكليًا |
| `XML/AurQuestCard.xml` | 1773 | XML سليم شكليًا |
| `XML/AurSlots.xml` | 45607 | XML سليم شكليًا |
| `XML/AurSlotsLite.xml` | 45460 | XML سليم شكليًا |
| `XML/AurTownCard.xml` | 7907 | XML سليم شكليًا |
| `XML/AurWelcome.xml` | 2515 | XML سليم شكليًا |
| `XML/BannerEditor.xml` | 54796 | XML سليم شكليًا |
| `XML/BarterScreen.xml` | 31677 | XML سليم شكليًا |
| `XML/CharacterCreationClanNamingStage.xml` | 26702 | XML سليم شكليًا |
| `XML/CharacterCreationCultureStage.xml` | 39639 | XML سليم شكليًا |
| `XML/CharacterCreationGainedProperties.xml` | 7236 | XML سليم شكليًا |
| `XML/CharacterCreationNarrativeStage.xml` | 28785 | XML سليم شكليًا |
| `XML/CharacterCreationOptionsStage.xml` | 38762 | XML سليم شكليًا |
| `XML/CharacterCreationReviewStage.xml` | 30626 | XML سليم شكليًا |
| `XML/CharacterDeveloper.xml` | 57169 | XML سليم شكليًا |
| `XML/ClanFiefs.xml` | 35578 | XML سليم شكليًا |
| `XML/ClanPartiesRightPanel.xml` | 43966 | XML سليم شكليًا |
| `XML/ClanPartyTuple.xml` | 3653 | XML سليم شكليًا |
| `XML/ClanScreen.xml` | 15868 | XML سليم شكليًا |
| `XML/ClanSettlementTuple.xml` | 5007 | XML سليم شكليًا |
| `XML/ClansPanel.xml` | 33471 | XML سليم شكليًا |
| `XML/ClanTuple.xml` | 6176 | XML سليم شكليًا |
| `XML/ConversationItem.xml` | 9629 | XML سليم شكليًا |
| `XML/coop_fixed_town_npcs.xml` | 30658 | XML سليم شكليًا |
| `XML/coop_minor_faction_lords.xml` | 3370 | XML سليم شكليًا |
| `XML/coop_minor_factions.xml` | 895 | XML سليم شكليًا |
| `XML/coop_wanderer_strings.xml` | 31903 | XML سليم شكليًا |
| `XML/coop_wanderers.xml` | 17587 | XML سليم شكليًا |
| `XML/CoopBugReportUIMovie.xml` | 6389 | XML سليم شكليًا |
| `XML/CoopButtons.xml` | 1303 | XML سليم شكليًا |
| `XML/CoopChatUIMovie.xml` | 12532 | XML سليم شكليًا |
| `XML/CoopConnectionUIMovie.xml` | 28312 | XML سليم شكليًا |
| `XML/CoopJoinCancelOverlay.xml` | 605 | XML سليم شكليًا |
| `XML/CoopLocationPlayerInteractionWaitingOverlay.xml` | 1890 | XML سليم شكليًا |
| `XML/CoopOptionsUIMovie.xml` | 56176 | XML سليم شكليًا |
| `XML/CoopPlayerList.xml` | 957 | XML سليم شكليًا |
| `XML/CoopPlayerListUIMovie.xml` | 10136 | XML سليم شكليًا |
| `XML/CoopPlayerPartyTradeOverlay.xml` | 849 | XML سليم شكليًا |
| `XML/CoopTournamentScreen.xml` | 35453 | XML سليم شكليًا |
| `XML/CoopVoiceSpeakers.xml` | 2266 | XML سليم شكليًا |
| `XML/Crafting.xml` | 52922 | XML سليم شكليًا |
| `XML/CraftingCategory.xml` | 18259 | XML سليم شكليًا |
| `XML/CraftingHeroPopup.xml` | 15930 | XML سليم شكليًا |
| `XML/CraftingHistoryPopup.xml` | 9480 | XML سليم شكليًا |
| `XML/CraftingOrderPopup.xml` | 18784 | XML سليم شكليًا |
| `XML/CraftingTemplateSelectionPopup.xml` | 7897 | XML سليم شكليًا |
| `XML/CreditsPopupUIMovie.xml` | 8277 | XML سليم شكليًا |
| `XML/CustomBattle_std_custom_battle_scenes_xml_ar.xml` | 14533 | XML سليم شكليًا |
| `XML/CustomBattle_std_custombattlecharacters_xml_ar.xml` | 439 | XML سليم شكليًا |
| `XML/CustomBattle_std_TaleWorlds_MountAndBlade_CustomBattle_ar.xml` | 908 | XML سليم شكليًا |
| `XML/DiplomacyPanel.xml` | 58645 | XML سليم شكليًا |
| `XML/DonatePopupUIMovie.xml` | 3768 | XML سليم شكليًا |
| `XML/EncounterOverlay.xml` | 26454 | XML سليم شكليًا |
| `XML/EncyclopediaBar.xml` | 11265 | XML سليم شكليًا |
| `XML/EncyclopediaHeroPage.xml` | 27052 | XML سليم شكليًا |
| `XML/EncyclopediaItemListItem.xml` | 1993 | XML سليم شكليًا |
| `XML/EncyclopediaSettlementPage.xml` | 18587 | XML سليم شكليًا |
| `XML/EscapeMenu.xml` | 6205 | XML سليم شكليًا |
| `XML/Extra_inline_strings_ar.xml` | 41104 | XML سليم شكليًا |
| `XML/FaceGen.xml` | 41179 | XML سليم شكليًا |
| `XML/FaceGenBody.xml` | 13329 | XML سليم شكليًا |
| `XML/FaceGenColorSelector.xml` | 1504 | XML سليم شكليًا |
| `XML/FaceGenEyes.xml` | 5356 | XML سليم شكليًا |
| `XML/FaceGenFace.xml` | 5291 | XML سليم شكليًا |
| `XML/FaceGenGrid.xml` | 3139 | XML سليم شكليًا |
| `XML/FaceGenHair.xml` | 1858 | XML سليم شكليًا |
| `XML/FaceGenMouth.xml` | 5301 | XML سليم شكليًا |
| `XML/FaceGenNose.xml` | 2877 | XML سليم شكليًا |
| `XML/FaceGenProperty.xml` | 3165 | XML سليم شكليًا |
| `XML/FaceGenTaint.xml` | 1207 | XML سليم شكليًا |
| `XML/FiefsPanel.xml` | 25631 | XML سليم شكليًا |
| `XML/FiefTuple.xml` | 7885 | XML سليم شكليًا |
| `XML/GameMenu.xml` | 14490 | XML سليم شكليًا |
| `XML2/GameMenuItem.xml` | 4442 | XML سليم شكليًا |
| `XML2/GameMenuPartyItem.xml` | 6514 | XML سليم شكليًا |
| `XML2/GameNotificationUI.xml` | 2783 | XML سليم شكليًا |
| `XML2/GatherArmyTuple.xml` | 6595 | XML سليم شكليًا |
| `XML2/global_strings.xml` | 16239 | XML سليم شكليًا |
| `XML2/HintTooltip.xml` | 1864 | XML سليم شكليًا |
| `XML2/Inventory.xml` | 64594 | XML سليم شكليًا |
| `XML2/InventoryItemTuple.xml` | 32807 | XML سليم شكليًا |
| `XML2/KingdomManagement.xml` | 17116 | XML سليم شكليًا |
| `XML2/NavalDLC_std_clans_xml_ar.xml` | 781 | XML سليم شكليًا |
| `XML2/NavalDLC_std_common_strings_xml_ar.xml` | 740 | XML سليم شكليًا |
| `XML2/NavalDLC_std_heroes_xml_ar.xml` | 4129 | XML سليم شكليًا |
| `XML2/NavalDLC_std_items_xml_ar.xml` | 7465 | XML سليم شكليًا |
| `XML2/NavalDLC_std_kingdoms_xml_ar.xml` | 1331 | XML سليم شكليًا |
| `XML2/NavalDLC_std_module_strings_xml_ar.xml` | 17477 | XML سليم شكليًا |
| `XML2/NavalDLC_std_naval_characters_xml_ar.xml` | 7473 | XML سليم شكليًا |
| `XML2/NavalDLC_std_naval_crafting_pieces_xml_ar.xml` | 11172 | XML سليم شكليًا |
| `XML2/NavalDLC_std_naval_dialog_strings_xml_ar.xml` | 45705 | XML سليم شكليًا |
| `XML2/NavalDLC_std_naval_lords_xml_ar.xml` | 2923 | XML سليم شكليًا |
| `XML2/NavalDLC_std_naval_weapons_xml_ar.xml` | 4709 | XML سليم شكليًا |
| `XML2/NavalDLC_std_NavalDLC_ar.xml` | 214332 | XML سليم شكليًا |
| `XML2/NavalDLC_std_NavalDLC_CustomBattle_ar.xml` | 1584 | XML سليم شكليًا |
| `XML2/NavalDLC_std_NavalDLC_GauntletUI_ar.xml` | 2878 | XML سليم شكليًا |
| `XML2/NavalDLC_std_NavalDLC_SandBoxCore_SPCultures_xslt_ar.xml` | 6025 | XML سليم شكليًا |
| `XML2/NavalDLC_std_NavalDLC_View_ar.xml` | 1037 | XML سليم شكليًا |
| `XML2/NavalDLC_std_NavalDLC_ViewModelCollection_ar.xml` | 7337 | XML سليم شكليًا |
| `XML2/NavalDLC_std_settlements_xml_ar.xml` | 143061 | XML سليم شكليًا |
| `XML2/NavalDLC_std_ship_hulls_xml_ar.xml` | 20307 | XML سليم شكليًا |
| `XML2/NavalDLC_std_ship_upgrade_pieces_xml_ar.xml` | 13395 | XML سليم شكليًا |
| `XML2/NewCraftedWeaponPopup.xml` | 17088 | XML سليم شكليًا |
| `XML2/PartyScreen.xml` | 61743 | XML سليم شكليًا |
| `XML2/PartyTroopTuple.xml` | 37628 | XML سليم شكليًا |
| `XML2/PartyTroopTupleLeft.xml` | 19318 | XML سليم شكليًا |
| `XML2/PlayerNameplates.xml` | 2482 | XML سليم شكليًا |
| `XML2/PropertyBasedTooltip.xml` | 5321 | XML سليم شكليًا |
| `XML2/QuestsScreen.xml` | 37820 | XML سليم شكليًا |
| `XML2/RecruitmentPopup.xml` | 19781 | XML سليم شكليًا |
| `XML2/RecruitTroopPanel.xml` | 3683 | XML سليم شكليًا |
| `XML2/RecruitTroopPanelCart.xml` | 2462 | XML سليم شكليًا |
| `XML2/RecruitVolunteerTuple.xml` | 4058 | XML سليم شكليًا |
| `XML2/ReservePopup.xml` | 4344 | XML سليم شكليًا |
| `XML2/RundownTooltip.xml` | 6505 | XML سليم شكليًا |
| `XML2/SandBox_std_action_strings_xml_ar.xml` | 5759 | XML سليم شكليًا |
| `XML2/SandBox_std_bandits_xml_ar.xml` | 1536 | XML سليم شكليًا |
| `XML2/SandBox_std_caravans_xml_ar.xml` | 842 | XML سليم شكليًا |
| `XML2/SandBox_std_comment_on_action_strings_xml_ar.xml` | 24423 | XML سليم شكليًا |
| `XML2/SandBox_std_comment_strings_xml_ar.xml` | 46534 | XML سليم شكليًا |
| `XML2/SandBox_std_common_strings_xml_ar.xml` | 4624 | XML سليم شكليًا |
| `XML2/SandBox_std_companion_strings_xml_ar.xml` | 47461 | XML سليم شكليًا |
| `XML2/SandBox_std_concept_strings_xml_ar.xml` | 45687 | XML سليم شكليًا |
| `XML2/SandBox_std_heroes_xml_ar.xml` | 14311 | XML سليم شكليًا |
| `XML2/SandBox_std_location_complex_templates_xml_ar.xml` | 679 | XML سليم شكليًا |
| `XML2/SandBox_std_lords_xml_ar.xml` | 15266 | XML سليم شكليًا |
| `XML2/SandBox_std_module_strings_xml_ar.xml` | 12389 | XML سليم شكليًا |
| `XML2/SandBox_std_SandBox_ar.xml` | 170020 | XML سليم شكليًا |
| `XML2/SandBox_std_SandBox_GauntletUI_ar.xml` | 537 | XML سليم شكليًا |
| `XML2/SandBox_std_SandBox_View_ar.xml` | 1306 | XML سليم شكليًا |
| `XML2/SandBox_std_SandBox_ViewModelCollection_ar.xml` | 5236 | XML سليم شكليًا |
| `XML2/SandBox_std_settlements_xml_ar.xml` | 112484 | XML سليم شكليًا |
| `XML2/SandBox_std_spclans_xml_ar.xml` | 16035 | XML سليم شكليًا |
| `XML2/SandBox_std_spkingdoms_xml_ar.xml` | 8944 | XML سليم شكليًا |
| `XML2/SandBox_std_spprojects_xml_ar.xml` | 902 | XML سليم شكليًا |
| `XML2/SandBox_std_spspecialcharacters_xml_ar.xml` | 5882 | XML سليم شكليًا |
| `XML2/SandBox_std_spworkshops_xml_ar.xml` | 3909 | XML سليم شكليًا |
| `XML2/SandBox_std_TaleWorlds_CampaignSystem_ar.xml` | 866851 | XML سليم شكليًا |
| `XML2/SandBox_std_TaleWorlds_CampaignSystem_ViewModelCollection_ar.xml` | 35083 | XML سليم شكليًا |
| `XML2/SandBox_std_trait_strings_xml_ar.xml` | 6217 | XML سليم شكليًا |
| `XML2/SandBox_std_voice_strings_xml_ar.xml` | 17981 | XML سليم شكليًا |
| `XML2/SandBox_std_wanderer_strings_xml_ar.xml` | 148887 | XML سليم شكليًا |
| `XML2/SandBox_std_world_lore_strings_xml_ar.xml` | 17658 | XML سليم شكليًا |
| `XML2/SandBoxCore_std_spcultures_xml_ar.xml` | 46747 | XML سليم شكليًا |
| `XML2/SandBoxCore_std_spitems_xml_ar.xml` | 53641 | XML سليم شكليًا |
| `XML2/SandBoxCore_std_spnpccharacters_xml_ar.xml` | 15964 | XML سليم شكليًا |
| `XML2/SandBoxCore_std_spnpccharactertemplates_xml_ar.xml` | 670 | XML سليم شكليًا |
| `XML2/SettlementOverlay.xml` | 35076 | XML سليم شكليًا |
| `XML2/ShyizerArabicLanguages.xml` | 485 | XML سليم شكليًا |
| `XML2/SingleQueryPopup.xml` | 11240 | XML سليم شكليًا |
| `XML2/SPConversation.xml` | 16816 | XML سليم شكليًا |
| `XML2/Standard.BottomBigCloseButton.xml` | 1456 | XML سليم شكليًا |
| `XML2/Standard.DialogCloseButtons.xml` | 3498 | XML سليم شكليًا |
| `XML2/Standard.PopupBackButton.xml` | 2029 | XML سليم شكليًا |
| `XML2/Standard.PopupCloseButton.xml` | 2031 | XML سليم شكليًا |
| `XML2/Standard.TripleDialogCloseButtons.xml` | 5822 | XML سليم شكليًا |
| `XML2/Standard.TriplePopupCloseButtons.xml` | 4942 | XML سليم شكليًا |
| `XML2/StoryMode_std_module_strings_xml_ar.xml` | 33479 | XML سليم شكليًا |
| `XML2/StoryMode_std_story_mode_characters_xml_ar.xml` | 3053 | XML سليم شكليًا |
| `XML2/StoryMode_std_story_mode_items_xml_ar.xml` | 570 | XML سليم شكليًا |
| `XML2/StoryMode_std_StoryMode_ar.xml` | 113611 | XML سليم شكليًا |
| `XML2/StoryMode_std_StoryMode_GauntletUI_ar.xml` | 442 | XML سليم شكليًا |
| `XML2/StoryMode_std_StoryMode_View_ar.xml` | 622 | XML سليم شكليًا |
| `XML2/SubModule.xml` | 3010 | XML سليم شكليًا |
| `XML2/task-before-system.xml` | 1483 | تعذر تحليل XML |
| `XML2/TextQueryPopup.xml` | 6398 | XML سليم شكليًا |
| `XML2/Tournament.xml` | 34223 | XML سليم شكليًا |
| `XML2/tournament_spectator_throwables.xml` | 1045 | XML سليم شكليًا |
| `XML2/TownManagement.xml` | 40846 | XML سليم شكليًا |
| `XML2/TruceTuple.xml` | 4686 | XML سليم شكليًا |
| `XML2/Update157_strings_ar.xml` | 49313 | XML سليم شكليًا |
| `XML2/Version.xml` | 55 | XML سليم شكليًا |
| `XML2/WarTuple.xml` | 3005 | XML سليم شكليًا |
| `XML3/language_data.xml` | 7630 | XML سليم شكليًا |
| `XML3/LoadingWindow.xml` | 4738 | XML سليم شكليًا |
| `XML3/MapBar.xml` | 19540 | XML سليم شكليًا |
| `XML3/MapNotificationItem.xml` | 4771 | XML سليم شكليًا |
| `XML3/MissionMapTime.xml` | 1167 | XML سليم شكليًا |
| `XML3/Multiplayer_std_common_strings_xml_ar.xml` | 720 | XML سليم شكليًا |
| `XML3/Multiplayer_std_TaleWorlds_Diamond_AccessProvider_GDK_ar.xml` | 362 | XML سليم شكليًا |
| `XML3/Multiplayer_std_TaleWorlds_Diamond_AccessProvider_GOG_ar.xml` | 316 | XML سليم شكليًا |
| `XML3/Multiplayer_std_TaleWorlds_Diamond_AccessProvider_PS_ar.xml` | 911 | XML سليم شكليًا |
| `XML3/Multiplayer_std_TaleWorlds_Diamond_AccessProvider_Steam_ar.xml` | 374 | XML سليم شكليًا |
| `XML3/Multiplayer_std_TaleWorlds_MountAndBlade_DedicatedCustomServer_ClientHelper_ar.xml` | 2306 | XML سليم شكليًا |
| `XML3/Multiplayer_std_TaleWorlds_MountAndBlade_Diamond_ar.xml` | 13274 | XML سليم شكليًا |
| `XML3/Multiplayer_std_TaleWorlds_MountAndBlade_Diamond_Server_ar.xml` | 340 | XML سليم شكليًا |
| `XML3/Multiplayer_std_TaleWorlds_MountAndBlade_Multiplayer_ar.xml` | 6276 | XML سليم شكليًا |
| `XML3/Multiplayer_std_TaleWorlds_MountAndBlade_Multiplayer_GauntletUI_ar.xml` | 2699 | XML سليم شكليًا |
| `XML3/Multiplayer_std_TaleWorlds_MountAndBlade_Multiplayer_GDK_ar.xml` | 1101 | XML سليم شكليًا |
| `XML3/Multiplayer_std_TaleWorlds_MountAndBlade_Multiplayer_ViewModelCollection_ar.xml` | 24682 | XML سليم شكليًا |
| `XML3/MultiSelectionQueryPopup.xml` | 10970 | XML سليم شكليًا |
| `XML3/Native_std_common_strings_xml_ar.xml` | 150966 | XML سليم شكليًا |
| `XML3/Native_std_crafting_pieces_xml_ar.xml` | 55449 | XML سليم شكليًا |
| `XML3/Native_std_global_strings_xml_ar.xml` | 55269 | XML سليم شكليًا |
| `XML3/Native_std_item_modifiers_xml_ar.xml` | 1691 | XML سليم شكليًا |
| `XML3/Native_std_module_strings_xml_ar.xml` | 166389 | XML سليم شكليًا |
| `XML3/Native_std_mpbadges_xml_ar.xml` | 22713 | XML سليم شكليًا |
| `XML3/Native_std_mpcharacters_xml_ar.xml` | 1827 | XML سليم شكليًا |
| `XML3/Native_std_mpclassdivisions_xml_ar.xml` | 46537 | XML سليم شكليًا |
| `XML3/Native_std_mpitems_xml_ar.xml` | 24905 | XML سليم شكليًا |
| `XML3/Native_std_multiplayer_strings_xml_ar.xml` | 21412 | XML سليم شكليًا |
| `XML3/Native_std_native_strings_xml_ar.xml` | 31101 | XML سليم شكليًا |
| `XML3/Native_std_photo_mode_strings_xml_ar.xml` | 2452 | XML سليم شكليًا |
| `XML3/Native_std_siegeengines_xml_ar.xml` | 2861 | XML سليم شكليًا |
| `XML3/Native_std_TaleWorlds_Core_ar.xml` | 7013 | XML سليم شكليًا |
| `XML3/Native_std_TaleWorlds_MountAndBlade_ar.xml` | 3206 | XML سليم شكليًا |
| `XML3/Native_std_TaleWorlds_MountAndBlade_GauntletUI_ar.xml` | 1513 | XML سليم شكليًا |
| `XML3/Native_std_TaleWorlds_MountAndBlade_View_ar.xml` | 815 | XML سليم شكليًا |
| `XML3/Native_std_TaleWorlds_MountAndBlade_ViewModelCollection_ar.xml` | 8581 | XML سليم شكليًا |
| `XML3/Native_std_TaleWorlds_PlatformService_Epic_ar.xml` | 482 | XML سليم شكليًا |
| `XML3/Native_std_TaleWorlds_PlatformService_GDK_ar.xml` | 580 | XML سليم شكليًا |
| `XML3/Native_std_TaleWorlds_PlatformService_PS_ar.xml` | 811 | XML سليم شكليًا |
| `XmlSchemas/BannerIcons.xsd` | 4296 | XML سليم شكليًا |
| `XmlSchemas/BasicCultures.xsd` | 3075 | XML سليم شكليًا |
| `XmlSchemas/BodyProperties.xsd` | 4782 | XML سليم شكليًا |
| `XmlSchemas/Concepts.xsd` | 985 | XML سليم شكليًا |
| `XmlSchemas/CoreParameters.xsd` | 1387 | XML سليم شكليًا |
| `XmlSchemas/CraftingPieces.xsd` | 7942 | XML سليم شكليًا |
| `XmlSchemas/CraftingTemplates.xsd` | 6016 | XML سليم شكليًا |
| `XmlSchemas/CustomBattleScenes.xsd` | 1639 | XML سليم شكليًا |
| `XmlSchemas/EquipmentRosters.xsd` | 2769 | XML سليم شكليًا |
| `XmlSchemas/Factions.xsd` | 6333 | XML سليم شكليًا |
| `XmlSchemas/GameText.xsd` | 1645 | XML سليم شكليًا |
| `XmlSchemas/Heroes.xsd` | 1387 | XML سليم شكليًا |
| `XmlSchemas/ItemModifierGroups.xsd` | 945 | XML سليم شكليًا |
| `XmlSchemas/ItemModifiers.xsd` | 2057 | XML سليم شكليًا |
| `XmlSchemas/Items.xsd` | 35001 | XML سليم شكليًا |
| `XmlSchemas/Kingdoms.xsd` | 6475 | XML سليم شكليًا |
| `XmlSchemas/LocationComplexTemplates.xsd` | 3408 | XML سليم شكليًا |
| `XmlSchemas/MissionShips.xsd` | 12923 | XML سليم شكليًا |
| `XmlSchemas/Monsters.xsd` | 16155 | XML سليم شكليًا |
| `XmlSchemas/MPCharacters.xsd` | 13088 | XML سليم شكليًا |
| `XmlSchemas/MPClassDivisions.xsd` | 12994 | XML سليم شكليًا |
| `XmlSchemas/MusicInstruments.xsd` | 1996 | XML سليم شكليًا |
| `XmlSchemas/MusicTracks.xsd` | 1827 | XML سليم شكليًا |
| `XmlSchemas/NPCCharacters.xsd` | 24272 | XML سليم شكليًا |
| `XmlSchemas/partyTemplates.xsd` | 3188 | XML سليم شكليًا |
| `XmlSchemas/Settlements.xsd` | 11030 | XML سليم شكليًا |
| `XmlSchemas/ShipHulls.xsd` | 4665 | XML سليم شكليًا |
| `XmlSchemas/ShipPhysicsReferences.xsd` | 5034 | XML سليم شكليًا |
| `XmlSchemas/ShipSlots.xsd` | 2116 | XML سليم شكليًا |
| `XmlSchemas/ShipUpgradePieces.xsd` | 5028 | XML سليم شكليًا |
| `XmlSchemas/SiegeEngines.xsd` | 2157 | XML سليم شكليًا |
| `XmlSchemas/SkeletonScales.xsd` | 2064 | XML سليم شكليًا |
| `XmlSchemas/SkillSets.xsd` | 1479 | XML سليم شكليًا |
| `XmlSchemas/soln_action_sets.xsd` | 1550 | XML سليم شكليًا |
| `XmlSchemas/soln_action_types.xsd` | 930 | XML سليم شكليًا |
| `XmlSchemas/soln_animations.xsd` | 1922 | XML سليم شكليًا |
| `XmlSchemas/soln_bone_body_types.xsd` | 1109 | XML سليم شكليًا |
| `XmlSchemas/soln_full_movement_sets.xsd` | 1452 | XML سليم شكليًا |
| `XmlSchemas/soln_item_holsters.xsd` | 2244 | XML سليم شكليًا |
| `XmlSchemas/soln_item_usage_sets.xsd` | 10950 | XML سليم شكليًا |
| `XmlSchemas/soln_monster_usage_sets.xsd` | 11722 | XML سليم شكليًا |
| `XmlSchemas/soln_movement_sets.xsd` | 2135 | XML سليم شكليًا |
| `XmlSchemas/soln_skins.xsd` | 28223 | XML سليم شكليًا |
| `XmlSchemas/soln_sound_event_data.xsd` | 1335 | XML سليم شكليًا |
| `XmlSchemas/soln_sound_parameter_data.xsd` | 786 | XML سليم شكليًا |
| `XmlSchemas/soln_voice_definitions.xsd` | 2628 | XML سليم شكليًا |
| `XmlSchemas/soln_worldmap_color_grades.xsd` | 1944 | XML سليم شكليًا |
| `XmlSchemas/SPCultures.xsd` | 24550 | XML سليم شكليًا |
| `XmlSchemas/spprojects.xsd` | 1402 | XML سليم شكليًا |
| `XmlSchemas/WeaponDescriptions.xsd` | 3020 | XML سليم شكليًا |
| `XmlSchemas/WorkshopTypes.xsd` | 4650 | XML سليم شكليًا |
