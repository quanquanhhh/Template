namespace MythMerge.ChristmasSort
{
    // Selection is a visual reservation only. PetState remains the sole owner of every pet.
    public sealed class PetInteraction
    {
        private readonly PetState state;
        private PetSelection selection;
        private readonly bool deferredPresentation;
        public PetMoveLedger Moves { get; private set; }
        public PetSelection Selection { get { return selection == null ? null : selection.Clone(); } }

        // Offline solvers/replays settle immediately; the live game explicitly defers
        // settlement until its presenter finishes. Both use the same committed data.
        public PetInteraction(PetState state, bool deferredPresentation = false)
        {
            this.state = state; this.deferredPresentation = deferredPresentation; Moves = new PetMoveLedger(state);
        }

        public PetInteractionResult Click(int endpoint)
        {
            var result = new PetInteractionResult { previousSelection = Selection };
            if (state == null || endpoint < 0 || endpoint >= state.ColumnCount + state.storage.Length)
            {
                result.kind = PetInteractionKind.NoSelection; result.reason = "点击位置无效。"; result.nextSelection = Selection; return result;
            }
            // Outgoing sources never react, including when another group is selected.
            // Receivers are blocked only for pickup; they remain valid destinations.
            if (Moves.IsOutgoing(endpoint) || (selection == null && Moves.IsReceiving(endpoint)))
            {
                result.kind = PetInteractionKind.Ignored; result.nextSelection = Selection; return result;
            }
            if (selection == null)
            {
                if (endpoint >= state.ColumnCount)
                {
                    int slot = endpoint - state.ColumnCount;
                    if (!state.storageUnlocked[slot])
                    {
                        result.kind = PetInteractionKind.RulesPending; result.reason = "暂存格尚未解锁。"; return result;
                    }
                }
                string reason; PetSelection next;
                if (PetRules.TryGetTopSelection(state, endpoint, out next, out reason))
                {
                    selection = next;
                    result.kind = PetInteractionKind.Hold;
                }
                else { result.kind = PetInteractionKind.NoSelection; result.reason = reason; }
                result.nextSelection = Selection; return result;
            }
            // A second click on the held source is a visual cancel, never a transfer
            // or a fall-through into selecting the column again.
            if (endpoint < state.ColumnCount && endpoint == selection.from)
                return ClickBlank();
            if (!PetMoveLedger.MatchesSelection(state, selection))
            {
                selection = null; result.kind = PetInteractionKind.RejectedReturn; result.reason = "选中的动物已改变，请重新选择。"; return result;
            }
            // A full receiver still cannot become a source. A settled full column,
            // however, follows the normal rejected-transfer selection switch below.
            // Accepted flights and queued animals are already counted in State.
            if (endpoint < state.ColumnCount && Moves.IsReceiving(endpoint) && state.columns[endpoint].Count >= state.rows)
            {
                selection = null; result.kind = PetInteractionKind.RejectedReturn; result.reason = "已满"; return result;
            }
            var preview = PetRules.PreviewTransfer(state, selection.from, endpoint); result.preview = preview;
            if (preview.status == TransferStatus.RulesPending || !preview.interactionConfirmed)
            {
                result.kind = PetInteractionKind.RulesPending; result.reason = preview.reason; result.nextSelection = Selection; return result;
            }
            if (preview.allowed)
            {
                PetMoveTask task; TransferPreview acceptedPreview; string reason;
                if (Moves.Accept(selection, endpoint, out task, out acceptedPreview, out reason))
                {
                    result.kind = PetInteractionKind.Transfer; result.moveResult = task.Result; result.task = task;
                    result.preview = acceptedPreview; selection = null;
                    if (!deferredPresentation)
                    {
                        Moves.TryStart(task, out reason);
                        Moves.Complete(task);
                    }
                } else { result.kind = PetInteractionKind.RulesPending; result.reason = reason; }
                result.nextSelection = Selection; return result;
            }
            // Receiving columns cannot become a source even when this transfer is rejected.
            if (Moves.IsReceiving(endpoint))
            {
                selection = null; result.kind = PetInteractionKind.RejectedReturn;
                result.reason = preview.reason; return result;
            }
            if (endpoint < state.ColumnCount)
            {
                PetSelection next; string reason;
                selection = PetRules.TryGetTopSelection(state, endpoint, out next, out reason) ? next : null;
                result.kind = PetInteractionKind.ReturnThenSwitch; result.reason = preview.reason; result.nextSelection = Selection; return result;
            }
            result.kind = PetInteractionKind.RulesPending; result.reason = preview.reason; result.nextSelection = Selection; return result;
        }

        public PetInteractionResult ClickBlank()
        {
            var result = new PetInteractionResult { kind = PetInteractionKind.Cancel, previousSelection = Selection };
            selection = null; return result;
        }
    }
}
