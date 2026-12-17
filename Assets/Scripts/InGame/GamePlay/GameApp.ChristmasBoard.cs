using System;
using System.Collections.Generic;
using System.Linq;
using MythMerge.ChristmasSort;
using UnityEngine;

namespace MythMerge
{
    public partial class GameApp
    {
        private sealed class ChristmasPiece
        {
            public ChristmasTileView View;
            public PetCell Cell;
            public Vector3 RestWorldPosition;
            public readonly PetLiftTransition Lift = new PetLiftTransition();
            public float RevealElapsed = .28f;
            public bool Hidden;
            public int Endpoint;
        }

        private static readonly Color ChristmasHighlight = new Color(1f, .83f, .46f, 1f);
        private static readonly Color ChristmasFinishedColumn = new Color(.81f, 1f, .71f, 1f);
        private readonly List<ChristmasColumnView> christmasColumns = new List<ChristmasColumnView>();
        private readonly List<ChristmasSlotView> christmasSlots = new List<ChristmasSlotView>();
        private readonly Dictionary<int, ChristmasPiece> christmasPieces = new Dictionary<int, ChristmasPiece>();
        private int[] christmasTypeSprites;
        private float christmasPitch;
        private float christmasPieceSize;
        private float christmasCellStep;
        private float christmasBoardBase;

        private void BuildChristmasBoard()
        {
            var identities = PetAnimals.ResolveIds(christmasLevel, PetAnimals.AvailableIds);
            christmasTypeSprites = identities.Select(id => Array.IndexOf(PetAnimals.AvailableIds, id)).ToArray();

            float width = christmasGame.Board.rect.width;
            christmasPitch = width / christmasLevel.columns;
            christmasPieceSize = Mathf.Min(christmasPitch - 14f, 860f / christmasLevel.rows - 5f, 126f);
            christmasCellStep = 858f / christmasLevel.rows;
            float fullBoardBase = -280f;
            if (christmasLevel.rows <= 6)
            {
                christmasCellStep = Mathf.Min(145f, christmasCellStep);
                fullBoardBase = 120f - christmasLevel.rows * christmasCellStep / 2f;
                if (fullBoardBase + 20f + christmasLevel.rows * christmasCellStep + christmasPieceSize > 640f)
                {
                    christmasCellStep = Mathf.Min(christmasCellStep, 505f / (christmasLevel.rows * .5f + 1f));
                    christmasPieceSize = Mathf.Min(christmasPieceSize, christmasCellStep - 5f);
                    fullBoardBase = 120f - christmasLevel.rows * christmasCellStep / 2f;
                }
            }
            else
            {
                christmasCellStep = Mathf.Min(christmasCellStep, 905f / (christmasLevel.rows + 1f));
                christmasPieceSize = Mathf.Min(christmasPieceSize, christmasCellStep - 5f);
            }

            float height = ResizeChristmasBoard(fullBoardBase);
            for (int column = 0; column < christmasLevel.columns; column++)
            {
                int endpoint = column;
                var view = UnityEngine.Object.Instantiate(christmasGame.ColumnPrefab, christmasGame.Board, false);
                LayoutChristmasRect((RectTransform)view.transform,
                    new Vector2(ChristmasColumnX(column), 0f),
                    new Vector2(christmasPitch - 9f, height));
                view.Button.onClick.AddListener(() => TapChristmasEndpoint(endpoint));
                christmasColumns.Add(view);
            }

            for (int slot = 0; slot < christmasState.storage.Length; slot++)
            {
                int endpoint = christmasLevel.columns + slot;
                var view = UnityEngine.Object.Instantiate(christmasGame.SlotPrefab, christmasGame.Tray, false);
                LayoutChristmasRect((RectTransform)view.transform, new Vector2((slot - 2) * 157f, 0f), new Vector2(119f, 121f));
                view.Skin.sprite = christmasState.storageUnlocked[slot] ? view.OpenSprite : view.LockedSprite;
                view.Button.onClick.AddListener(() => TapChristmasEndpoint(endpoint));
                christmasSlots.Add(view);
            }

            BuildChristmasPieces();
        }

        private float ResizeChristmasBoard(float fullBoardBase)
        {
            const float cellBottomInset = 20f;
            const float bottomPadding = 30f;
            const float liftHeadroom = 72f;
            var frame = christmasGame.BoardFrame;
            var board = christmasGame.Board;
            float framePadding = board.offsetMin.y - board.offsetMax.y;
            float fullLaneHeight = frame.rect.height - frame.sizeDelta.y - framePadding;
            bool fitThreeRows = christmasLevel.rows == 3;
            float compactHeight = christmasLevel.rows * christmasCellStep;
            if (!fitThreeRows)
            {
                compactHeight += christmasPieceSize + bottomPadding + liftHeadroom;
            }
            float fullHeightWeight = Mathf.InverseLerp(7f, 10f, christmasLevel.rows);
            float height = Mathf.Lerp(Mathf.Min(compactHeight, fullLaneHeight), fullLaneHeight, fullHeightWeight);
            frame.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height + framePadding);
            board.ForceUpdateRectTransforms();

            float restingInset = fitThreeRows ? (christmasCellStep - christmasPieceSize) * .5f : bottomPadding;
            float compactBase = -height * .5f + restingInset - cellBottomInset;
            float authoredCenter = frame.localPosition.y + board.localPosition.y;
            christmasBoardBase = Mathf.Lerp(compactBase, fullBoardBase - authoredCenter, fullHeightWeight);
            return height;
        }

        private void BuildChristmasPieces()
        {
            for (int column = 0; column < christmasState.ColumnCount; column++)
            {
                var cells = christmasState.columns[column];
                for (int row = 0; row < cells.Count; row++)
                {
                    AddChristmasPiece(cells[row], column, row);
                }
            }

            for (int slot = 0; slot < christmasState.storage.Length; slot++)
            {
                var cell = christmasState.storage[slot];
                if (cell != null)
                {
                    AddChristmasPiece(cell, christmasState.ColumnCount + slot, 0);
                }
            }
        }

        private void AddChristmasPiece(PetCell cell, int endpoint, int row)
        {
            var view = UnityEngine.Object.Instantiate(christmasGame.TilePrefab, ChristmasPieceParent(endpoint), false);
            var piece = new ChristmasPiece { View = view, Cell = cell, Hidden = cell.hidden };
            UpdateChristmasPieceSprite(piece);
            PlaceChristmasPiece(piece, endpoint, row);
            christmasPieces.Add(cell.identity, piece);
        }

        private void PlaceChristmasPiece(ChristmasPiece piece, int endpoint, int row)
        {
            var rect = piece.View.Rect;
            rect.SetParent(ChristmasPieceParent(endpoint), false);
            LayoutChristmasRect(rect, Vector2.zero, Vector2.one * ChristmasPieceSize(endpoint));
            rect.position = ChristmasCellWorldPosition(endpoint, row);
            piece.RestWorldPosition = rect.position;
            piece.Endpoint = endpoint;
            piece.Lift.Reset();
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
        }

        private RectTransform ChristmasPieceParent(int endpoint)
        {
            return endpoint < christmasState.ColumnCount ? christmasColumns[endpoint].TileRoot : christmasSlots[endpoint - christmasState.ColumnCount].TileRoot;
        }

        private static void LayoutChristmasRect(RectTransform rect, Vector2 center, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = center;
            rect.sizeDelta = size;
        }

        private float ChristmasColumnX(int endpoint)
        {
            return (endpoint - (christmasLevel.columns - 1) / 2f) * christmasPitch;
        }

        private float ChristmasCellY(int row)
        {
            return christmasBoardBase + 20f + christmasPieceSize / 2f + row * christmasCellStep;
        }

        private Vector3 ChristmasCellWorldPosition(int endpoint, int row)
        {
            if (endpoint < christmasState.ColumnCount)
            {
                return christmasGame.Board.TransformPoint(new Vector3(ChristmasColumnX(endpoint), ChristmasCellY(row)));
            }

            return christmasSlots[endpoint - christmasState.ColumnCount].TileRoot.position;
        }

        private float ChristmasPieceSize(int endpoint)
        {
            return endpoint < christmasState.ColumnCount ? christmasPieceSize : 109f;
        }

        private void UpdateChristmasPieceSprite(ChristmasPiece piece)
        {
            int index = piece.Hidden ? PetAnimals.AvailableIds.Length : christmasTypeSprites[piece.Cell.type];
            piece.View.Icon.sprite = christmasGame.TileSprites[index];
        }

        private void EndChristmasBoard()
        {
            christmasSession++;
            christmasPlaying = false;
            christmasSearching = false;
            christmasVisibleHint = null;
            christmasHintRoute.Clear();
            christmasToastUntil = 0f;
            StopChristmasMoves();
            DestroyChristmasPieces();
            foreach (var column in christmasColumns)
            {
                DestroyChristmasInstance(column);
            }

            foreach (var slot in christmasSlots)
            {
                DestroyChristmasInstance(slot);
            }

            christmasColumns.Clear();
            christmasSlots.Clear();
            christmasInput = null;
            christmasState = null;
        }

        private void DestroyChristmasPieces()
        {
            foreach (var piece in christmasPieces.Values)
            {
                DestroyChristmasInstance(piece.View);
            }

            christmasPieces.Clear();
        }

        private static void DestroyChristmasInstance(Component view)
        {
            if (view != null)
            {
                view.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(view.gameObject);
            }
        }

        private void TapChristmasEndpoint(int endpoint)
        {
            if (!christmasPlaying || christmasSuspended || christmasSearching)
            {
                return;
            }

            var before = christmasState.Clone();
            var result = christmasInput.Click(endpoint);
            if (result.kind == PetInteractionKind.Transfer)
            {
                var move = result.task.Move;
                UpdateChristmasGuidesAfterMove(move);
                QueueChristmasMove(result.task, before);
                RefreshChristmasHud();
            }
            else if (result.kind == PetInteractionKind.Hold)
            {
                PlayChristmasLift();
            }
            else if (result.kind == PetInteractionKind.RulesPending)
            {
                int storage = endpoint - christmasState.ColumnCount;
                if (storage >= 0)
                {
                    ShowChristmasToast(christmasState.storageUnlocked[storage] ? "Only an empty tray slot can hold a piece." : "This tray slot is locked.");
                }
            }

            RefreshChristmasSelection();
        }

        private void CancelChristmasSelection()
        {
            if (christmasPlaying && !christmasSuspended && !christmasSearching)
            {
                christmasInput.ClickBlank();
                RefreshChristmasSelection();
            }
        }

        private void UpdateChristmasGuidesAfterMove(PetMove move)
        {
            if (christmasRouteIndex < christmasHintRoute.Count &&
                IsSameChristmasMove(move, christmasHintRoute[christmasRouteIndex]))
            {
                christmasRouteIndex++;
            }
            else
            {
                christmasHintRoute.Clear();
                christmasRouteIndex = 0;
            }

            if (ChristmasTutorialActive())
            {
                if (IsSameChristmasMove(move, christmasLevel.solution[christmasTutorialStep]))
                {
                    christmasTutorialStep++;
                }
                else
                {
                    christmasTeaching = false;
                }
            }

            christmasVisibleHint = null;
        }

        private static bool IsSameChristmasMove(PetMove move, PetMove expected)
        {
            return move.from == expected.from && move.to == expected.to;
        }

        private void RefreshChristmasSelection()
        {
            if (christmasInput == null)
            {
                return;
            }

            var selection = christmasInput.Selection;
            var guide = ChristmasTutorialActive() ? christmasLevel.solution[christmasTutorialStep] : christmasVisibleHint;
            int hintEndpoint = guide == null ? -1 : selection == null ? guide.from : guide.to;
            for (int i = 0; i < christmasColumns.Count; i++)
            {
                bool highlight = i == hintEndpoint || i == selection?.from;
                var graphic = christmasColumns[i].Button.targetGraphic;
                graphic.color = highlight ? ChristmasHighlight : christmasState.completed[i] ? ChristmasFinishedColumn : Color.white;
            }

            for (int i = 0; i < christmasSlots.Count; i++)
            {
                int endpoint = christmasState.ColumnCount + i;
                christmasSlots[i].Skin.color = endpoint == hintEndpoint || endpoint == selection?.from ? ChristmasHighlight : Color.white;
            }

            var lifted = selection == null ? new HashSet<int>() : new HashSet<int>(selection.cells.Select(cell => cell.identity));
            foreach (var pair in christmasPieces)
            {
                if (christmasInput.Moves.OwnsAnimal(pair.Key))
                {
                    continue;
                }

                var piece = pair.Value;
                bool held = lifted.Contains(pair.Key);
                float offset = 0f;
                if (held)
                {
                    offset = selection.from < christmasState.ColumnCount
                        ? (christmasLevel.rows - christmasState.columns[selection.from].Count + 1) * christmasCellStep
                        : ChristmasPieceSize(selection.from) * .35f;
                    piece.View.transform.SetAsLastSibling();
                }

                piece.Lift.Retarget(offset);
                piece.View.Icon.color = held ? ChristmasHighlight : Color.white;
            }

            if (christmasToastUntil != 0f)
            {
                return;
            }

            if (ChristmasTutorialActive() && guide != null)
            {
                bool reveals = selection == null && guide.from < christmasState.ColumnCount &&
                    christmasState.columns[guide.from].Any(cell => cell.hidden);
                christmasGame.ToastLabel.text = reveals
                    ? "Move the top piece to unwrap the mystery."
                    : selection == null ? "Tap the glowing column to lift its group." : "Tap the glowing destination.";
            }
            else
            {
                christmasGame.ToastLabel.text = selection == null ? string.Empty : $"{selection.count} LIFTED";
            }
        }

        private void StepChristmasLifts(float delta)
        {
            var worldUp = christmasGame.Board.TransformVector(Vector3.up);
            foreach (var pair in christmasPieces)
            {
                if (christmasInput.Moves.OwnsAnimal(pair.Key))
                {
                    continue;
                }

                var piece = pair.Value;
                piece.View.Rect.position = piece.RestWorldPosition + worldUp * piece.Lift.Step(delta);
                StepChristmasReveal(piece, delta);
            }
        }

        private void StepChristmasReveal(ChristmasPiece piece, float delta)
        {
            const float turn = .09f;
            const float duration = .28f;
            if (piece.RevealElapsed >= duration)
            {
                return;
            }

            piece.RevealElapsed = Mathf.Min(duration, piece.RevealElapsed + delta);
            float t = piece.RevealElapsed;
            if (t < turn)
            {
                float narrow = t / turn;
                piece.View.Icon.rectTransform.localScale = new Vector3(Mathf.Lerp(1f, .08f, narrow * narrow), 1f + .035f * narrow, 1f);
                return;
            }

            if (piece.Hidden)
            {
                piece.Hidden = false;
                UpdateChristmasPieceSprite(piece);
            }

            float open = (t - turn) / (duration - turn);
            float pulse = Mathf.Sin(Mathf.PI * open);
            float width = Mathf.Lerp(.08f, 1f, 1f - Mathf.Pow(1f - open, 3f)) + .10f * pulse;
            piece.View.Icon.rectTransform.localScale = new Vector3(width, 1f + .035f * (1f - open), 1f);
        }
    }
}

