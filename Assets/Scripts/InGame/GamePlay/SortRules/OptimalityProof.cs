using System;

namespace MythMerge.ChristmasSort
{
    [Serializable]
    public sealed class OptimalityProof
    {
        public string version = "PetOptimal-AStar-runs-hidden-barriers-2", status = "Pending", fingerprint, rulesVersion;
        public bool proven, referenceOnly = true;
        public int minimumTransfers = -1, minimumClicks = -1, lowerBound, typeRuns, sameTypeHiddenBarriers, concealedSingleRunTypes, visitedNodes;
        public string method, informationModel = "fixed-layout-full-information";
        public OptimalityProof Clone()
        {
            return (OptimalityProof)MemberwiseClone();
        }
    }
}
