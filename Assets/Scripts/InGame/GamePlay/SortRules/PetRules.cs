using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace MythMerge.ChristmasSort
{
    public static class PetRules
    {
        public static PetState CreateState(PetLevel source)
        {
            var errors = PetLayout.Validate(source); if (errors.Count != 0) throw new ArgumentException(string.Join("\n", errors));
            var level = source.Clone(); PetLayout.Settle(level);
            var state = new PetState { rows = level.rows, rules = level.rules.Clone(), storage = new PetCell[5], storageUnlocked = (bool[])level.storageUnlocked.Clone(), completed = new bool[level.columns] };
            for (int c = 0; c < level.columns; c++)
            {
                var col = new List<PetCell>();
                // Layout cells may be cloned/reused by authoring tools. Runtime animals
                // receive unique identities here; later state/selection clones preserve them.
                for (int r = 0; r < level.rows; r++) if (level.cells[c * level.rows + r].type >= 0)
                {
                    var cell = level.cells[c * level.rows + r]; col.Add(new PetCell(cell.type, cell.hidden));
                }
                state.columns.Add(col);
            }
            Refresh(state, null, false);
            return state;
        }

        public static int TopGroupCount(PetState state, int column)
        {
            if (column < 0 || column >= state.ColumnCount) return 0;
            var col = state.columns[column]; if (col.Count == 0) return 0;
            var top = col[col.Count - 1]; if (top.hidden) return 0;
            int n = 0;
            for (int i = col.Count - 1; i >= 0; i--)
            {
                if (col[i].type != top.type || col[i].hidden) break;
                n++;
            }
            return n;
        }

        public static bool TryGetTopSelection(PetState state, int from, out PetSelection selection, out string reason)
        {
            selection = null; reason = null;
            if (state == null || state.rules == null || state.rules.movementVersion != RuleProfile.MovementVersion || state.storage == null || state.storageUnlocked == null)
            {
                reason = "缺少棋盘或移动规则版本不匹配。";
                return false;
            }
            if (from < 0 || from >= state.ColumnCount + state.storage.Length)
            {
                reason = "源位置无效。";
                return false;
            }
            int index, count, type;
            var cells = new List<PetCell>();
            if (from < state.ColumnCount)
            {
                var column = state.columns[from];
                if (column.Count == 0)
                {
                    reason = "源列为空。";
                    return false;
                }
                if (state.completed[from] && state.rules.lockCompleted)
                {
                    reason = "体验草案中已完成列不再移动。";
                    return false;
                }
                count = TopGroupCount(state, from);
                if (count == 0)
                {
                    reason = "顶部问号尚不可移动。";
                    return false;
                }
                index = column.Count - count; type = column[column.Count - 1].type;
                for (int r = index; r < column.Count; r++) cells.Add(column[r].Clone());
            } else {
                int slot = from - state.ColumnCount;
                if (!state.storageUnlocked[slot])
                {
                    reason = "暂存格尚未解锁，点选流程待确认。";
                    return false;
                }
                var pet = state.storage[slot];
                if (pet == null)
                {
                    reason = "暂存格为空。";
                    return false;
                }
                if (pet.hidden)
                {
                    reason = "问号尚未翻开，不可移动。";
                    return false;
                }
                index = 0; count = 1; type = pet.type; cells.Add(pet.Clone());
            }
            selection = new PetSelection { from = from, sourceIndex = index, count = count, type = type, cells = cells,
                stateStamp = StateKey(state) + "#" + state.moves };
            return true;
        }

        public static PetMove SelectTopGroup(PetState state, int from, int to = -1)
        {
            PetSelection selection; string reason;
            if (!TryGetTopSelection(state, from, out selection, out reason)) throw new ArgumentException(reason);
            return new PetMove(from, to, 0, -1, selection.count, 0);
        }

        public static TransferPreview PreviewTransfer(PetState state, int from, int to)
        {
            var preview = new TransferPreview { status = TransferStatus.Rejected };
            PetSelection selection; string reason;
            if (state != null && state.storage != null && state.storageUnlocked != null && from >= state.ColumnCount && from < state.ColumnCount + state.storage.Length && !state.storageUnlocked[from - state.ColumnCount])
                return Pending(preview, "storage-unlock-conditions", "暂存格未解锁，解锁及起手点选流程待确认。");
            if (!TryGetTopSelection(state, from, out selection, out reason))
            {
                preview.reason = reason;
                return preview;
            }
            preview.selection = selection; int c = state.ColumnCount;
            if (to < 0 || to >= c + state.storage.Length)
            {
                preview.reason = "目标位置无效。";
                return preview;
            }
            if (from == to)
            {
                if (from >= c) return Pending(preview, "storage-repeat-click", "再次点击选中备用格如何处理仍待确认。");
                preview.reason = "再次点击来源列只放回并取消，不发生转移。"; return preview;
            }
            if (to >= c)
            {
                int slot = to - c;
                if (!state.storageUnlocked[slot]) return Pending(preview, "locked-storage-click", "点击锁定暂存格时的持有处理与解锁条件待确认。");
                if (state.storage[slot] != null) return Pending(preview, "occupied-storage-click", "点击已占用暂存格时的持有处理待确认。");
                if (from >= c) return Pending(preview, "storage-to-storage", "备用格之间是否直接转移仍待确认。");
                preview.actualCount = 1;
            } else {
                var target = state.columns[to];
                if (state.completed[to] && state.rules.lockCompleted)
                {
                    preview.reason = "体验草案中目标完成列不可接收。";
                    return preview;
                }
                if (target.Count > 0 && target[target.Count - 1].type != selection.type)
                {
                    preview.reason = "目标顶部不是同类宠物。";
                    return preview;
                }
                int space = state.rows - target.Count;
                if (space <= 0)
                {
                    preview.reason = "目标列没有空位。";
                    return preview;
                }
                preview.actualCount = Math.Min(selection.count, space);
            }
            int sourceSize = from < c ? state.columns[from].Count : 1;
            preview.sourceIndex = sourceSize - preview.actualCount;
            int returned = selection.count - preview.actualCount;
            preview.returnedCells = selection.cells.Take(returned).Select(x => x.Clone()).ToList();
            preview.actualCells = selection.cells.Skip(returned).Reverse().Select(x => x.Clone()).ToList();
            preview.status = TransferStatus.Allowed; return preview;
        }

        private static TransferPreview Pending(TransferPreview preview, string rule, string message)
        {
            preview.status = TransferStatus.RulesPending; preview.interactionConfirmed = false;
            preview.unresolvedRule = rule; preview.reason = message; return preview;
        }

        public static string PendingReason(PetState state, PetMove move)
        {
            if (move == null) return "缺少操作。";
            var preview = PreviewTransfer(state, move.from, move.to);
            return preview.status == TransferStatus.RulesPending || !preview.interactionConfirmed ? preview.reason : null;
        }

        public static bool CanMove(PetState state, PetMove move, out string reason)
        {
            var preview = CheckRequest(state, move); reason = preview.reason; return preview.allowed;
        }

        private static TransferPreview CheckRequest(PetState state, PetMove move)
        {
            if (move == null) return new TransferPreview { status = TransferStatus.Rejected, reason = "缺少操作。" };
            if (move.count < 0 || move.heldCount < 0 || move.actualCount < 0 || move.sourceIndex < -1)
                return new TransferPreview { status = TransferStatus.Rejected, reason = "操作记录含负数量或无效源位置。" };
            var preview = PreviewTransfer(state, move.from, move.to);
            if (!preview.allowed) return preview;
            // A v4 canonical record contains both hold and actual sizes. Legacy count/index do
            // not override the whole-top hold; migration must re-evaluate endpoint requests.
            if ((move.heldCount > 0 && move.heldCount != preview.selection.count) ||
                (move.actualCount > 0 && move.actualCount != preview.actualCount) ||
                (move.actualCount > 0 && move.count > 0 && move.count != move.actualCount) ||
                ((move.heldCount > 0 || move.actualCount > 0) && move.sourceIndex >= 0 && move.sourceIndex != preview.sourceIndex))
                {
                preview.status = TransferStatus.Rejected; preview.reason = "记录的抬起/实际数量或源位置与当前完整顶部组不一致。";
            }
            return preview;
        }

        public static PetMove CanonicalMove(int from, int to, TransferPreview preview)
        {
            return new PetMove(from, to, preview.actualCount, preview.sourceIndex, preview.selection.count, preview.actualCount);
        }

        public static PetMove CanonicalMove(int from, int to, MoveResult result)
        {
            return new PetMove(from, to, result.count, result.sourceIndex, result.heldCount, result.count);
        }

        public static bool TryApply(PetState state, PetMove move, out MoveResult result)
        {
            result = new MoveResult(); var preview = CheckRequest(state, move);
            if (!preview.allowed)
            {
                result.reason = preview.reason;
                return false;
            }
            int c = state.ColumnCount; var moving = new List<PetCell>();
            if (move.from >= c)
            {
                moving.Add(state.storage[move.from - c]);
                state.storage[move.from - c] = null;
            }
            else {
                var source = state.columns[move.from]; moving.AddRange(source.GetRange(preview.sourceIndex, preview.actualCount));
                source.RemoveRange(preview.sourceIndex, preview.actualCount);
            }
            // The source top leaves first and occupies the lowest available destination cell.
            moving.Reverse();
            if (move.to >= c) state.storage[move.to - c] = moving[0]; else state.columns[move.to].AddRange(moving);
            state.moves++; result.success = true; result.count = preview.actualCount; result.sourceIndex = preview.sourceIndex;
            result.heldCount = preview.selection.count; result.type = moving[0].type;
            result.cells = preview.actualCells; result.returnedCells = preview.returnedCells;
            Refresh(state, result, true, move.from < c ? move.from : -1); return true;
        }

        internal static void Refresh(PetState state, MoveResult result, bool reveal, int exposedColumn = -1)
        {
            for (int c = 0; c < state.ColumnCount; c++)
            {
                var col = state.columns[c];
                if (reveal && c == exposedColumn && col.Count > 0 && col[col.Count - 1].hidden)
                {
                    col[col.Count - 1].hidden = false;
                    if (result != null) result.revealedColumns.Add(c);
                }
                bool complete = col.Count == state.rows && col.All(p => !p.hidden && p.type == col[0].type);
                if (complete)
                {
                    if (!state.completed[c] && result != null) result.newlyCompleted.Add(c);
                }
                state.completed[c] = complete;
            }
        }

        public static bool IsGoal(PetState state)
        {
            if (!state.rules.goalAllTypesFullAndStorageEmpty) return false;
            if (state.storage.Any(x => x != null)) return false;
            int count = 0; var types = new HashSet<int>();
            for (int c = 0; c < state.ColumnCount; c++)
            {
                if (state.columns[c].Count == 0) continue;
                if (!state.completed[c]) return false;
                count++; types.Add(state.columns[c][0].type);
            }
            return count == state.ColumnCount - 1 && types.Count == state.ColumnCount - 1;
        }

        public static List<PetMove> LegalMoves(PetState state)
        {
            var moves = new List<PetMove>(); int endpoints = state.ColumnCount + state.storage.Length;
            for (int from = 0; from < endpoints; from++) for (int to = 0; to < endpoints; to++)
            {
                var preview = PreviewTransfer(state, from, to);
                if (preview.allowed && preview.interactionConfirmed) moves.Add(CanonicalMove(from, to, preview));
            }
            return moves;
        }

        public static string StateKey(PetState state, bool canonical = false)
        {
            var columns = new List<string>();
            for (int c = 0; c < state.ColumnCount; c++)
            {
                var b = new StringBuilder(); b.Append(state.completed[c] ? "!" : ":");
                foreach (var p in state.columns[c]) b.Append(p.type).Append(p.hidden ? 'h' : 'v').Append(',');
                columns.Add(b.ToString());
            }
            if (canonical) columns.Sort(StringComparer.Ordinal);
            var storage = state.storage.Select((x, i) => (state.storageUnlocked != null && i < state.storageUnlocked.Length && state.storageUnlocked[i] ? "U:" : "L:") + (x == null ? "_" : x.type + (x.hidden ? "h" : "v"))).ToArray();
            // Storage identities and unlock flags are bound. Never sort these slots canonically.
            return string.Join("/", columns) + "|" + string.Join(",", storage);
        }
    }
}
