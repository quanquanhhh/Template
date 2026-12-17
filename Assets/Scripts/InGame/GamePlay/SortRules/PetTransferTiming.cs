using System;

namespace MythMerge.ChristmasSort
{
    [Serializable]
    public sealed class PetTransferTiming
    {
        // Legacy storage/editor-preview timing. Column streams do not use these clocks.
        public float launchInterval = .065f;
        public float jumpDuration = .42f;
        public float followInterval = .10f;
        public float feedDuration = .12f;
        public float arcHeight = 160f;

        // Column geometry uses the path parent's UI logical coordinates.
        // Only base speed is calibrated against referencePetSize and converted
        // to path units/second; geometry (including jumpHeight) is not rescaled.
        public float jumpHeight = 65f;
        public float referencePetSize = 34f;
        public float minBaseSpeed = 420f;
        public float maxBaseSpeed = 540f;
        public float overallSpeedMultiplier = 1f;
        // Based on the actual transferred count, not the selected group size.
        // Interpolate from one to five pets, then hold the five-pet multiplier.
        public float singlePetSpeedMultiplier = 1.06f;
        public float multiPetSpeedMultiplier = .97f;
        // Fixed calibration: 980-wide standard board, ten columns (pitch 98).
        // Never replace farDistance with the current level's maximum distance.
        public float nearDistance = 98f;
        public float farDistance = 882f;
        // Edge-to-edge gap; centre spacing = displayed pet size + petSpacing.
        public float petSpacing = 6f;
        public float turnRadius = 28f;
        public float obstacleClearance = 8f;

        // These replace the former start/crossing/fall rhythm factors.
        // Fall multipliers are full factors, not additive acceleration values.
        public float nearCrossingMultiplier = 1f;
        public float farCrossingMultiplier = 1.95f;
        public float nearFallingMultiplier = 2.6f;
        public float farFallingMultiplier = 1.608f;
        public float fallTransitionDistance = 140f;
        // 1 = smoothstep; higher values tighten the middle of the transition.
        public float transitionCurvePower = 1f;
        public float landingSlowdownDistance = 85f;
        // Shared formation changes happen only on the two vertical straights,
        // reconciling the compact flight spacing with the unchanged grid slots.
        public float formationDistance = 80f;

        public PetTransferTiming Clone()
        {
            return (PetTransferTiming)MemberwiseClone();
        }
    }
}
