// =====================================================================================
//  PriceRules.cs — أسعار السوق
//  بعد ما الحملة تتحمّل، بنعدّي على كل حاجات اللعبة (أسلحة، دروع، خيل، بضايع...)
//  ونغيّر "القيمة الأساسية" بتاعتها بالنسبة اللي في prices.json.
//  أسعار المدن كلها بتتحسب من القيمة دي، فالتغيير بيوصل للسوق كله.
//  الترتيب: لو الحاجة ليها نسبة خاصة بيها تتطبّق هي، وإلا نسبة النوع بتاعها.
// =====================================================================================
using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace Aurelion.Core
{
    public static class PriceRules
    {
        static readonly Dictionary<string, int> original = new Dictionary<string, int>();

        public static void Apply()
        {
            if (Rules.TypePercent.Count == 0 && Rules.ItemPercent.Count == 0) return;
            if (MBObjectManager.Instance == null) return;
            var prop = typeof(ItemObject).GetProperty("Value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var setter = prop != null ? prop.GetSetMethod(true) : null;
            var field = typeof(ItemObject).GetField("<Value>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            int changed = 0;
            foreach (var item in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
            {
                if (item == null || string.IsNullOrEmpty(item.StringId)) continue;
                double pct;
                if (!Rules.ItemPercent.TryGetValue(item.StringId, out pct) && !Rules.TypePercent.TryGetValue(item.ItemType.ToString(), out pct)) continue;
                int baseValue;
                if (!original.TryGetValue(item.StringId, out baseValue)) { baseValue = item.Value; original[item.StringId] = baseValue; }
                int v = Math.Max(1, (int)Math.Round(baseValue * pct / 100.0));
                if (v == item.Value) continue;
                if (setter != null) setter.Invoke(item, new object[] { v });
                else if (field != null) field.SetValue(item, v);
                else { Log.W("PriceRules: cannot write ItemObject.Value"); return; }
                changed++;
            }
            Log.W("PriceRules: changed " + changed + " item value(s)");
        }
    }
}
