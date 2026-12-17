using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MythMerge.ChristmasSort;
using MythMerge.LauncherEngine;
using UnityEngine;

namespace MythMerge
{
    public partial class GameApp
    {
        private sealed class ChristmasMoveVisual
        {
            public PetMoveTask Task;
            public PetState Before;
            public readonly List<ChristmasPiece> Pieces = new List<ChristmasPiece>();
            public Coroutine Coroutine;
        }

        private readonly Dictionary<int, ChristmasMoveVisual> christmasMoves = new Dictionary<int, ChristmasMoveVisual>();

        private void QueueChristmasMove(PetMoveTask task, PetState before)
        {
            var visual = new ChristmasMoveVisual { Task = task, Before = before };
            foreach (var cell in task.Result.cells)
            {
                if (!christmasPieces.TryGetValue(cell.identity, out var piece))
                {
                    RecoverChristmasMoves();
                    return;
                }

                visual.Pieces.Add(piece);
            }

            christmasMoves.Add(task.Id, visual);
            PumpChristmasMoves();
        }

        private void PumpChristmasMoves()
        {
            foreach (var task in christmasInput.Moves.Pending.ToArray())
            {
                if (!christmasInput.Moves.TryStart(task, out var reason))
                {
                    if (reason != null)
                    {
                        Debug.LogWarning(reason);
                        RecoverChristmasMoves();
                        return;
                    }

                    continue;
                }

                var visual = christmasMoves[task.Id];
                visual.Coroutine = Utility.Unity.StartCoroutine(RunChristmasMove(visual));
            }
        }

        private IEnumerator RunChristmasMove(ChristmasMoveVisual visual)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(AnimateChristmasMove(visual));
            while (stack.Count != 0)
            {
                if (ChristmasVisualDelta() <= 0)
                {
                    yield return null;
                    continue;
                }

                var iterator = stack.Peek();
                Exception failure = null;
                bool next = false;
                object current = null;
                try
                {
                    next = iterator.MoveNext();
                    if (next)
                    {
                        current = iterator.Current;
                    }
                }
                catch (Exception error)
                {
                    failure = error;
                }

                if (failure != null)
                {
                    Debug.LogException(failure);
                    RecoverChristmasMoves(visual);
                    yield break;
                }

                if (!next)
                {
                    stack.Pop();
                }
                else if (current is IEnumerator nested)
                {
                    stack.Push(nested);
                }
                else
                {
                    yield return current;
                }
            }

            FinishChristmasMove(visual);
        }

        private IEnumerator AnimateChristmasMove(ChristmasMoveVisual visual)
        {
            var task = visual.Task;
            var move = task.Move;
            var start = new List<Vector3>(task.Result.count);
            var destination = new List<Vector3>(task.Result.count);
            for (int i = 0; i < visual.Pieces.Count; i++)
            {
                var piece = visual.Pieces[i];
                var rect = piece.View.Rect;
                start.Add(rect.position);
                destination.Add(ChristmasCellWorldPosition(move.to, task.DestinationStart + i));
                piece.Lift.Reset();
                piece.RevealElapsed = .28f;
                piece.Hidden = false;
                UpdateChristmasPieceSprite(piece);
                piece.View.Icon.color = Color.white;
                piece.View.Icon.rectTransform.localScale = Vector3.one;
                rect.SetParent(christmasGame.Effects, true);
                rect.SetAsLastSibling();
            }

            if (move.from < christmasState.ColumnCount && move.to < christmasState.ColumnCount)
            {
                yield return AnimateChristmasColumnStream(move, visual.Before, start, visual.Pieces, destination);
            }
            else
            {
                yield return AnimateChristmasTrayStream(visual, start[0], destination[0]);
            }

            for (int i = 0; i < visual.Pieces.Count; i++)
            {
                PlaceChristmasPiece(visual.Pieces[i], move.to, task.DestinationStart + i);
            }

            for (float elapsed = 0f; elapsed < .14f; elapsed += ChristmasVisualDelta())
            {
                float t = elapsed / .14f;
                float impact = Mathf.Sin(Mathf.PI * t) * (1f - t);
                foreach (var piece in visual.Pieces)
                {
                    piece.View.Rect.localScale = new Vector3(1f + .12f * impact, 1f - .16f * impact, 1f);
                }

                yield return null;
            }

            foreach (var piece in visual.Pieces)
            {
                piece.View.Rect.localScale = Vector3.one;
            }
        }

        private IEnumerator AnimateChristmasTrayStream(ChristmasMoveVisual visual, Vector3 start, Vector3 destination)
        {
            var timing = christmasLevel.transferTiming;
            var effects = christmasGame.Effects;
            Vector2 exit = effects.InverseTransformPoint(start);
            Vector2 landing = effects.InverseTransformPoint(destination);
            float feed = visual.Task.Move.from < christmasState.ColumnCount ? 0f : Mathf.Max(.02f, timing.feedDuration);
            float jump = Mathf.Max(.08f, timing.jumpDuration);
            var piece = visual.Pieces[0].View.Rect;
            bool launched = false;
            for (float elapsed = 0f; elapsed < feed + jump; elapsed += ChristmasVisualDelta())
            {
                if (elapsed >= feed)
                {
                    if (!launched)
                    {
                        launched = true;
                        PlayChristmasLift();
                    }

                    float t = Mathf.Clamp01((elapsed - feed) / jump);
                    float arc = Mathf.Sin(t * Mathf.PI);
                    Vector2 point = Vector2.Lerp(exit, landing, t);
                    point.y += arc * Mathf.Max(0f, timing.arcHeight);
                    piece.anchoredPosition = point;
                    piece.localRotation = Quaternion.Euler(0f, 0f, arc * -Mathf.Sign(landing.x - exit.x) * 9f);
                }

                yield return null;
            }

            piece.anchoredPosition = landing;
            PlayChristmasLand();
        }

        private void FinishChristmasMove(ChristmasMoveVisual visual)
        {
            var task = visual.Task;
            christmasInput.Moves.Complete(task);
            christmasMoves.Remove(task.Id);
            RefreshChristmasEndpoint(task.Move.from, false);
            RefreshChristmasEndpoint(task.Move.to, task.Result.newlyCompleted.Contains(task.Move.to));
            RefreshChristmasHud();
            RefreshChristmasSelection();
            PumpChristmasMoves();
            CheckChristmasGoal();
        }

        private void RefreshChristmasEndpoint(int endpoint, bool newlyComplete)
        {
            if (endpoint >= christmasState.ColumnCount || !christmasInput.Moves.CanSelect(endpoint))
            {
                return;
            }

            foreach (var cell in christmasState.columns[endpoint])
            {
                var piece = christmasPieces[cell.identity];
                if (!cell.hidden && piece.Hidden)
                {
                    piece.RevealElapsed = 0f;
                }
            }

            if (newlyComplete)
            {
                PlayChristmasComplete();
            }
        }

        private void CheckChristmasGoal()
        {
            if (!christmasPlaying || christmasInput.Moves.HasPending)
            {
                return;
            }

            if (PetRules.IsGoal(christmasState))
            {
                ShowChristmasResult(true);
            }
            else if (PetRules.LegalMoves(christmasState).Count == 0)
            {
                ShowChristmasToast("No moves left. Restart to try again.");
            }
        }

        private void RecoverChristmasMoves(ChristmasMoveVisual current = null)
        {
            foreach (var visual in christmasMoves.Values)
            {
                if (visual != current && visual.Coroutine != null)
                {
                    Utility.Unity.StopCoroutine(visual.Coroutine);
                }
            }

            christmasMoves.Clear();
            christmasInput.Moves.SettlePresentation();
            DestroyChristmasPieces();
            BuildChristmasPieces();
            RefreshChristmasSelection();
            CheckChristmasGoal();
        }

        private void StopChristmasMoves()
        {
            foreach (var visual in christmasMoves.Values)
            {
                if (visual.Coroutine != null)
                {
                    Utility.Unity.StopCoroutine(visual.Coroutine);
                }
            }

            christmasMoves.Clear();
        }

        private float ChristmasVisualDelta()
        {
            return !christmasPlaying || christmasSuspended || Time.frameCount == christmasResumedFrame ? 0f : Mathf.Min(Time.unscaledDeltaTime, .05f);
        }


        private IEnumerator AnimateChristmasColumnStream(PetMove move, PetState before, List<Vector3> starts,
            List<ChristmasPiece> waiting, List<Vector3> landingPositions)
        {
            if (waiting.Count == 0) yield break;
            // Snapshot everything before the first yield. Inspector/debug edits
            // cannot reshape or retime the train already in flight.
            var timing = christmasLevel.transferTiming.Clone();
            var effects = christmasGame.Effects;
            int count = waiting.Count;
            var initial = new Vector2[count];
            var destinations = new Vector2[count];
            float petSizeInPathCoordinates = 0;
            for (int n = 0; n < count; n++)
            {
                // All positions, sizes, distances and speeds use the same effects
                // parent coordinates. Canvas/SafeFrame scaling is inherited once.
                initial[n] = effects.InverseTransformPoint(starts[n]);
                destinations[n] = effects.InverseTransformPoint(landingPositions[n]);
                // Measure the displayed pet in the very same parent coordinates
                // as the path. The world/local transforms cancel Canvas scaling.
                Vector3 petHeight = effects.InverseTransformVector(waiting[n].View.Rect.TransformVector(
                    Vector3.up * waiting[n].View.Rect.rect.height));
                petSizeInPathCoordinates = Mathf.Max(petSizeInPathCoordinates, petHeight.magnitude);
            }
            float spacing = Mathf.Max(.001f, petSizeInPathCoordinates + Mathf.Max(0, timing.petSpacing));
            float trainLength = (count - 1) * spacing;
            float targetSpan = destinations[count - 1].y - destinations[0].y;
            float horizontalDistance = Mathf.Abs(destinations[0].x - initial[0].x);
            float near = Mathf.Max(0, timing.nearDistance);
            float far = Mathf.Max(near + .001f, timing.farDistance);
            float distanceRatio = Mathf.Clamp01((horizontalDistance - near) / (far - near));
            float minSpeed = Mathf.Max(.001f, timing.minBaseSpeed);
            float referenceBaseSpeed = Mathf.Lerp(minSpeed, Mathf.Max(minSpeed, timing.maxBaseSpeed), distanceRatio);
            float unitScale = petSizeInPathCoordinates / Mathf.Max(.001f, timing.referencePetSize);
            // Convert reference-size speed once. Do not multiply Canvas.scaleFactor
            // or apply this conversion to the path geometry or jump height.
            float pathBaseSpeed = referenceBaseSpeed * unitScale;
            // waiting contains only the pets actually transferred, including a
            // partial transfer. These are shared speed factors, never durations.
            float countT = Mathf.Clamp01((count - 1f) / 4f);
            float countSpeedMultiplier = Mathf.Lerp(Mathf.Max(.001f, timing.singlePetSpeedMultiplier),
                Mathf.Max(.001f, timing.multiPetSpeedMultiplier), countT);
            float overallSpeedMultiplier = Mathf.Max(.001f, timing.overallSpeedMultiplier);
            float radius = Mathf.Min(Mathf.Max(.001f, timing.turnRadius), horizontalDistance * .5f);

            // The flight gap is independent of the grid pitch. Reconcile the two
            // with shared formation blends ONLY on straight vertical segments;
            // the complete crossing uses exactly AtDistance(s - n * spacing).
            float sourceAdjustment = 0, targetAdjustment = 0;
            float sourceReverseAdjustment = 0, targetReverseAdjustment = 0;
            for (int n = 0; n < count; n++)
            {
                float sourceOffset = initial[n].y - (initial[0].y - n * spacing);
                float targetOffset = destinations[n].y - (destinations[0].y + n * spacing);
                sourceAdjustment = Mathf.Max(sourceAdjustment, Mathf.Abs(sourceOffset));
                targetAdjustment = Mathf.Max(targetAdjustment, Mathf.Abs(targetOffset));
                sourceReverseAdjustment = Mathf.Max(sourceReverseAdjustment, sourceOffset);
                targetReverseAdjustment = Mathf.Max(targetReverseAdjustment, targetOffset);
            }
            // Only offsets opposing travel require extra straight-line length.
            // A nominal formation/braking distance must not force a higher arc,
            // particularly for a single pet, which needs no formation change.
            float curveSlope = 1.5f * Mathf.Clamp(timing.transitionCurvePower, 1, 4);
            float requiredSourceFormation = sourceAdjustment > .001f
                ? Mathf.Max(.001f, sourceReverseAdjustment * curveSlope) : 0;
            float requiredTargetFormation = targetAdjustment > .001f
                ? Mathf.Max(.001f, targetReverseAdjustment * curveSlope) : 0;
            // initial already includes the selection lift. Add the extra jump
            // exactly once, then take the maximum with real obstacle clearance.
            float crossingY = initial[0].y + Mathf.Max(0, timing.jumpHeight);
            for (int c = Mathf.Min(move.from, move.to); c <= Mathf.Max(move.from, move.to); c++)
            {
                // The transferred pets are the moving train, not stationary
                // obstacles to clear again above the already-lifted source.
                int obstacleCount = before.columns[c].Count - (c == move.from ? count : 0);
                if (obstacleCount > 0)
                {
                    var top = ChristmasCellWorldPosition(c, obstacleCount - 1);
                    crossingY = Mathf.Max(crossingY, effects.InverseTransformPoint(top).y + petSizeInPathCoordinates
                        + Mathf.Max(0, timing.obstacleClearance) + radius);
                }
            }
            // A cannot finish while the tail is on a bend. Leave enough straight
            // descent for the train and the necessary grid-spacing blend only.
            // Braking already adapts to the available descent in SharedSpeed.
            float minimumDown = Mathf.Max(trainLength + requiredTargetFormation, targetSpan);
            var path = new PetTransferPath(initial[0], destinations[0], crossingY, radius,
                minimumDown, requiredSourceFormation);
            float sourceFormation = Mathf.Max(.001f, Mathf.Min(path.UpLength,
                Mathf.Max(.001f, timing.formationDistance, requiredSourceFormation)));
            float targetFormation = Mathf.Max(.001f, Mathf.Min(path.DownLength - trainLength,
                Mathf.Max(.001f, timing.formationDistance, requiredTargetFormation)));

            PlayChristmasLift();
            float s = 0;
            while (s < path.Length)
            {
                float delta = ChristmasVisualDelta();
                // Small integration steps keep the shared speed transitions stable
                // across frame rates. No per-pet clock, easing or launch delay.
                float stepTime = delta;
                while (stepTime > 0 && s < path.Length)
                {
                    float dt = Mathf.Min(stepTime, 1f / 120f);
                    float finalSpeed = path.SharedSpeed(s, pathBaseSpeed, distanceRatio, timing)
                        * overallSpeedMultiplier * countSpeedMultiplier;
                    s = Mathf.Min(path.Length, s + finalSpeed * dt);
                    stepTime -= dt;
                }
                float sourceBlend = sourceAdjustment > .001f
                    ? 1 - PetTransferPath.Transition(s / sourceFormation, timing.transitionCurvePower) : 0;
                float targetBlend = targetAdjustment > .001f
                    ? PetTransferPath.Transition((s - (path.Length - targetFormation)) /
                        targetFormation, timing.transitionCurvePower) : 0;
                for (int n = 0; n < count; n++)
                {
                    var fly = waiting[n].View.Rect;
                    float petDistance = s - n * spacing;
                    Vector2 point = path.AtDistance(petDistance);
                    point += (initial[n] - path.AtDistance(-n * spacing)) * sourceBlend;
                    point += (destinations[n] - path.AtDistance(path.Length - n * spacing)) * targetBlend;
                    fly.anchoredPosition = point;
                    fly.localRotation = Quaternion.identity;
                }
                if (s < path.Length) yield return null;
            }
            PlayChristmasLand();
        }

    }
}
