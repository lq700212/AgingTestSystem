using System;
using System.Collections.Generic;

namespace AgingTestSystem.Services
{
    /// <summary>
    /// 工位台号范围解析（纯函数，供"分组批量设置"等界面复用）。
    /// </summary>
    /// <remarks>
    /// 【为什么要有它】客户场景："1-10 工位 4H 结束烧屏、11-20 工位 8H 结束烧屏"，
    /// 现场要按组给不同工位下发不同烧屏时长。让操作员在 72 格网格里手工框选 20 个格子
    /// 既慢又容易漏（本机是触摸屏），所以改成直接填台号范围。
    /// <para>【为什么做成纯函数】范围解析是"输入一段文本 → 一组台号"的判定逻辑，
    /// 抽成纯函数后回归可以直接断言各种边界（格式错、越界、倒序、去重），
    /// 不必弹窗就能验——弹窗型逻辑没法进回归（等人点鼠标的用例就是坏用例）。</para>
    /// </remarks>
    public static class StationRangeParser
    {
        /// <summary>
        /// 解析台号范围文本 → 升序去重的台号数组。
        /// </summary>
        /// <param name="text">范围文本，支持 "1-10"、"1,3,5"、"1-10,20-30"（逗号可用中文逗号/分号/空格分隔）</param>
        /// <param name="maxStation">工位总数（台号合法范围 1 ~ maxStation）</param>
        /// <param name="stationIds">解析出的台号（失败时为空数组）</param>
        /// <param name="error">失败原因（成功时为 null），直接可展示给操作员</param>
        /// <returns>true=解析成功</returns>
        public static bool TryParse(string text, int maxStation, out int[] stationIds, out string error)
        {
            stationIds = new int[0];
            error = null;

            if (string.IsNullOrEmpty(text) || text.Trim().Length == 0)
            {
                error = "台号范围不能为空（例：1-10）";
                return false;
            }
            if (maxStation <= 0)
            {
                error = "工位总数无效，请检查设备配置";
                return false;
            }

            var list = new List<int>();
            var seen = new HashSet<int>();
            // 【V2.1.3】输入预处理（触摸屏键盘的现实输入）：
            // ① 波浪号当区间符号（现场常打 "1~10"）；
            // ② 去掉"数字 - 数字"之间的空格（"1 - 10" 不处理会被空格切成 "1"/"-"/"10"，
            //    中间那段 "-" 解析失败 → 报"格式不对"，而操作员明明写的是对的）。
            string norm = text.Replace('~', '-').Replace('～', '-');
            norm = System.Text.RegularExpressions.Regex.Replace(norm, @"\s*-\s*", "-");
            string[] parts = norm.Split(
                new[] { ',', '，', ';', '；', '、', ' ', '\t', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                error = "台号范围格式不对（例：1-10,20）";
                return false;
            }

            foreach (string raw in parts)
            {
                string seg = raw.Trim();
                if (seg.Length == 0) continue;

                int dash = seg.IndexOf('-');
                if (dash > 0)
                {
                    // 区间段：1-10（写成 10-1 也认，按从小到大处理）
                    int from, to;
                    if (!int.TryParse(seg.Substring(0, dash).Trim(), out from)
                        || !int.TryParse(seg.Substring(dash + 1).Trim(), out to))
                    {
                        error = "台号范围格式不对（例：1-10,20）";
                        return false;
                    }
                    if (from > to) { int t = from; from = to; to = t; }
                    if (from < 1 || to > maxStation)
                    {
                        error = $"台号 {from}~{to} 超出范围（1-{maxStation}）";
                        return false;
                    }
                    for (int i = from; i <= to; i++)
                    {
                        if (seen.Add(i)) list.Add(i);
                    }
                }
                else
                {
                    // 单个台号
                    int one;
                    if (!int.TryParse(seg, out one))
                    {
                        error = "台号范围格式不对（例：1-10,20）";
                        return false;
                    }
                    if (one < 1 || one > maxStation)
                    {
                        error = $"台号 {one} 超出范围（1-{maxStation}）";
                        return false;
                    }
                    if (seen.Add(one)) list.Add(one);
                }
            }

            if (list.Count == 0)
            {
                error = "台号范围为空（例：1-10）";
                return false;
            }

            list.Sort();
            stationIds = list.ToArray();
            return true;
        }
    }
}
