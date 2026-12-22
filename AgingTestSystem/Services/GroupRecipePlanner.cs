using System;
using System.Collections.Generic;
using AgingTestSystem.Models;

namespace AgingTestSystem.Services
{
    /// <summary>
    /// 一组待下发的工位配方（台号集合 + 配方 + 原始范围文本）。
    /// </summary>
    public class GroupRecipePlan
    {
        /// <summary>本组覆盖的台号（升序去重）</summary>
        public int[] StationIds;

        /// <summary>操作员填的原始范围文本（回显用，如 "1-10"）</summary>
        public string RangeText;

        /// <summary>本组使用的配方</summary>
        public RecipeConfig Recipe;
    }

    /// <summary>
    /// 分组批量设置的"校验 + 出计划"纯函数（界面只负责收集行与执行下发）。
    /// </summary>
    /// <remarks>
    /// 【为什么抽成纯函数】分组下发的判定有三层：范围格式/越界、配方是否在库里、
    /// 跨组台号是否重复。写在界面里就没法进回归（弹窗型逻辑只能靠人点），
    /// 抽出来以后各种边界都能直接断言。
    /// <para>【为什么要先全校验再下发】半途失败会留下"一半改了、一半没改"的现场配置，
    /// 比直接不生效更难查。所以本函数要么给出一份完整可执行的计划，要么报错、一条都不下发。</para>
    /// </remarks>
    public static class GroupRecipePlanner
    {
        /// <summary>
        /// 逐行校验分组配置，生成下发计划。
        /// </summary>
        /// <param name="rangeTexts">每行的台号范围文本（与 recipeNames 一一对应）</param>
        /// <param name="recipeNames">每行选的配方名（与 rangeTexts 一一对应）</param>
        /// <param name="maxStation">工位总数（台号合法范围 1 ~ maxStation）</param>
        /// <param name="recipes">配方库（按名字查配方用）</param>
        /// <param name="plans">校验通过的下发计划</param>
        /// <param name="error">失败原因（成功时为 null），可直接展示给操作员</param>
        /// <returns>true=校验通过</returns>
        public static bool TryBuild(
            IList<string> rangeTexts,
            IList<string> recipeNames,
            int maxStation,
            List<RecipeConfig> recipes,
            out List<GroupRecipePlan> plans,
            out string error)
        {
            plans = new List<GroupRecipePlan>();
            error = null;

            if (rangeTexts == null || recipeNames == null)
            {
                error = "分组数据为空";
                return false;
            }
            if (maxStation <= 0)
            {
                error = "工位总数无效，请检查设备配置";
                return false;
            }

            var owner = new Dictionary<int, int>();   // 台号 → 首次出现的组序号
            int rowCount = Math.Min(rangeTexts.Count, recipeNames.Count);

            for (int i = 0; i < rowCount; i++)
            {
                string rangeText = rangeTexts[i] ?? "";
                string recipeName = recipeNames[i] ?? "";
                bool rangeEmpty = rangeText.Trim().Length == 0;
                bool recipeEmpty = recipeName.Trim().Length == 0;
                if (rangeEmpty && recipeEmpty) continue;   // 全空行跳过（允许留空行）

                // 【V2.1.3】组号 = 界面行号（不是"第几个有效组"）：
                // 以前用 plans.Count+1，跳过空行后组号会重排，
                // 操作员在表格第 2 行看到报错却说"第1组"，找半天找不到。
                int groupNo = i + 1;
                if (rangeEmpty)
                {
                    error = $"第{groupNo}组没填台号范围";
                    return false;
                }
                if (!StationRangeParser.TryParse(rangeText, maxStation, out int[] ids, out string rangeError))
                {
                    error = $"第{groupNo}组：{rangeError}";
                    return false;
                }
                // 【V2.1.3】没选配方要说清是"没选"（以前报"配方「」不在配方库里"，操作员看不懂）
                if (recipeEmpty)
                {
                    error = $"第{groupNo}组还没选配方";
                    return false;
                }
                RecipeConfig recipe = FindRecipe(recipes, recipeName);
                if (recipe == null)
                {
                    error = $"第{groupNo}组的配方「{recipeName.Trim()}」不在配方库里";
                    return false;
                }
                foreach (int id in ids)
                {
                    if (owner.TryGetValue(id, out int firstGroup))
                    {
                        error = $"台号 {id} 号同时出现在第{firstGroup}组和第{groupNo}组，请改成不重叠";
                        return false;
                    }
                    owner[id] = groupNo;
                }
                plans.Add(new GroupRecipePlan
                {
                    StationIds = ids,
                    RangeText = rangeText.Trim(),
                    Recipe = recipe
                });
            }

            if (plans.Count == 0)
            {
                error = "请先添加至少一组（填台号范围并选配方）";
                return false;
            }
            return true;
        }

        /// <summary>
        /// 按配方名找配方（Trim + 忽略大小写；两边都 Trim）。
        /// </summary>
        /// <remarks>
        /// 【口径与既有配方查找一致】批量窗/工位窗三处都按这个口径比，
        /// 否则老配方文件里手改留下的前后空格会"看得见选不中"。
        /// </remarks>
        /// <param name="recipes">配方库</param>
        /// <param name="name">配方名</param>
        /// <returns>找到的配方；找不到返回 null</returns>
        public static RecipeConfig FindRecipe(List<RecipeConfig> recipes, string name)
        {
            if (recipes == null || string.IsNullOrEmpty(name)) return null;
            string key = name.Trim();
            foreach (RecipeConfig recipe in recipes)
            {
                if (recipe == null || string.IsNullOrEmpty(recipe.Name)) continue;
                if (string.Equals(recipe.Name.Trim(), key, StringComparison.OrdinalIgnoreCase))
                {
                    return recipe;
                }
            }
            return null;
        }
    }
}
