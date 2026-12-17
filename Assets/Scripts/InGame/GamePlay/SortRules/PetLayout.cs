using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace MythMerge.ChristmasSort
{
    public static class PetLayout
    {
        public static void Settle(PetLevel level)
        {
            if (level == null || level.rows < 1 || level.columns < 1) return;
            var old = level.cells ?? new List<PetCell>();
            var settled = new List<PetCell>(level.rows * level.columns);
            for (int c = 0; c < level.columns; c++)
            {
                var column = new List<PetCell>();
                for (int r = 0; r < level.rows; r++)
                {
                    int i = c * level.rows + r;
                    if (i < old.Count && old[i] != null && old[i].type >= 0) column.Add(old[i].Clone());
                }
                for (int r = 0; r < level.rows; r++) settled.Add(r < column.Count ? column[r] : new PetCell());
            }
            level.cells = settled;
        }

        public static bool IsSettled(PetLevel level)
        {
            if (level == null || level.cells == null || level.cells.Count != level.rows * level.columns) return false;
            for (int c = 0; c < level.columns; c++)
            {
                bool emptySeen = false;
                for (int r = 0; r < level.rows; r++)
                {
                    var p = level.cells[c * level.rows + r];
                    if (p == null || p.type < 0) emptySeen = true;
                    else if (emptySeen) return false;
                }
            }
            return true;
        }

        public static List<string> Validate(PetLevel level)
        {
            var errors = new List<string>();
            if (level == null)
            {
                errors.Add("关卡为空。");
                return errors;
            }
            if (level.rows < 2 || level.rows > 12) errors.Add("行数须在 2～12 之间。");
            if (level.columns < 3 || level.columns > 10) errors.Add("列数须在 3～10 之间。");
            if (level.storageSlots != 5 || level.storageUnlocked == null || level.storageUnlocked.Length != 5) errors.Add("v4固定5个暂存格，必须逐格保存5个解锁状态。");
            if (level.seconds < 1) errors.Add("倒计时必须大于零。");
            if (level.cells == null || level.cells.Count != level.rows * level.columns)
            {
                errors.Add("棋盘格数量与行列不符。");
                return errors;
            }
            int k = level.columns - 1;
            var counts = new int[Math.Max(0, k)];
            int empty = 0;
            foreach (var p in level.cells)
            {
                if (p == null)
                {
                    errors.Add("棋盘含空数据引用。");
                    continue;
                }
                if (p.type == -1)
                {
                    empty++;
                    if (p.hidden) errors.Add("空格不能带问号。");
                }
                else if (p.type < 0 || p.type >= k) errors.Add("种类槽位超出范围。");
                else counts[p.type]++;
            }
            for (int t = 0; t < counts.Length; t++) if (counts[t] != level.rows) errors.Add("Type" + t + " 数量为 " + counts[t] + "，应为 " + level.rows + "。");
            if (empty != level.rows) errors.Add("初始空格为 " + empty + "，应为 " + level.rows + "。");
            var fixedIds = new HashSet<string>(StringComparer.Ordinal);
            if (level.fixedAnimalIds != null) for (int i = 0; i < level.fixedAnimalIds.Count; i++)
            {
                string id = level.fixedAnimalIds[i]; if (string.IsNullOrWhiteSpace(id)) continue;
                if (i >= k) errors.Add("固定 ID 超出种类槽位范围。");
                if (!fixedIds.Add(id)) errors.Add("固定动物 ID 重复：" + id);
            }
            errors.AddRange(PetAnimals.ValidateIds(level, PetAnimals.AvailableIds).Where(message => !errors.Contains(message)));
            if (level.weights == null || string.IsNullOrEmpty(level.weights.version)) errors.Add("缺少评分版本。");
            else if (level.weights.mixed < 0 || level.weights.spread < 0 || level.weights.cross < 0 || level.weights.hidden < 0) errors.Add("评分权重不能为负。");
            errors.AddRange(ValidateRules(level.rules));
            return errors;
        }

        public static List<string> ValidateRules(RuleProfile rules)
        {
            var errors = new List<string>();
            if (rules == null) errors.Add("缺少规则配置。");
            else {
                if (string.IsNullOrWhiteSpace(rules.version)) errors.Add("规则版本不能为空。");
                if (rules.movementVersion != RuleProfile.MovementVersion || rules.version == "preview-v1" || rules.version == "preview-v2-click-range" || rules.version == "preview-v3-same-type-range") errors.Add("旧移动规则不能沿用验证，请先执行 PetMigration.Upgrade。");
                if (rules.emptyColumnTransfer != RuleDecision.Allowed) errors.Add("已确认空列可接收任意类型，请迁移旧规则配置。");
                if (rules.allowHiddenPick || rules.revealExposedSameType || rules.revealTopOnInitialize) errors.Add("问号不能抬起；仅移走遮挡后翻开来源列新露出的单只，不初始化或连续揭开。");
                if (!rules.goalAllTypesFullAndStorageEmpty) errors.Add("尚未提供替代目标判定，不能验证关闭归满列目标的规则。");
                if (rules.confirmed && (string.IsNullOrWhiteSpace(rules.version) || rules.version.StartsWith("preview", StringComparison.OrdinalIgnoreCase))) errors.Add("正式规则必须使用独立的已确认版本号，不能沿用 preview 版本。");
                if (rules.confirmed && string.IsNullOrWhiteSpace(rules.confirmationNote)) errors.Add("正式规则必须记录明确的确认备注。");
                if (rules.confirmed && rules.confirmationNote != null && (rules.confirmationNote.Contains("尚未确认") || rules.confirmationNote.Contains("规则待确认"))) errors.Add("确认备注仍声明规则未确认，不能正式验证。");
                if (rules.confirmed) errors.Add("整关通关条件及满列锁定仍待确认，目前只能进行参考归列目标分析。");
                if (rules.shufflePolicy != "swap-whole-columns-preview" && rules.shufflePolicy != "disabled-pending-confirmation" && rules.shufflePolicy != "disabled") errors.Add("尚未实现该打乱策略，不能验证此规则配置。");
                if (rules.storageUnlockEnabled || rules.videoEntryEnabled) errors.Add("暂存解锁或视频入口功能尚未确认并实现，不能验证启用状态。");
            }
            return errors;
        }

        public static string Fingerprint(PetLevel level)
        {
            if (level == null) return "null";
            var b = new StringBuilder();
            b.Append(level.id).Append('|').Append(level.rows).Append('|').Append(level.columns).Append('|')
                .Append(level.storageSlots).Append('|').Append(level.seconds).Append('|').Append(level.seed).Append('|').Append(level.targetDifficulty);
            if (level.storageUnlocked != null) foreach (bool unlocked in level.storageUnlocked) b.Append(unlocked ? "|U" : "|L");
            if (level.cells != null) foreach (var p in level.cells) b.Append('|').Append(p == null ? "null" : p.type + (p.hidden ? "h" : "v"));
            if (level.fixedAnimalIds != null) foreach (var id in level.fixedAnimalIds) b.Append('|').Append(id ?? "");
            var w = level.weights;
            if (w != null) b.Append('|').Append(w.version).Append(':').Append(w.mixed).Append(',').Append(w.spread).Append(',').Append(w.cross).Append(',').Append(w.hidden);
            var r = level.rules;
            if (r != null) b.Append('|').Append(r.version).Append('|').Append(r.movementVersion).Append('|').Append(r.confirmed)
                .Append('|').Append(r.emptyColumnTransfer)
                .Append('|').Append(r.lockCompleted).Append('|').Append(r.allowHiddenPick).Append('|').Append(r.revealTopOnInitialize)
                .Append('|').Append(r.revealExposedSameType).Append('|').Append(r.goalAllTypesFullAndStorageEmpty)
                .Append('|').Append(r.timeoutFails).Append('|').Append(r.undoUnlimited).Append('|').Append(r.videoEntryEnabled)
                .Append('|').Append(r.storageUnlockEnabled).Append('|').Append(r.shufflePolicy).Append('|').Append(r.confirmationNote);
            using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(b.ToString()))).Replace("-", "").ToLowerInvariant();
        }

        public static bool IsValidationCurrent(PetLevel level)
        {
            return level != null && level.validation != null && level.validation.replayPassed &&
                level.validation.fingerprint == Fingerprint(level) && level.rules != null &&
                level.validation.rulesVersion == level.rules.version &&
                level.rules.movementVersion == RuleProfile.MovementVersion && level.validation.movementVersion == level.rules.movementVersion;
        }

        public static PetLevel FromState(PetState state, PetLevel template)
        {
            var result = template.Clone(); result.rows = state.rows; result.columns = state.ColumnCount;
            result.cells.Clear();
            foreach (var col in state.columns)
                for (int r = 0; r < state.rows; r++) result.cells.Add(r < col.Count ? col[r].Clone() : new PetCell());
            return result;
        }
    }

    public static class PetAnimals
    {
        public static readonly string[] AvailableIds = { "pig", "cat", "dog", "rabbit", "panda", "fox", "frog", "bear", "chick" };
        public static List<string> ValidateIds(PetLevel level, IList<string> availableIds)
        {
            var errors = new List<string>(); var used = new HashSet<string>(StringComparer.Ordinal);
            var available = new HashSet<string>((availableIds ?? new string[0]).Where(x => !string.IsNullOrWhiteSpace(x)), StringComparer.Ordinal);
            if (available.Count < level.columns - 1) errors.Add("可选动物不足：需要 " + (level.columns - 1) + " 种，不同动物仅 " + available.Count + " 种。");
            if (level.fixedAnimalIds != null) for (int i = 0; i < Math.Min(level.columns - 1, level.fixedAnimalIds.Count); i++)
            {
                string id = level.fixedAnimalIds[i]; if (string.IsNullOrWhiteSpace(id)) continue;
                if (!available.Contains(id)) errors.Add("固定动物 ID 不存在：" + id);
                if (!used.Add(id)) errors.Add("固定动物 ID 重复：" + id);
            }
            return errors;
        }
        public static string[] ResolveIds(PetLevel level, IList<string> availableIds)
        {
            var errors = ValidateIds(level, availableIds); if (errors.Count != 0) throw new ArgumentException(string.Join("\n", errors));
            var result = new string[level.columns - 1]; var used = new HashSet<string>();
            for (int i = 0; i < result.Length; i++) if (level.fixedAnimalIds != null && i < level.fixedAnimalIds.Count && !string.IsNullOrWhiteSpace(level.fixedAnimalIds[i]))
            {
                result[i] = level.fixedAnimalIds[i];
                used.Add(result[i]);
            }
            var free = availableIds.Distinct().Where(x => !used.Contains(x) && !string.IsNullOrWhiteSpace(x)).ToList();
            var random = new PetRandom(level.seed ^ 0x4E31);
            for (int i = free.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                string x = free[i];
                free[i] = free[j];
                free[j] = x;
            }
            int next = 0; for (int i = 0; i < result.Length; i++) if (result[i] == null) result[i] = free[next++];
            return result;
        }
    }

    public sealed class PetRandom
    {
        private uint state;
        public PetRandom(int seed)
        {
            state = unchecked((uint)seed);
            if (state == 0) state = 0xA341316Cu;
        }
        public uint NextUInt()
        {
            uint x = state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            state = x;
            return x;
        }
        public int Next(int max)
        {
            return max <= 1 ? 0 : (int)(NextUInt() % (uint)max);
        }
    }
}
