using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;

namespace TerrariaAssist
{
    public static partial class Runtime
    {
        public static int AccessoryTarget=PrefixID.Warding;
        private static readonly int[] accessoryPrefixes={65,72,68,76,80};
        private static readonly string[] accessoryLabels={"护佑","险恶","幸运","迅捷","暴力"};
        private static readonly string[] accessoryDescriptions={"护佑：+4 防御","险恶：+4% 伤害","幸运：+4% 暴击率","迅捷：+4% 移动速度","暴力：+4% 近战攻击速度"};
        private static readonly List<int>[] accessoryTargets={new List<int>{65},new List<int>{72},new List<int>{68},new List<int>{76},new List<int>{80}};
        private static int targetNameAccessory=-1;
        public static bool SetAccessoryTarget(int prefix)
        {
            if(Array.IndexOf(accessoryPrefixes,prefix)<0)return false;
            if(AccessoryTarget!=prefix){AccessoryTarget=prefix;ReforgeActive=false;}
            return true;
        }
        private static int EffectiveReforgeTarget(Item item)
        {return item!=null && item.accessory?AccessoryTarget:ReforgeTarget;}
        private static List<int> AccessoryTargets()
        {int index=Array.IndexOf(accessoryPrefixes,AccessoryTarget);return index<0?noTargets:accessoryTargets[index];}
        private static void DrawReforgeSettings(SpriteBatch sb,int cx,int cy)
        {
            Toggle(sb,"启用自动重铸",ref ReforgeEnabled,cx,cy);
            Text(sb,"武器目标",cx,cy+46);
            CleanUi.Card(sb,new Rectangle(cx,cy+77,SettingsContentWidth,34),settingsTint);
            CleanUi.Text(sb,"默认使用 Wiki 推荐词缀，命中任意一个即停",new Rectangle(cx+12,cy+79,SettingsContentWidth-24,30),17,settingsAccent);
            Text(sb,"配饰目标（点击选择）",cx,cy+119);
            const int gap=8,optionCount=5;
            for(int i=0;i<accessoryPrefixes.Length;i++)
            {
                int left=cx+i*(SettingsContentWidth+gap)/optionCount;
                int right=cx+(i+1)*(SettingsContentWidth+gap)/optionCount-gap;
                if(Button(sb,new Rectangle(left,cy+153,right-left,36),accessoryLabels[i],AccessoryTarget==accessoryPrefixes[i]))
                {SetAccessoryTarget(accessoryPrefixes[i]);Save();}
            }
            int selected=Array.IndexOf(accessoryPrefixes,AccessoryTarget);
            if(selected>=0)Text(sb,accessoryDescriptions[selected],cx,cy+194);
            Text(sb,"本轮花费上限："+BudgetGold+" 金",cx,cy+237);
            if(Button(sb,new Rectangle(cx+SettingsContentWidth-156,cy+232,74,34),"−25")){BudgetGold=Math.Max(1,BudgetGold-25);ReforgeActive=false;Save();}
            if(Button(sb,new Rectangle(cx+SettingsContentWidth-74,cy+232,74,34),"+25")){BudgetGold=Math.Min(10000,BudgetGold+25);ReforgeActive=false;Save();}
            Text(sb,"放入重铸槽即开始；达到目标或预算即停。",cx,cy+280);
        }
    }
}
