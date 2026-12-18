// =====================================================================================================================
//  system/RealmText.cs  v1 (13/12/2026) — every text of the kingdoms system in Arabic AND English.
//  The server never sends a finished sentence: it sends a key + values ("cap.ok", ["Pravend"]). Each player's game shows
//  it in its own language (Arabic game -> Arabic, any other language -> English). The chronicle, notifications, command
//  results and menus all use this table. A key missing in a language falls back to the other one, then to the key itself.
// =====================================================================================================================
using System;
using System.Collections.Generic;

namespace Aurelion.Core
{
    public static class RealmText
    {
        public const string Version = "1";
        // key -> { Arabic, English }; {0} {1} ... = values
        static readonly Dictionary<string, string[]> T = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            // ---- command results
            { "cmd.ok",            new[] { "تم.", "Done." } },
            { "cmd.queued",        new[] { "الأمر وصل وبيتنفذ.", "Order received, being carried out." } },
            { "cmd.unknown",       new[] { "أمر مش معروف: {0}", "Unknown order: {0}" } },
            { "cmd.off",           new[] { "الأمر ده مقفول من إدارة السيرفر.", "This order is turned off by the server." } },
            { "cmd.norole",        new[] { "الأمر ده من حق {0} بس.", "Only the {0} can give this order." } },
            { "cmd.nohero",        new[] { "شخصيتك مش موجودة دلوقتي.", "Your hero was not found." } },
            { "cmd.nokingdom",     new[] { "إنت مش في مملكة.", "You are not in a kingdom." } },
            { "cmd.cooldown",      new[] { "لازم تستنى {0} يوم لعب كمان.", "Wait {0} more game day(s)." } },
            { "cmd.gold",          new[] { "محتاج {0} دينار، ومعاك {1}.", "You need {0} denars, you have {1}." } },
            { "cmd.badarg",        new[] { "قيمة غلط: {0}", "Wrong value: {0}" } },
            { "cmd.busy",          new[] { "أوامر كتير ورا بعض، استنى ثواني.", "Too many orders, wait a few seconds." } },
            { "cmd.error",         new[] { "حصل خطأ والأمر ما اتنفذش.", "Something went wrong; the order was not carried out." } },
            // ---- roles
            { "role.king",         new[] { "الملك", "king" } },
            { "role.clanLeader",   new[] { "قائد العشيرة", "clan leader" } },
            { "role.marshal",      new[] { "قائد الجيوش", "marshal" } },
            { "role.treasurer",    new[] { "وزير الخزانة", "treasurer" } },
            { "role.steward",      new[] { "وزير التجارة والإمداد", "steward" } },
            { "role.spymaster",    new[] { "رئيس الاستخبارات", "spymaster" } },
            { "role.diplomat",     new[] { "السفير", "diplomat" } },
            { "role.judge",        new[] { "قاضي المملكة", "judge" } },
            { "role.owner",        new[] { "إدارة السيرفر", "server owner" } },
            // ---- capital
            { "cap.ok",            new[] { "العاصمة بقت {0}.", "The capital is now {0}." } },
            { "cap.notown",        new[] { "{0} مش مدينة من مدن مملكتك.", "{0} is not a town of your kingdom." } },
            { "cap.same",          new[] { "{0} هي العاصمة أصلاً.", "{0} is already the capital." } },
            { "cap.siege",         new[] { "{0} محاصرة دلوقتي.", "{0} is under siege." } },
            { "cap.choose",        new[] { "مملكتك عاصمتها مؤقتة ({0}). اختار عاصمتك من قايمة أوريليون في شاشة المملكة.", "Your kingdom's capital is temporary ({0}). Choose your capital in the Aurelion menu of the kingdom screen." } },
            { "cap.lost",          new[] { "{0} خسرت عاصمتها {1}!", "{0} lost its capital {1}!" } },
            { "cap.aiChose",       new[] { "ملك {0} اختار {1} عاصمة: {2}", "The ruler of {0} chose {1} as capital: {2}" } },
            { "why.home",          new[] { "مدينة العشيرة الحاكمة", "the ruling clan's home town" } },
            { "why.rich",          new[] { "أغنى مدينة", "the most prosperous town" } },
            { "why.central",       new[] { "غنية وفي نص أراضي المملكة", "rich and in the middle of the realm" } },
            // ---- laws / offices
            { "tax.ok",            new[] { "ضريبة المملكة بقت {0}%.", "The realm tax is now {0}%." } },
            { "granary.ok",        new[] { "نصيب مخزن المملكة من إنتاج القرى بقى {0}%.", "The kingdom granary now takes {0}% of village produce." } },
            { "cap.oldsiege",      new[] { "العاصمة {0} محاصرة، ماينفعش تتنقل دلوقتي.", "The capital {0} is under siege; it cannot be moved now." } },
            // ---- treasury, granary, convoys
            { "conv.name",         new[] { "قافلة المملكة", "Kingdom convoy" } },
            { "conv.nocap",        new[] { "مملكتك مالهاش عاصمة لسه.", "Your kingdom has no capital yet." } },
            { "conv.capsiege",     new[] { "العاصمة {0} محاصرة، مفيش قوافل تطلع منها.", "The capital {0} is under siege; no convoy can leave it." } },
            { "conv.tocap",        new[] { "القافلة بتطلع من العاصمة، اختار مدينة أو قلعة تانية.", "Convoys leave from the capital; choose another town or castle." } },
            { "conv.many",         new[] { "عندك {0} قوافل في الطريق، ده الأقصى.", "You already have {0} convoys on the road (the most allowed)." } },
            { "conv.nofood",       new[] { "مخزن المملكة فيه {1} أكل بس، وإنت طالب {0}.", "The kingdom granary holds only {1} food; you asked for {0}." } },
            { "conv.nogold",       new[] { "القافلة محتاجة {0} دينار، والخزنة فيها {1}.", "The convoy needs {0} denars; the treasury holds {1}." } },
            { "conv.nogoods",      new[] { "سوق {2} فيه {1} بس من {0}.", "The market of {2} has only {1} {0}." } },
            { "conv.empty",        new[] { "القافلة فاضية: حط أكل أو فلوس أو بضاعة.", "The convoy is empty: add food, gold or goods." } },
            { "conv.escort",       new[] { "الحماية لازم تكون بين {0} و{1} عسكري.", "The escort must be between {0} and {1} soldiers." } },
            { "conv.noescort",     new[] { "حامية {2} تقدر تطلّع {1} عسكري بس (طالب {0}).", "The garrison of {2} can spare only {1} soldiers (you asked for {0})." } },
            { "conv.sent",         new[] { "قافلة المملكة طلعت لـ {0}: {1} أكل، {2} دينار، وحماية {3} عسكري.", "A kingdom convoy left for {0}: {1} food, {2} denars, {3} soldiers of escort." } },
            { "conv.arrived",      new[] { "قافلة المملكة وصلت {0}: {1} أكل، {2} دينار، و{3} عسكري انضموا للحامية.", "The kingdom convoy reached {0}: {1} food, {2} denars, {3} soldiers joined the garrison." } },
            { "conv.home",         new[] { "قافلة المملكة رجعت العاصمة {0} ورجّعت كل اللي معاها.", "The kingdom convoy came back to the capital {0} and returned everything." } },
            { "conv.back",         new[] { "{0} وقعت أو اتحاصرت، فالقافلة راجعة للعاصمة.", "{0} fell or is under siege; the convoy is turning back to the capital." } },
            { "conv.lost",         new[] { "قافلة المملكة لـ {0} اتدمرت! ضاع {1} أكل و{2} دينار.", "The kingdom convoy to {0} was destroyed! {1} food and {2} denars were lost." } },
            { "clan.noleader",      new[] { "قائد العشيرة مش في جيش على الخريطة دلوقتي.", "The clan leader is not leading a party on the map right now." } },
            { "clan.busy",          new[] { "القائد في معركة دلوقتي، استنى لما تخلص.", "The leader is in a battle; wait until it ends." } },
            { "clan.nopick",        new[] { "اختار حزب واحد على الأقل من أحزاب العشيرة.", "Pick at least one of the clan's parties." } },
            { "clan.gathered",      new[] { "جيش العشيرة اتعمل: {0} أحزاب في جيش واحد، {1} مقاتل. انت القائد، وهيدخلوا معاك كل معركة.", "The clan army is formed: {0} parties in one army, {1} men. You lead it and they fight every battle with you." } },
            { "clan.gathered2",     new[] { "جيش العشيرة اتعمل: {0} أحزاب في جيش واحد، {1} مقاتل. {2} حزب مشغول دلوقتي (في معركة أو حصار أو جيش تاني) ومدخلش.", "The clan army is formed: {0} parties, {1} men. {2} party/parties are busy right now (battle, siege or another army) and did not join." } },
            { "clan.allbusy",       new[] { "كل الأحزاب اللي اخترتها مشغولة دلوقتي (في معركة أو حصار أو جيش تاني).", "All the parties you picked are busy right now (battle, siege or another army)." } },
            { "clan.inarmy",        new[] { "انت دلوقتي جوه جيش {0}، اطلع منه الأول عشان تعمل جيش عشيرتك.", "You are in the army of {0}; leave it first to form your clan army." } },
            { "clan.nothing",       new[] { "مفيش جيش عشيرة متجمع.", "No clan army is gathered." } },
            { "clan.released",      new[] { "جيش العشيرة اتفك، والأحزاب رجعت لقراراتها.", "The clan army is released; the parties are back on their own decisions." } },
            { "clan.notown",        new[] { "لازم تكون جوه مدينة عشان تطلع قافلة.", "You must be inside a town to form a caravan." } },
            { "clan.carmax",        new[] { "عشيرتك وصلت لأقصى عدد قوافل ({0}). ارفع مستوى العشيرة عشان تزود.", "Your clan has reached its caravan limit ({0}). Raise the clan tier for more." } },
            { "clan.caravan",       new[] { "قافلة جديدة طلعت من {0} بتكلفة {1} دينار.", "A new caravan left {0} for {1} denars." } },
            { "clan.ghost",         new[] { "السيرفر كان لسه شايفك في معركة خلصت عندك، فطلّعك منها. اطلب الجيش تاني بعد ثواني.", "The server still had you in a battle that is over on your game; it took you out. Ask for the army again in a few seconds." } },
            { "clan.kfull",         new[] { "مملكة {0} مليانة ({1} من {2} عشيرة)، مش بتاخد مرتزقة دلوقتي.", "{0} is full ({1} of {2} clans) and takes no mercenaries now." } },
            { "clan.lowtier",       new[] { "مستوى عشيرتك لازم يكون {0} على الأقل عشان تشتغل مرتزقة.", "Your clan must be at least tier {0} to serve as mercenaries." } },
            { "clan.hasfief",       new[] { "عشيرة عندها أملاك ما تنفعش تشتغل مرتزقة.", "A clan that owns a settlement cannot serve as mercenaries." } },
            { "clan.nostick",       new[] { "العقد مع {0} ما اتطبقش في اللعبة. جرّب تاني بعد شوية أو كلم الإدارة.", "The contract with {0} did not apply in the game. Try again later or tell the staff." } },
            { "clan.inkingdom",     new[] { "عشيرتك تبع مملكة، العقود للعشاير اللي من غير مملكة بس.", "Your clan is in a kingdom; contracts are only for clans without one." } },
            { "clan.nooffer",       new[] { "{0} مش بتعرض عقد دلوقتي.", "{0} is not offering a contract now." } },
            { "clan.contract",      new[] { "عشيرتك بقت مرتزقة عند {0} بأجر {1} على كل نفوذ.", "Your clan now serves {0} as mercenaries for {1} per influence." } },
            { "ui.tab",             new[] { "أوريليون", "Aurelion" } },
            { "ui.realm",           new[] { "نظام المملكة", "Kingdom" } },
            { "ui.overview",        new[] { "نظرة عامة", "Overview" } },
            { "ui.capital",         new[] { "العاصمة", "Capital" } },
            { "ui.treasury",        new[] { "الخزانة والقوانين", "Treasury & laws" } },
            { "ui.convoys",         new[] { "القوافل", "Convoys" } },
            { "ui.fiefs",           new[] { "الإقطاعيات", "Fiefs" } },
            { "ui.roads",           new[] { "الطرق", "Roads" } },
            { "ui.offices",         new[] { "المناصب", "Offices" } },
            { "ui.clan",            new[] { "العشيرة", "Clan" } },
            { "ui.army",            new[] { "جيش العشيرة", "Clan army" } },
            { "ui.caravans",        new[] { "القوافل التجارية", "Caravans" } },
            { "ui.contracts",       new[] { "العقود", "Contracts" } },
            { "ui.treasuryV",       new[] { "خزانة المملكة", "Kingdom treasury" } },
            { "ui.granaryV",        new[] { "مخزن الغلال", "Kingdom granary" } },
            { "ui.taxV",            new[] { "ضريبة المملكة", "Kingdom tax" } },
            { "ui.granaryLaw",      new[] { "نصيب المخزن", "Granary share" } },
            { "ui.apply",           new[] { "تطبيق", "Apply" } },
            { "ui.send",            new[] { "ابعت القافلة", "Send convoy" } },
            { "ui.to",              new[] { "إلى", "To" } },
            { "ui.food",            new[] { "أكل", "Food" } },
            { "ui.gold",            new[] { "دهب", "Gold" } },
            { "ui.escort",          new[] { "الحراسة", "Escort" } },
            { "ui.goods",           new[] { "بضايع", "Goods" } },
            { "ui.setCapital",      new[] { "اعملها عاصمة", "Make capital" } },
            { "ui.appoint",         new[] { "عيّن", "Appoint" } },
            { "ui.dismiss",         new[] { "شيل", "Dismiss" } },
            { "ui.empty",           new[] { "فاضي", "Vacant" } },
            { "ui.gather",          new[] { "جمّع الجيش", "Gather army" } },
            { "ui.release",         new[] { "فك الجيش", "Release army" } },
            { "ui.newCaravan",      new[] { "قافلة جديدة", "New caravan" } },
            { "ui.accept",          new[] { "اقبل العقد", "Accept contract" } },
            { "ui.none",            new[] { "مفيش حاجة هنا دلوقتي.", "Nothing here right now." } },
            { "ui.nokingdom",       new[] { "عشيرتك مش تبع مملكة. نظام المملكة بيظهر لما تنضم لمملكة.", "Your clan is not in a kingdom. The kingdom system opens once you join one." } },
            { "ui.waiting",         new[] { "بنجيب بيانات المملكة من السيرفر…", "Loading the kingdom from the server…" } },
            { "ui.siege",           new[] { "تحت الحصار", "Under siege" } },
            { "ui.garrison",        new[] { "الحامية", "Garrison" } },
            { "ui.days",            new[] { "يوم أكل", "days of food" } },
            { "ui.men",             new[] { "مقاتل", "men" } },
            { "ui.tier",            new[] { "مستوى", "Tier" } },
            { "ui.yourRoles",       new[] { "أدوارك", "Your roles" } },
            { "ui.noOrder",         new[] { "الأمر ده مش من صلاحياتك.", "This order is not yours to give." } },
            { "ui.convoysLive",     new[] { "القوافل الماشية", "Convoys on the road" } },
            { "ui.supply",          new[] { "خطوط الإمداد", "Supply lines" } },
            { "ui.trade",           new[] { "طرق التجارة", "Trade routes" } },
            { "ui.hungry",          new[] { "مدن محتاجة أكل", "Towns short of food" } },
            { "ui.sendFood",        new[] { "ابعت أكل", "Send food" } },
            { "ui.inTown",          new[] { "إنت في", "You are in" } },
            { "ui.cost",            new[] { "التكلفة", "Cost" } },
            { "ui.mercFor",         new[] { "مرتزقة عند", "Mercenary of" } },
            { "ui.wars",            new[] { "حروب", "wars" } },
            { "ui.pay",             new[] { "الأجر", "Pay" } },
            { "ui.following",       new[] { "ماشي ورا القائد", "Following" } },
            { "ui.prev",            new[] { "السابق", "Prev" } },
            { "ui.next",            new[] { "التالي", "Next" } },
            { "spend.nogold",       new[] { "الخزانة فيها {1} بس، والمطلوب {0}.", "The treasury has only {1}; {0} is needed." } },
            { "spend.grant",        new[] { "اتصرفت منحة {0} دينار لعشيرة {1} من خزانة المملكة.", "A grant of {0} denars went to clan {1} from the treasury." } },
            { "spend.paid",         new[] { "الخزانة دفعت رواتب الحاميات أسبوع كامل: {0} دينار على {1} إقطاعية.", "The treasury paid a week of garrison wages: {0} denars for {1} fiefs." } },
            { "spend.hired",        new[] { "عشيرة {0} انضمت مرتزقة للمملكة بعقد {1} دينار من الخزانة.", "Clan {0} joined the kingdom as mercenaries for {1} denars from the treasury." } },
            { "ui.spend",           new[] { "الصرف", "Spending" } },
            { "ui.grant",           new[] { "منحة لعشيرة", "Grant to a clan" } },
            { "ui.clanT",           new[] { "العشيرة", "Clan" } },
            { "ui.amount",          new[] { "المبلغ", "Amount" } },
            { "ui.giveGrant",       new[] { "اصرف المنحة", "Give grant" } },
            { "ui.payWeek",         new[] { "ادفع رواتب الحاميات أسبوع", "Pay a week of garrison wages" } },
            { "ui.wagesWeek",       new[] { "رواتب الحاميات في الأسبوع", "Garrison wages per week" } },
            { "ui.mercs",           new[] { "عشاير مرتزقة متاحة", "Mercenary clans for hire" } },
            { "ui.hire",            new[] { "استأجر", "Hire" } },
            { "war.notenemy",       new[] { "{0} مش تبع عدو في حرب معانا.", "{0} does not belong to an enemy we are at war with." } },
            { "war.target",         new[] { "هدف الحرب بقى {0}. {1} جيش اتحرك عليه.", "War target set: {0}. {1} army(ies) are marching on it." } },
            { "war.cleared",        new[] { "هدف الحرب اتشال، والجيوش رجعت لقراراتها.", "War target cleared; the armies are back on their own decisions." } },
            { "war.manyarmies",     new[] { "المملكة عندها {0} جيوش بالفعل، ده الحد الأقصى.", "The kingdom already has {0} armies, the maximum." } },
            { "war.nolords",        new[] { "مفيش لوردات فاضيين قريبين دلوقتي.", "No free lords nearby right now." } },
            { "war.army",           new[] { "{0} نادى جيش من {1} أحزاب وماشي يحاصر {2}.", "{0} called an army of {1} parties to besiege {2}." } },
            { "war.defend",         new[] { "{0} لوردات رايحين يدافعوا عن {1}.", "{0} lords are going to defend {1}." } },
            { "war.raid",           new[] { "{0} رايح يغزو قرية {1}.", "{0} is going to raid {1}." } },
            { "ui.war",             new[] { "الحرب", "War" } },
            { "ui.warTarget",       new[] { "هدف الحرب", "War target" } },
            { "ui.enemies",         new[] { "أعداء", "Enemies" } },
            { "ui.armies",          new[] { "جيوش المملكة", "Kingdom armies" } },
            { "ui.freeLords",       new[] { "لوردات فاضيين", "Free lords" } },
            { "ui.foes",            new[] { "حصون العدو القريبة", "Nearby enemy strongholds" } },
            { "ui.foeVillages",     new[] { "قرى العدو القريبة", "Nearby enemy villages" } },
            { "ui.setTarget",       new[] { "هدف", "Target" } },
            { "ui.callArmy",        new[] { "نادي جيش", "Call army" } },
            { "ui.raidIt",          new[] { "اغزي", "Raid" } },
            { "ui.defendIt",        new[] { "دافع", "Defend" } },
            { "ui.clearTarget",     new[] { "شيل هدف الحرب", "Clear war target" } },
            { "ui.defence",         new[] { "دفاع", "defence" } },
            { "ui.noWar",           new[] { "المملكة مش في حرب دلوقتي.", "The kingdom is not at war right now." } },
            { "pol.coupWon",        new[] { "انقلاب ناجح! عشيرة {0} مسكت عرش {1} بـ {2}% من قوة المملكة.", "A successful coup! Clan {0} took the throne of {1} with {2}% of the kingdom's strength." } },
            { "pol.coupLost",       new[] { "الانقلاب فشل: عشيرة {0} كان معاها {1}% بس، واتطردت من المملكة.", "The coup failed: clan {0} had only {1}% and was thrown out of the kingdom." } },
            { "pol.youRule",        new[] { "عشيرتك هي اللي حاكمة أصلاً.", "Your clan already rules." } },
            { "pol.merc",           new[] { "المرتزقة مايعملوش انقلاب.", "Mercenaries cannot stage a coup." } },
            { "pol.lowTier",        new[] { "الانقلاب محتاج عشيرة مستوى {0} على الأقل.", "A coup needs a clan of tier {0} or more." } },
            { "pol.cooldown",       new[] { "المملكة لسه طالعة من انقلاب أو انتخابات، استنى شوية.", "The kingdom just had a coup or an election; wait a while." } },
            { "pol.noElection",     new[] { "الولاء في المملكة {0}، ولسه مش واطي كفاية عشان تنادي انتخابات.", "Loyalty in the kingdom is {0}, not low enough to call an election." } },
            { "pol.electing",       new[] { "فيه انتخابات شغالة بالفعل.", "An election is already running." } },
            { "pol.election",       new[] { "انتخابات على عرش {0} بدأت. العشاير هتصوّت.", "An election for the throne of {0} has begun. The clans will vote." } },
            { "pol.atWar",          new[] { "إحنا في حرب مع {0} بالفعل.", "We are already at war with {0}." } },
            { "pol.manyWars",       new[] { "المملكة في {0} حروب، ده الحد الأقصى.", "The kingdom is in {0} wars, the maximum." } },
            { "pol.war",            new[] { "المملكة أعلنت الحرب على {0}.", "The kingdom declared war on {0}." } },
            { "pol.peace",          new[] { "المملكة عملت صلح مع {0}.", "The kingdom made peace with {0}." } },
            { "ui.politics",        new[] { "السياسة", "Politics" } },
            { "ui.loyalty",         new[] { "الولاء", "Loyalty" } },
            { "ui.loyaltyAvg",      new[] { "متوسط ولاء العشاير", "Average clan loyalty" } },
            { "ui.yourSide",        new[] { "قوة جانبك لو عملت انقلاب", "Your side's strength in a coup" } },
            { "ui.coup",            new[] { "انقلاب", "Coup" } },
            { "ui.election",        new[] { "نادي انتخابات", "Call election" } },
            { "ui.declareWar",      new[] { "أعلن الحرب", "Declare war" } },
            { "ui.makePeace",       new[] { "اعمل صلح", "Make peace" } },
            { "ui.diplomacy",       new[] { "الممالك", "Kingdoms" } },
            { "ui.atWar",           new[] { "في حرب", "At war" } },
            { "ui.atPeace",         new[] { "صلح", "At peace" } },
            { "ui.clansLoyalty",    new[] { "ولاء العشاير (للملك والجاسوس بس)", "Clan loyalty (king and spymaster only)" } },
            { "war.patrol",         new[] { "{0} لوردات بيرابطوا حوالين {1}.", "{0} lords are patrolling around {1}." } },
            { "war.rally",          new[] { "{0} لوردات رايحين يتجمعوا في {1}.", "{0} lords are rallying at {1}." } },
            { "war.hunt",           new[] { "{0} لوردات بيطاردوا اللصوص حوالين {1}.", "{0} lords are hunting bandits around {1}." } },
            { "war.defArmy",        new[] { "{0} نادى جيش دفاع من {1} أحزاب لـ {2}.", "{0} called a defence army of {1} parties for {2}." } },
            { "war.armyGo",         new[] { "جيش {0} ماشي يحاصر {1}.", "{0}'s army is marching to besiege {1}." } },
            { "war.disband",        new[] { "جيش {0} اتفك ورجع كل لورد لشغله.", "{0}'s army was disbanded; every lord is back on his own." } },
            { "war.cancelled",      new[] { "اتلغت {0} أوامر، وكل الأحزاب رجعت لقراراتها.", "{0} orders were cancelled; every party is back on its own decisions." } },
            { "war.playerArmy",     new[] { "ده جيش لاعب، ما ينفعش تأمره من هنا.", "That army is led by a player; it cannot be ordered from here." } },
            { "ui.ours",            new[] { "حصوننا (الحدود الأول)", "Our strongholds (borders first)" } },
            { "ui.ourArmies",       new[] { "جيوشنا والقرى المعادية", "Our armies and enemy villages" } },
            { "ui.patrolIt",        new[] { "رابط", "Patrol" } },
            { "ui.rallyIt",         new[] { "تجمّع", "Rally" } },
            { "ui.huntIt",          new[] { "لصوص", "Bandits" } },
            { "ui.defArmy",         new[] { "جيش دفاع", "Defence army" } },
            { "ui.siegeTarget",     new[] { "حاصر الهدف", "Besiege target" } },
            { "ui.disband",         new[] { "فك الجيش", "Disband" } },
            { "ui.cancelOrders",    new[] { "الغي كل الأوامر", "Cancel all orders" } },
            { "ui.border",          new[] { "حدود", "border" } },
            { "ui.ordersOn",        new[] { "أوامر", "orders" } },
            { "ord.k.rally",        new[] { "التجمّع في", "rally at" } },
            { "ord.k.defend",       new[] { "الدفاع عن", "defend" } },
            { "ord.k.siege",        new[] { "حصار", "besiege" } },
            { "ord.k.patrol",       new[] { "المرابطة حوالين", "patrol around" } },
            { "ord.got",            new[] { "أمر من {0}: {1} {2} خلال {3} أيام. لو ما نفذتش: غرامة / علاقة مع الملك / نفوذ = {4}.", "Order from {0}: {1} {2} within {3} days. If you do not: fine / relation with the king / influence = {4}." } },
            { "ord.sent",           new[] { "الأمر وصل لـ {0}: {1} {2} خلال {3} أيام.", "The order reached {0}: {1} {2} within {3} days." } },
            { "ord.remind",         new[] { "تذكير: لسه عليك {0} {1}، فاضل {2} يوم.", "Reminder: you still have to {0} {1}; {2} day(s) left." } },
            { "ord.done",           new[] { "نفذت الأمر: {0} {1}. الملك راضي عنك.", "Order done: {0} {1}. The king is pleased." } },
            { "ord.doneBy",         new[] { "{0} نفذ الأمر: {1} {2}.", "{0} carried out the order: {1} {2}." } },
            { "ord.punished",       new[] { "ما نفذتش الأمر ({0} {1}) في وقته: غرامة {2} دينار، العلاقة مع الملك -{3}، النفوذ -{4}.", "You did not carry out the order ({0} {1}) in time: fine {2} denars, relation with the king -{3}, influence -{4}." } },
            { "ord.failedBy",       new[] { "{0} ما نفذش الأمر ({1} {2}) واتعاقب.", "{0} did not carry out the order ({1} {2}) and was punished." } },
            { "ord.void",           new[] { "الأمر بخصوص {0} اتلغى لأنه ما بقاش له لازمة.", "The order about {0} was dropped: it no longer makes sense." } },
            { "ord.cancelled",      new[] { "الأمر بخصوص {0} اتلغى.", "The order about {0} was cancelled." } },
            { "ord.cancelOk",       new[] { "الأمر اتلغى.", "The order was cancelled." } },
            { "ord.notPlayer",      new[] { "ده مش لورد في المملكة.", "That is not a lord of the kingdom." } },
            { "ord.self",           new[] { "ما تقدرش تأمر نفسك.", "You cannot give yourself an order." } },
            { "ord.badPlace",       new[] { "{0} مش مكان مناسب للأمر ده.", "{0} is not a fitting place for this order." } },
            { "ord.busy",           new[] { "{0} عنده أوامر كفاية دلوقتي.", "{0} already has enough orders." } },
            { "ui.players",         new[] { "الأوامر", "Orders" } },
            { "ui.order",           new[] { "ابعت الأمر", "Send order" } },
            { "ui.kind",            new[] { "الأمر", "Order" } },
            { "ui.place",           new[] { "المكان", "Place" } },
            { "ui.daysT",           new[] { "المدة (أيام)", "Time (days)" } },
            { "ui.myOrders",        new[] { "أوامر ليك", "Your orders" } },
            { "ui.from",            new[] { "من", "from" } },
            { "ui.left",            new[] { "فاضل", "left" } },
            { "ui.cancel",          new[] { "الغي", "Cancel" } },
            { "ui.penalty",         new[] { "العقوبة", "Penalty" } },
            { "ord.noParty",        new[] { "{0} مش قايد جيش دلوقتي، ما ينفعش ياخد أمر.", "{0} is not leading a party now and cannot take an order." } },
            { "ord.expelled",       new[] { "ما نفذتش الأمر ({0} {1}): غرامة {2}، العلاقة -{3}، النفوذ -{4}، والملك طردك من المملكة.", "You did not carry out the order ({0} {1}): fine {2}, relation -{3}, influence -{4}, and the king threw you out of the kingdom." } },
            { "ui.fine",            new[] { "الغرامة", "Fine" } },
            { "ui.relDown",         new[] { "العلاقة تقل", "Relation down" } },
            { "ui.infDown",         new[] { "النفوذ يتخصم", "Influence down" } },
            { "ui.expel",           new[] { "الطرد من المملكة", "Out of the kingdom" } },
            // v3 (14/12 05:30): refuse / pay / refuse to pay / the king's bigger penalty
            { "ord.got2",           new[] { "أمر من {0}: {1} {2} خلال {3} أيام. لو ما نفذتش أو رفضت: العقوبة (غرامة / علاقة مع الملك / نفوذ) = {4}. ولو رفضت تدفعها: {5}. ترد من قائمة المملكة ← أوامر ليك.", "Order from {0}: {1} {2} within {3} days. If you do not, or refuse: penalty (fine / relation with the king / influence) = {4}. If you refuse to pay it: {5}. Answer in the kingdom menu → Your orders." } },
            { "ord.big.ask",        new[] { "الملك يقرر (طرد أو حرب)", "the king decides (out of the kingdom, or war)" } },
            { "ord.big.expel",      new[] { "الطرد من المملكة", "out of the kingdom" } },
            { "ord.big.war",        new[] { "الطرد من المملكة وإعلان الحرب على عشيرتك", "out of the kingdom and war on your clan" } },
            { "ord.big.double",     new[] { "العقوبة مضاعفة", "the penalty doubled" } },
            { "ord.acceptedBy",     new[] { "{0} قبل الأمر: {1} {2}.", "{0} accepted the order: {1} {2}." } },
            { "ord.acceptOk",       new[] { "قبلت الأمر. نفّذه قبل ما الوقت يخلص.", "You accepted the order. Carry it out before time runs out." } },
            { "ord.already",        new[] { "انت قبلته قبل كده.", "You already accepted it." } },
            { "ord.refuseOk",       new[] { "رفضت الأمر. العقوبة عليك دلوقتي: {0}.", "You refused the order. The penalty is now owed: {0}." } },
            { "ord.refusedBy",      new[] { "{0} رفض الأمر: {1} {2}. العقوبة عليه دلوقتي.", "{0} refused the order: {1} {2}. The penalty is now owed." } },
            { "ord.failedBy2",      new[] { "{0} ما نفذش الأمر ({1} {2}) في وقته. العقوبة عليه دلوقتي.", "{0} did not carry out the order ({1} {2}) in time. The penalty is now owed." } },
            { "ord.due",            new[] { "ما نفذتش الأمر ({0} {1}) في وقته. عليك عقوبة {2}. ادفعها خلال {3} يوم من قائمة المملكة، أو ارفضها وساعتها: {4}. لو ما رديتش هتتاخد منك.", "You did not carry out the order ({0} {1}) in time. You owe {2}. Pay within {3} day(s) in the kingdom menu, or refuse, and then: {4}. If you do not answer it is taken." } },
            { "ord.dueRefused",     new[] { "رفضت الأمر ({0} {1}). عليك عقوبة {2}. ادفعها خلال {3} يوم، أو ارفضها وساعتها: {4}.", "You refused the order ({0} {1}). You owe {2}. Pay within {3} day(s), or refuse, and then: {4}." } },
            { "ord.paid",           new[] { "دفعت عقوبة الأمر ({0} {1}): غرامة {2}، العلاقة مع الملك -{3}، النفوذ -{4}.", "You paid the penalty for the order ({0} {1}): fine {2}, relation with the king -{3}, influence -{4}." } },
            { "ord.payOk",          new[] { "العقوبة اتدفعت.", "The penalty was paid." } },
            { "ord.paidBy",         new[] { "{0} دفع العقوبة.", "{0} paid the penalty." } },
            { "ord.forced",         new[] { "العقوبة اتاخدت منك ({0} {1}): غرامة {2}، العلاقة مع الملك -{3}، النفوذ -{4}.", "The penalty was taken ({0} {1}): fine {2}, relation with the king -{3}, influence -{4}." } },
            { "ord.penaltyBy",      new[] { "عقوبة {0}: غرامة {1}، العلاقة -{2}، النفوذ -{3}.", "Penalty of {0}: fine {1}, relation -{2}, influence -{3}." } },
            { "ord.defyOk",         new[] { "رفضت تدفع العقوبة. اللي جاي: {0}.", "You refused to pay. What comes next: {0}." } },
            { "ord.defied",         new[] { "رفضت تدفع العقوبة. الملك هيقرر خلال {0} يوم: طرد أو حرب. لو ما قررش العقوبة هتتاخد مضاعفة.", "You refused to pay. The king decides within {0} day(s): out of the kingdom or war. If he does not, the penalty is taken doubled." } },
            { "ord.defiedBy",       new[] { "{0} رفض يدفع عقوبة الأمر ({1} {2}). قرر من قائمة المملكة ← الأوامر خلال {3} يوم: طرد، حرب، أو العقوبة مضاعفة.", "{0} refuses to pay the penalty ({1} {2}). Decide in the kingdom menu → Orders within {3} day(s): expel, war, or the penalty doubled." } },
            { "ord.expelled2",      new[] { "رفضت العقوبة، و{0} طردتك من المملكة.", "You refused the penalty and {0} threw you out of the kingdom." } },
            { "ord.warOn",          new[] { "رفضت العقوبة، و{0} طردتك وأعلنت الحرب على عشيرتك.", "You refused the penalty: {0} threw you out and declared war on your clan." } },
            { "ord.escalatedBy",    new[] { "{0}: {1}.", "{0}: {1}." } },
            { "ord.kingdomNews",    new[] { "عشيرة {0} رفضت عقوبة الملك: {1}.", "Clan {0} refused the king's penalty: {1}." } },
            { "ord.decided",        new[] { "{0}: {1}.", "{0}: {1}." } },
            { "ord.forgiven",       new[] { "الملك سامحك في عقوبة الأمر بخصوص {0}.", "The king forgave the penalty for the order about {0}." } },
            { "ord.forgiveOk",      new[] { "اتسامح.", "Forgiven." } },
            { "ord.wrongStep",      new[] { "الأمر ده مش في الخطوة دي.", "That order is not at this step." } },
            { "ord.aiRefused",      new[] { "{0} رفض الأمر (علاقته بالملك وحشة). العقوبة عليه دلوقتي.", "{0} refused the order (bad relation with the king). The penalty is now owed." } },
            { "ui.ordAccept",       new[] { "قبول", "Accept" } },
            { "ui.refuse",          new[] { "رفض", "Refuse" } },
            { "ui.ordPay",          new[] { "ادفع العقوبة", "Pay the penalty" } },
            { "ui.defy",            new[] { "ارفض العقوبة", "Refuse to pay" } },
            { "ui.bigPen",          new[] { "لو رفض يدفع", "If he refuses to pay" } },
            { "ui.st.on",           new[] { "شغال", "running" } },
            { "ui.st.acc",          new[] { "قبله", "accepted" } },
            { "ui.st.due",          new[] { "عليه عقوبة", "penalty owed" } },
            { "ui.st.defied",       new[] { "رافض يدفع", "refuses to pay" } },
            { "ui.doExpel",         new[] { "اطرده", "Expel" } },
            { "ui.doWar",           new[] { "حرب", "War" } },
            { "ui.doDouble",        new[] { "مضاعفة", "Double" } },
            { "ui.forgive",          new[] { "سامح", "Forgive" } },
            { "ui.yes",             new[] { "أيوه", "Yes" } },
            { "ui.no",              new[] { "لأ", "No" } },
            { "conv.hungry",       new[] { "{0} أكلها هيخلص خلال {1} يوم. ابعتلها قافلة أكل من قايمة أوريليون في شاشة المملكة.", "{0} will run out of food in {1} day(s). Send it a food convoy from the Aurelion menu of the kingdom screen." } },
            { "office.ok",         new[] { "{0} اتعيّن {1}.", "{0} is now {1}." } },
            { "office.gone",       new[] { "منصب {0} بقى فاضي.", "The office of {0} is now empty." } },
            { "office.bad",        new[] { "منصب مش موجود: {0}", "No such office: {0}" } },
            { "office.notours",    new[] { "{0} مش من مملكتك.", "{0} is not of your kingdom." } },
            { "office.unfit",      new[] { "{0} ماينفعش يتعيّن (ميت أو أسير أو طفل).", "{0} cannot be appointed (dead, prisoner or a child)." } },
            { "office.twice",      new[] { "{0} ماسك منصب {1} أصلاً.", "{0} already holds the office of {1}." } },
        };

        static RealmText() { RealmLetters.Merge(T); }   // 16/12: diplomacy, letters, votes, events, herald (RealmLetters.cs)
        static bool? arabic;
        // players' games: is the game in Arabic? (server: always Arabic for the logs)
        public static bool Arabic
        {
            get
            {
                if (arabic.HasValue) return arabic.Value;
                bool a = true;
                try
                {
                    if (!Battle.ServerMode)
                    {
                        var lang = TaleWorlds.Localization.MBTextManager.ActiveTextLanguage ?? "";
                        a = lang.IndexOf("arab", StringComparison.OrdinalIgnoreCase) >= 0 || lang.IndexOf("عرب", StringComparison.Ordinal) >= 0;
                    }
                }
                catch { }
                arabic = a; return a;
            }
        }
        public static void LanguageChanged() { arabic = null; }

        public static bool Has(string key) { return key != null && T.ContainsKey(key); }

        public static string Get(string key, bool ar, params object[] args)
        {
            string[] p; string s;
            if (key == null) return "";
            if (!T.TryGetValue(key, out p)) s = key;
            else s = ar ? (p[0] ?? p[1]) : (p[1] ?? p[0]);
            if (args != null && args.Length > 0)
            {
                // values that are keys themselves (role.king, why.home) are shown in the same language
                var v = new object[args.Length];
                for (int i = 0; i < args.Length; i++) { var a = args[i] as string; v[i] = a != null && T.ContainsKey(a) ? Get(a, ar) : args[i]; }
                try { s = string.Format(s, v); } catch { }
            }
            return s;
        }
        public static string Get(string key, params object[] args) { return Get(key, Arabic, args); }

        // a check the twin runs: every key has both languages and the same number of {n} in both
        public static List<string> SelfCheck()
        {
            var bad = new List<string>();
            foreach (var kv in T)
            {
                if (kv.Value == null || kv.Value.Length != 2 || string.IsNullOrEmpty(kv.Value[0]) || string.IsNullOrEmpty(kv.Value[1])) { bad.Add(kv.Key + ": a language is missing"); continue; }
                for (int i = 0; i < 6; i++)
                {
                    var t = "{" + i + "}";
                    if ((kv.Value[0].IndexOf(t, StringComparison.Ordinal) >= 0) != (kv.Value[1].IndexOf(t, StringComparison.Ordinal) >= 0)) bad.Add(kv.Key + ": " + t + " only in one language");
                }
            }
            return bad;
        }
    }
}
