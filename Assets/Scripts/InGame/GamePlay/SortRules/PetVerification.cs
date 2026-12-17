using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace MythMerge.ChristmasSort
{
    public static class PetValidator
    {
        public static ValidationResult Replay(PetLevel level, List<PetMove> moves = null)
        {
            var result = new ValidationResult();
            var errors = PetLayout.Validate(level);
            if (errors.Count != 0)
            {
                result.status = "Invalid";
                result.message = string.Join("\n", errors);
                return result;
            }
            result.fingerprint = PetLayout.Fingerprint(level); result.rulesVersion = level.rules.version;
            if (!PetLayout.IsSettled(level))
            {
                result.status = "Pending";
                result.message = "请先落位后验证。";
                return result;
            }
            var state = PetRules.CreateState(level);
            return ReplayState(state, moves ?? level.solution, result.fingerprint);
        }

        public static ValidationResult ReplayState(PetState start, List<PetMove> moves, string fingerprint = null)
        {
            var result = new ValidationResult { fingerprint = fingerprint, rulesVersion = start.rules.version, movementVersion = start.rules.movementVersion };
            var ruleErrors = PetLayout.ValidateRules(start.rules);
            if (ruleErrors.Count > 0)
            {
                result.status = "Invalid";
                result.message = string.Join("\n", ruleErrors);
                return result;
            }
            var state = start.Clone(); int initialTotal = CountPets(state);
            var path = moves ?? new List<PetMove>();
            var canonical = new List<PetMove>();
            result.peakStorage = state.storage.Count(x => x != null);
            for (int i = 0; i < path.Count; i++)
            {
                var preview = PetRules.PreviewTransfer(state, path[i].from, path[i].to);
                if (preview.status == TransferStatus.RulesPending || !preview.interactionConfirmed)
                {
                    result.unresolvedSteps.Add(new UnresolvedStep { step = i + 1, rule = preview.unresolvedRule, message = preview.reason, move = path[i].Clone() });
                    if (preview.status == TransferStatus.RulesPending)
                    {
                        result.status = "RulesPending"; result.message = "第 " + (i + 1) + " 步规则待确认：" + preview.reason;
                        result.steps = i; result.solution = canonical.Concat(path.Skip(i).Select(x => x.Clone())).ToList(); return result;
                    }
                }
                MoveResult moveResult;
                if (!PetRules.TryApply(state, path[i], out moveResult))
                {
                    result.status = result.unresolvedSteps.Count > 0 ? "RulesPending" : "Pending"; result.message = "第 " + (i + 1) + " 步不合法：" + moveResult.reason; return result;
                }
                if (CountPets(state) != initialTotal || state.columns.Any(c => c.Count > state.rows))
                {
                    result.status = "Invalid"; result.message = "回放中发生数量或容量异常。"; return result;
                }
                result.peakStorage = Math.Max(result.peakStorage, state.storage.Count(x => x != null));
                canonical.Add(PetRules.CanonicalMove(path[i].from, path[i].to, moveResult));
                if (preview.interactionConfirmed) result.confirmedSteps++;
            }
            result.steps = path.Count;
            if (!PetRules.IsGoal(state))
            {
                result.status = "Pending";
                result.message = "该序列未达到所选规则目标。";
                return result;
            }
            result.transferReplayPassed = true;
            result.replayPassed = result.unresolvedSteps.Count == 0; result.formal = start.rules.confirmed && result.replayPassed;
            result.interactionReplayPassed = result.replayPassed;
            result.status = result.formal ? "Solvable" : "RulesPending";
            result.message = result.formal ? "有解：完整合法回放通过。" : (result.replayPassed ? "已确认转移与交互序列回放通过；其余草案规则仍待确认。" : "转移层可达目标，但暂存点选流程仍待确认，不能宣称完整交互验证通过。");
            result.solution = canonical;
            return result;
        }

        public static int CountPets(PetState state)
        {
            return state.columns.Sum(c => c.Count) + state.storage.Count(x => x != null);
        }


    }

    public static class PetSolver
    {
        private sealed class Node
        {
            public PetState state;
            public Node parent;
            public PetMove move;
            public int depth, priority, serial;
        }
        private sealed class Heap
        {
            private readonly List<Node> items = new List<Node>();
            public int Count { get { return items.Count; } }
            private static bool Before(Node a, Node b)
            {
                return a.priority < b.priority || (a.priority == b.priority && a.serial < b.serial);
            }
            public void Push(Node node)
            {
                items.Add(node);
                int i = items.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (!Before(items[i], items[p]))
                    {
                        break;
                    }

                    var x = items[i];
                    items[i] = items[p];
                    items[p] = x;
                    i = p;
                }
            }

            public Node Pop()
            {
                var result = items[0];
                int last = items.Count - 1;
                items[0] = items[last];
                items.RemoveAt(last);
                int i = 0;
                while (i < items.Count)
                {
                    int l = i * 2 + 1;
                    int r = l + 1;
                    if (l >= items.Count)
                    {
                        break;
                    }

                    int j = r < items.Count && Before(items[r], items[l]) ? r : l;
                    if (!Before(items[j], items[i]))
                    {
                        break;
                    }

                    var x = items[i];
                    items[i] = items[j];
                    items[j] = x;
                    i = j;
                }

                return result;
            }
        }

        public static ValidationResult Solve(PetLevel level, int maxNodes = 100000, int milliseconds = 5000, CancellationToken cancellationToken = default(CancellationToken))
        {
            var errors = PetLayout.Validate(level);
            if (errors.Count != 0) return new ValidationResult { status = "Invalid", message = string.Join("\n", errors) };
            if (!PetLayout.IsSettled(level)) return new ValidationResult { status = "Pending", message = "请先落位。" };
            var old = PetValidator.Replay(level);
            if (old.replayPassed) return old;
            var result = SolveState(PetRules.CreateState(level), maxNodes, milliseconds, cancellationToken);
            result.fingerprint = PetLayout.Fingerprint(level);
            return result;
        }

        public static ValidationResult SolveState(PetState start, int maxNodes = 100000, int milliseconds = 5000, CancellationToken cancellationToken = default(CancellationToken), Func<PetState, List<PetMove>> witnessLookup = null)
        {
            var ruleErrors = PetLayout.ValidateRules(start.rules);
            if (ruleErrors.Count > 0) return new ValidationResult { status = "Invalid", message = string.Join("\n", ruleErrors) };
            var timer = Stopwatch.StartNew(); var heap = new Heap(); var visited = new HashSet<string>(); int serial = 0, examined = 0;
            bool nodeBudgetExhausted = false;
            ValidationResult pendingCandidate = null;
            var first = new Node { state = start.Clone(), depth = 0, priority = Heuristic(start), serial = serial++ };
            heap.Push(first); visited.Add(PetRules.StateKey(first.state, true));
            while (heap.Count > 0 && examined < Math.Max(1, maxNodes) && timer.ElapsedMilliseconds < Math.Max(1, milliseconds))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var node = heap.Pop(); examined++;
                if (PetRules.IsGoal(node.state))
                {
                    var path = new List<PetMove>(); for (var n = node; n.parent != null; n = n.parent) path.Add(n.move.Clone()); path.Reverse();
                    var result = PetValidator.ReplayState(start, path); result.visitedNodes = visited.Count;
                    if (result.replayPassed) return result;
                    if (result.transferReplayPassed && pendingCandidate == null) pendingCandidate = result;
                    continue;
                }
                if (witnessLookup != null)
                {
                    var suffix = witnessLookup(node.state);
                    if (suffix != null)
                    {
                        var prefix = new List<PetMove>();
                        for (var n = node; n.parent != null; n = n.parent) prefix.Add(n.move.Clone());
                        prefix.Reverse(); prefix.AddRange(suffix.Select(move => move.Clone()));
                        // Cached suffixes are only witnesses. Re-execute the entire route
                        // through the shared engine before accepting a solvability proof.
                        var witnessed = PetValidator.ReplayState(start, prefix);
                        if (witnessed.replayPassed)
                        {
                            witnessed.visitedNodes = visited.Count;
                            return witnessed;
                        }
                    }
                }
                foreach (var move in PetRules.LegalMoves(node.state))
                {
                    var child = node.state.Clone(); MoveResult applied; PetRules.TryApply(child, move, out applied);
                    string key = PetRules.StateKey(child, true); if (!visited.Add(key)) continue;
                    if (visited.Count > Math.Max(1, maxNodes))
                    {
                        nodeBudgetExhausted = true;
                        break;
                    }
                    heap.Push(new Node { state = child, parent = node, move = PetRules.CanonicalMove(move.from, move.to, applied), depth = node.depth + 1,
                        priority = Heuristic(child) * 8 + node.depth + 1, serial = serial++ });
                }
                if (nodeBudgetExhausted) break;
            }
            bool exhausted = heap.Count == 0 && !nodeBudgetExhausted;
            if (pendingCandidate != null)
            {
                pendingCandidate.visitedNodes = visited.Count;
                return pendingCandidate;
            }
            return new ValidationResult { status = exhausted ? "Unsolvable" : "Unknown", formal = false,
                message = exhausted ? (start.rules.confirmed ? "完整搜索已证明所选规则目标无解。" : "参考归列模型完整搜索无解；不是正式通关规则结论。") : "未确定：达到搜索时间或节点上限，不能判定无解。",
                rulesVersion = start.rules.version, movementVersion = start.rules.movementVersion, visitedNodes = visited.Count };
        }

        private static int Heuristic(PetState state)
        {
            int h = state.storage.Count(x => x != null) * 3; var spread = new Dictionary<int, int>();
            foreach (var c in state.columns)
            {
                // A pure column can still contain concealed cells that must be exposed
                // through real moves. Guide the search toward revealing them as well.
                h += c.Count(p => p.hidden) * 4;
                for (int r = 1; r < c.Count; r++) if (c[r].type != c[r - 1].type) h += 3;
                foreach (int t in c.Select(p => p.type).Distinct())
                {
                    if (!spread.ContainsKey(t)) spread[t] = 0;
                    spread[t]++;
                }
            }
            foreach (int count in spread.Values) h += count - 1;
            return h;
        }
    }
}
