using System;
using System.Collections.Generic;
using System.Linq;

namespace MythMerge.ChristmasSort
{
    public enum PetMovePhase { Waiting, Playing, Complete }

    // A committed move owns its animals and destination slots until presentation settles.
    // State already contains these animals exactly once; there is NO second capacity counter.
    public sealed class PetMoveTask
    {
        public int Id { get; internal set; }
        public PetMove Move { get; internal set; }
        public MoveResult Result { get; internal set; }
        public int DestinationStart { get; internal set; }
        public int SourceSize { get; internal set; }
        public PetMovePhase Phase { get; internal set; }
        internal List<PetCell> sourceRemainder, destinationPrefix;
    }

    public sealed class PetMoveLedger
    {
        readonly PetState state;
        readonly List<PetMoveTask> pending = new List<PetMoveTask>();
        int nextId;
        public PetMoveLedger(PetState state)
        {
            this.state = state;
        }
        public IReadOnlyList<PetMoveTask> Pending => pending.AsReadOnly();
        public bool HasPending => pending.Count != 0;
        public bool IsOutgoing(int endpoint)
        {
            return pending.Any(t => t.Move.from == endpoint);
        }
        public bool IsReceiving(int endpoint)
        {
            return pending.Any(t => t.Move.to == endpoint);
        }
        public bool OwnsAnimal(int identity)
        {
            return pending.Any(t => t.Result.cells.Any(c => c.identity == identity));
        }
        public bool CanSelect(int endpoint)
        {
            return !IsOutgoing(endpoint) && !IsReceiving(endpoint);
        }

        public bool Accept(PetSelection selected, int to, out PetMoveTask task, out TransferPreview preview, out string reason)
        {
            task = null; preview = null; reason = null;
            if (selected == null || !CanSelect(selected.from) || IsOutgoing(to) || !MatchesSelection(state, selected))
            {
                reason = "本次操作涉及的动物已改变。"; return false;
            }
            preview = PetRules.PreviewTransfer(state, selected.from, to);
            if (!preview.allowed || !preview.interactionConfirmed)
            {
                reason = preview.reason;
                return false;
            }
            if (preview.actualCells.Any(c => OwnsAnimal(c.identity)))
            {
                reason = "动物已有移动任务。";
                return false;
            }
            var move = PetRules.CanonicalMove(selected.from, to, preview);
            int start = to < state.ColumnCount ? state.columns[to].Count : 0;
            var prefix = to < state.ColumnCount ? state.columns[to].Select(c => c.Clone()).ToList() : new List<PetCell>();
            int sourceSize = selected.from < state.ColumnCount ? state.columns[selected.from].Count : 1;
            MoveResult result;
            // Atomic on the input thread: remove from source and append to the reserved target
            // before another click can inspect type, completion or free capacity.
            if (!PetRules.TryApply(state, move, out result))
            {
                reason = result.reason;
                return false;
            }
            task = new PetMoveTask { Id = ++nextId, Move = move, Result = result,
                DestinationStart = start, SourceSize = sourceSize, Phase = PetMovePhase.Waiting,
                destinationPrefix = prefix,
                sourceRemainder = selected.from < state.ColumnCount ? state.columns[selected.from].Select(c => c.Clone()).ToList() : new List<PetCell>() };
            pending.Add(task); return true;
        }

        public bool TryStart(PetMoveTask task, out string reason)
        {
            reason = null;
            if (task == null || !pending.Contains(task) || task.Phase != PetMovePhase.Waiting) return false;
            // Only the head for THIS target waits. Disjoint targets can run together.
            if (pending.First(t => t.Move.to == task.Move.to) != task) return false;
            if (!ValidateReservation(task, out reason)) return false;
            task.Phase = PetMovePhase.Playing; return true;
        }

        public bool ValidateReservation(PetMoveTask task, out string reason)
        {
            reason = null;
            if (task == null || !pending.Contains(task))
            {
                reason = "移动任务已失效。";
                return false;
            }
            int to = task.Move.to;
            var destination = to < state.ColumnCount ? state.columns[to]
                : new List<PetCell> { state.storage[to - state.ColumnCount] };
            int capacity = to < state.ColumnCount ? state.rows : 1;
            var source = task.Move.from < state.ColumnCount ? state.columns[task.Move.from]
                : state.storage[task.Move.from - state.ColumnCount] == null ? new List<PetCell>() : new List<PetCell> { state.storage[task.Move.from - state.ColumnCount] };
            if (!SameCells(source, task.sourceRemainder) || !SameCells(destination.Take(task.DestinationStart).ToList(), task.destinationPrefix))
            {
                reason = "相关来源列或目标前序动物已改变。"; return false;
            }
            if (destination.Count > capacity || task.DestinationStart < 0 ||
                task.DestinationStart + task.Result.count > destination.Count) { reason = "目标容量或预定位置已改变。"; return false; }
            for (int n = 0; n < task.Result.count; n++)
            {
                int id = task.Result.cells[n].identity;
                var cell = destination[task.DestinationStart + n];
                int occurrences = state.columns.Sum(c => c.Count(p => p.identity == id)) + state.storage.Count(p => p != null && p.identity == id);
                if (cell == null || cell.identity != id || cell.type != task.Result.type || occurrences != 1 ||
                    pending.Count(t => t.Result.cells.Any(p => p.identity == id)) != 1)
                    {
                    reason = "动物归属、类型或目标顺序已改变。"; return false;
                }
            }
            return true;
        }

        public bool Complete(PetMoveTask task)
        {
            if (task == null || task.Phase != PetMovePhase.Playing || !pending.Remove(task)) return false;
            task.Phase = PetMovePhase.Complete; return true;
        }

        public void SettlePresentation(int? destination = null)
        {
            foreach (var task in pending.Where(t => !destination.HasValue || t.Move.to == destination.Value).ToArray())
            {
                task.Phase = PetMovePhase.Complete; pending.Remove(task);
            }
        }

        public static bool MatchesSelection(PetState state, PetSelection selected)
        {
            PetSelection current; string reason;
            if (selected == null || !PetRules.TryGetTopSelection(state, selected.from, out current, out reason)) return false;
            return current.sourceIndex == selected.sourceIndex && current.count == selected.count && current.type == selected.type &&
                current.cells.Select(c => c.identity).SequenceEqual(selected.cells.Select(c => c.identity));
        }

        static bool SameCells(List<PetCell> actual, List<PetCell> expected)
        {
            return actual.Count == expected.Count && actual.Zip(expected, (a, b) =>
                a != null && a.identity == b.identity && a.type == b.type && a.hidden == b.hidden).All(equal => equal);
        }
    }
}
