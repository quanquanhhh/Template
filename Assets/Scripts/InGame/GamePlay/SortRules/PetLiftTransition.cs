using System;

namespace MythMerge.ChristmasSort
{
    // Retargetable visual interpolation. Retarget never rewinds the current offset;
    // no completion callback owns selection or can restore an expired target.
    public sealed class PetLiftTransition
    {
        const float Duration = .16f;
        float from, target, elapsed = Duration;
        public float Offset { get; private set; }
        public void Retarget(float value)
        {
            if (Math.Abs(target - value) < .0001f) return;
            from = Offset; target = value; elapsed = 0;
        }
        public void Reset(float value = 0)
        {
            Offset = from = target = value;
            elapsed = Duration;
        }
        public float Step(float delta)
        {
            elapsed = Math.Min(Duration, elapsed + Math.Max(0, delta));
            float t = elapsed / Duration;
            Offset = from + (target - from) * (1 - (1 - t) * (1 - t) * (1 - t));
            return Offset;
        }
    }
}
