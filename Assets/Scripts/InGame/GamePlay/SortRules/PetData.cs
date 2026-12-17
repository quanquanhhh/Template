using System;
using System.Collections.Generic;
using System.Linq;

namespace MythMerge.ChristmasSort
{
    [Serializable]
    public sealed class PetCell
    {
        // Runtime identity survives snapshots and transfers; never derived from a slot.
        private static int nextIdentity;
        [NonSerialized] public int identity = System.Threading.Interlocked.Increment(ref nextIdentity);
        public int type = -1;
        public bool hidden;
        public PetCell()
        {
        }
        public PetCell(int type, bool hidden = false)
        {
            this.type = type;
            this.hidden = hidden;
        }
        public PetCell Clone()
        {
            return (PetCell)MemberwiseClone();
        }
    }

    [Serializable]
    public sealed class PetMove
    {
        public int from, to, count, heldCount, actualCount;
        // Actual transferred top-N start, not a clicked row. Legacy count is not a hold size.
        public int sourceIndex = -1;
        public PetMove()
        {
        }
        public PetMove(int from, int to, int count = 0, int sourceIndex = -1, int heldCount = 0, int actualCount = 0)
        {
            this.from = from;
            this.to = to;
            this.count = count;
            this.sourceIndex = sourceIndex;
            this.heldCount = heldCount;
            this.actualCount = actualCount;
        }
        public PetMove Clone()
        {
            return new PetMove(from, to, count, sourceIndex, heldCount, actualCount);
        }
        public override string ToString()
        {
            return from + " > " + to + " (hold " + heldCount + ", transfer " + actualCount + ", start " + sourceIndex + ")";
        }
    }

    // These values are an explicit, unconfirmed playable proposal, never evidence of the video rules.
    [Serializable]
    public sealed class RuleProfile
    {
        public const string MovementVersion = "preview-v5-confirmed-transfers";
        public string version = MovementVersion;
        public string movementVersion = MovementVersion;
        public bool confirmed;
        public RuleDecision emptyColumnTransfer = RuleDecision.Allowed;
        public bool lockCompleted;
        public bool allowHiddenPick;
        public bool revealTopOnInitialize;
        public bool revealExposedSameType;
        public bool goalAllTypesFullAndStorageEmpty;
        public bool timeoutFails;
        public bool undoUnlimited;
        public bool videoEntryEnabled;
        public bool storageUnlockEnabled;
        public string shufflePolicy = "disabled-pending-confirmation";
        public string confirmationNote;

        public static RuleProfile Preview()
        {
            return new RuleProfile {
                version = MovementVersion, movementVersion = MovementVersion, confirmed = false,
                emptyColumnTransfer = RuleDecision.Allowed,
                lockCompleted = true, allowHiddenPick = false, revealTopOnInitialize = false,
                revealExposedSameType = false, goalAllTypesFullAndStorageEmpty = true,
                timeoutFails = false, undoUnlimited = false, videoEntryEnabled = false,
                storageUnlockEnabled = false, shufflePolicy = "disabled-pending-confirmation",
                confirmationNote = ""
            };
        }
        public RuleProfile Clone()
        {
            return (RuleProfile)MemberwiseClone();
        }
    }

    [Serializable]
    public sealed class ScoreWeights
    {
        public string version = "V1";
        public int mixed = 1, spread = 1, cross = 1, hidden = 1;
        public ScoreWeights Clone()
        {
            return (ScoreWeights)MemberwiseClone();
        }
    }

    [Serializable]
    public sealed class DifficultyScore
    {
        // Legacy V1 diagnostics are retained for readers of old JSON; V2 never sums these.
        public int mixed, spread, cross, hidden;
        public int total = -1;
        public string version = "DifficultyV2";
        public string algorithmVersion = "DifficultyV2-1.0.0";
        public string strategyVersion = "PetSolver-weighted-best-first-lexicographic-v2";
        public string fingerprint, rulesVersion, movementVersion, analysisStatus = "QuickOnly", spaceStatus = "Pending", riskStatus = "Pending", initialSolvability = "Pending";
        public double arrangementScore, unknownScore, spaceScore = -1, riskScore = -1, rawTotal = -1, knownScore;
        public double arrangementCoefficient, unknownCoefficient, spaceCoefficient = -1, riskCoefficient = -1, hiddenRatio, hiddenEntropy;
        public int groups, totalPets, types, hiddenCells, unlockedStorage, minStorage = -1, riskActions, riskDeadEnds, riskUnknown, riskStatesChecked;
        public bool arrangementComplete, unknownComplete, spaceComplete, riskComplete, complete, referenceOnly = true, initialSolvable;
        public int[] hiddenTypeCounts = new int[0];
        public DifficultyAnalysisParameters analysisParameters = new DifficultyAnalysisParameters();
        public List<StorageProof> storageProofs = new List<StorageProof>();
        public List<RiskBranchProof> riskProofs = new List<RiskBranchProof>();
        public List<PetMove> referenceSolution = new List<PetMove>();
        public DifficultyScore Clone()
        {
            var copy = (DifficultyScore)MemberwiseClone();
            copy.hiddenTypeCounts = hiddenTypeCounts == null ? null : (int[])hiddenTypeCounts.Clone();
            copy.analysisParameters = analysisParameters == null ? new DifficultyAnalysisParameters() : analysisParameters.Clone();
            copy.storageProofs = storageProofs == null ? new List<StorageProof>() : storageProofs.Select(x => x.Clone()).ToList();
            copy.riskProofs = riskProofs == null ? new List<RiskBranchProof>() : riskProofs.Select(x => x.Clone()).ToList();
            copy.referenceSolution = referenceSolution == null ? new List<PetMove>() : referenceSolution.Select(x => x.Clone()).ToList();
            return copy;
        }
    }

    [Serializable]
    public sealed class ValidationResult
    {
        public string status = "Pending", message = "待验证", fingerprint, rulesVersion, movementVersion;
        public bool replayPassed, transferReplayPassed, interactionReplayPassed, formal;
        public int steps, confirmedSteps, peakStorage, visitedNodes;
        public List<PetMove> solution = new List<PetMove>();
        public List<UnresolvedStep> unresolvedSteps = new List<UnresolvedStep>();
        public ValidationResult Clone()
        {
            var copy = (ValidationResult)MemberwiseClone();
            copy.solution = solution == null ? new List<PetMove>() : solution.Select(x => x.Clone()).ToList();
            copy.unresolvedSteps = unresolvedSteps == null ? new List<UnresolvedStep>() : unresolvedSteps.Select(x => x.Clone()).ToList();
            return copy;
        }
    }

    [Serializable]
    public sealed class PetLevel
    {
        public int id = 1, rows = 4, columns = 4, storageSlots = 5, seconds = 180;
        public bool[] storageUnlocked = { true, true, true, false, false };
        public string migrationNote;
        public int targetDifficulty = 10, seed = 12345;
        public int legacyV1Difficulty = -1;
        public PetTransferTiming transferTiming = new PetTransferTiming();
        public GenerationParameters generationParameters;
        public string title = "萌宠归家";
        public bool tutorial;
        // Column-major, row 0 at bottom. Empty cells have type -1 and hidden=false.
        public List<PetCell> cells = new List<PetCell>();
        public List<string> fixedAnimalIds = new List<string>();
        public RuleProfile rules = RuleProfile.Preview();
        public ScoreWeights weights = new ScoreWeights();
        public DifficultyScore score = new DifficultyScore();
        public List<PetMove> solution = new List<PetMove>();
        public ValidationResult validation = new ValidationResult();
        public OptimalityProof optimality = new OptimalityProof();
        public PetLevel Clone()
        {
            var copy = (PetLevel)MemberwiseClone();
            copy.cells = cells == null ? new List<PetCell>() : cells.Select(x => x == null ? new PetCell() : x.Clone()).ToList();
            copy.fixedAnimalIds = fixedAnimalIds == null ? new List<string>() : new List<string>(fixedAnimalIds);
            copy.storageUnlocked = storageUnlocked == null ? null : (bool[])storageUnlocked.Clone();
            copy.transferTiming = transferTiming == null ? new PetTransferTiming() : transferTiming.Clone();
            copy.generationParameters = generationParameters == null ? null : generationParameters.Clone();
            copy.rules = rules == null ? null : rules.Clone();
            copy.weights = weights == null ? new ScoreWeights() : weights.Clone();
            copy.score = score == null ? new DifficultyScore() : score.Clone();
            copy.solution = solution == null ? new List<PetMove>() : solution.Select(x => x.Clone()).ToList();
            copy.validation = validation == null ? new ValidationResult() : validation.Clone();
            copy.optimality = optimality == null ? new OptimalityProof() : optimality.Clone();
            return copy;
        }
    }

    [Serializable]
    public sealed class PetState
    {
        public int rows, moves;
        public List<List<PetCell>> columns = new List<List<PetCell>>();
        public PetCell[] storage;
        public bool[] storageUnlocked;
        public bool[] completed;
        public RuleProfile rules;
        public int ColumnCount { get { return columns.Count; } }
        public PetState Clone()
        {
            return new PetState { rows = rows, moves = moves, rules = rules.Clone(),
                columns = columns.Select(c => c.Select(x => x.Clone()).ToList()).ToList(),
                storage = storage.Select(x => x == null ? null : x.Clone()).ToArray(),
                storageUnlocked = storageUnlocked == null ? null : (bool[])storageUnlocked.Clone(),
                completed = (bool[])completed.Clone() };
        }
    }

    public sealed class MoveResult
    {
        public bool success;
        public string reason;
        public int count, type, sourceIndex, heldCount;
        public List<PetCell> cells = new List<PetCell>();
        public List<PetCell> returnedCells = new List<PetCell>();
        public List<int> newlyCompleted = new List<int>();
        public List<int> revealedColumns = new List<int>();
    }

    public sealed class PetSelection
    {
        public int from, sourceIndex, count, type;
        public string stateStamp;
        // Snapshot in the same bottom-to-top order used by the runtime state.
        public List<PetCell> cells = new List<PetCell>();
        public PetSelection Clone()
        {
            return new PetSelection { from = from, sourceIndex = sourceIndex, count = count, type = type, stateStamp = stateStamp, cells = cells.Select(x => x.Clone()).ToList() };
        }
    }

    public enum RuleDecision { Unspecified, Allowed, Forbidden }
    public enum TransferStatus { Allowed, Rejected, RulesPending }
    public enum PetInteractionKind { Hold, Transfer, ReturnThenSwitch, Cancel, RulesPending, NoSelection, Ignored, RejectedReturn }

    public sealed class TransferPreview
    {
        public TransferStatus status;
        public string reason, unresolvedRule;
        public bool interactionConfirmed = true;
        public PetSelection selection;
        public int actualCount, sourceIndex;
        public List<PetCell> actualCells = new List<PetCell>();
        public List<PetCell> returnedCells = new List<PetCell>();
        public bool allowed { get { return status == TransferStatus.Allowed; } }
    }

    public sealed class PetInteractionResult
    {
        public PetInteractionKind kind;
        public string reason;
        public PetSelection previousSelection, nextSelection;
        public TransferPreview preview;
        public MoveResult moveResult;
        public PetMoveTask task;
    }

    [Serializable]
    public sealed class UnresolvedStep
    {
        public int step; // One-based.
        public string rule, message;
        public PetMove move;
        public UnresolvedStep Clone()
        {
            return new UnresolvedStep { step = step, rule = rule, message = message, move = move == null ? null : move.Clone() };
        }
    }

    [Serializable]
    public sealed class DifficultyAnalysisParameters
    {
        public int maxNodes = 100000, milliseconds = 10000, riskPrefixStates = 8;
        public string strategyVersion = "PetSolver-weighted-best-first-lexicographic-v2";
        public DifficultyAnalysisParameters Clone()
        {
            return (DifficultyAnalysisParameters)MemberwiseClone();
        }
    }

    [Serializable]
    public sealed class StorageProof
    {
        public int available, visitedNodes;
        public string status, message;
        public bool solved, exhausted;
        public int[] allowedSlots = new int[0];
        public List<PetMove> solution = new List<PetMove>();
        public StorageProof Clone()
        {
            var c = (StorageProof)MemberwiseClone();
            c.allowedSlots = allowedSlots == null ? null : (int[])allowedSlots.Clone();
            c.solution = solution == null ? new List<PetMove>() : solution.Select(x => x.Clone()).ToList();
            return c;
        }
    }

    [Serializable]
    public sealed class RiskBranchProof
    {
        public int stateIndex, visitedNodes;
        public string stateFingerprint, status, message;
        public PetMove move;
        public RiskBranchProof Clone()
        {
            var c = (RiskBranchProof)MemberwiseClone();
            c.move = move == null ? null : move.Clone();
            return c;
        }
    }

    public enum HiddenPlanMode { FixedPositions, FixedCount, Automatic }

    [Serializable]
    public sealed class HiddenPlan
    {
        public HiddenPlanMode mode = HiddenPlanMode.FixedPositions;
        public int fixedCount, minCount, maxCount;
        public List<int> fixedPositions = new List<int>();
        public HiddenPlan Clone()
        {
            var c = (HiddenPlan)MemberwiseClone();
            c.fixedPositions = fixedPositions == null ? new List<int>() : new List<int>(fixedPositions);
            return c;
        }
    }

    [Serializable]
    public sealed class GenerationParameters
    {
        public string algorithmVersion = "PetGenerator-DifficultyV2-1.0.0";
        public int seed, targetDifficulty, beamWidth = 64, attemptsPerCandidate = 16, maxRounds = 200;
        public int analysisMaxNodes = 100000, analysisMilliseconds = 10000;
        public int maxFullAnalyses = 64;
        public HiddenPlan hiddenPlan = new HiddenPlan();
        public GenerationParameters Clone()
        {
            var c = (GenerationParameters)MemberwiseClone();
            c.hiddenPlan = hiddenPlan == null ? null : hiddenPlan.Clone();
            return c;
        }
    }
}
