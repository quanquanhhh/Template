using UnityEngine;

namespace MythMerge.ChristmasSort
{
    public sealed class PetTransferPath
    {
        public readonly Vector2 Start, Destination;
        public readonly float CrossingY, Radius, UpLength, CrossLength, DownLength, Length;
        public float TurnLength => Radius * Mathf.PI * .5f;
        public float FallStartDistance => UpLength + TurnLength + CrossLength;
        public float DownStartDistance => FallStartDistance + TurnLength;
        readonly float direction;

        public PetTransferPath(Vector2 start, Vector2 destination, float crossingY, float radius,
            float minimumDownLength = 0, float minimumUpLength = 0)
        {
            Start = start; Destination = destination;
            direction = Mathf.Sign(destination.x - start.x);
            Radius = Mathf.Max(.001f, Mathf.Min(radius, Mathf.Abs(destination.x - start.x) * .5f));
            CrossingY = Mathf.Max(crossingY, Mathf.Max(start.y + Mathf.Max(0, minimumUpLength),
                destination.y + Mathf.Max(0, minimumDownLength)) + Radius);
            UpLength = CrossingY - Radius - start.y;
            CrossLength = Mathf.Max(0, Mathf.Abs(destination.x - start.x) - Radius * 2);
            DownLength = CrossingY - Radius - destination.y;
            Length = UpLength + TurnLength * 2 + CrossLength + DownLength;
        }

        public Vector2 Position(float progress)
        {
            return AtDistance(Mathf.Clamp01(progress) * Length);
        }

        // Compatibility for the existing workshop preview. The live column
        // animation uses only AtDistance and one shared distance/speed below.
        public Vector2 PositionAtTime(float elapsed, float duration)
        {
            return Position(TravelProgress(elapsed, duration));
        }

        public float TimeAtDistance(float distance, float duration)
        {
            float low = 0, high = duration;
            for (int i = 0; i < 20; i++)
            {
                float middle = (low + high) * .5f;
                if (TravelProgress(middle, duration) * Length < distance) low = middle;
                else high = middle;
            }
            return (low + high) * .5f;
        }

        float TravelProgress(float elapsed, float duration)
        {
            float t = Mathf.Clamp01(elapsed / Mathf.Max(.001f, duration));
            // Slow around the actual top of the route, even for unequal column heights.
            // Keep some forward speed at the apex so the following pets stay distinct.
            float apex = Mathf.Clamp((UpLength + TurnLength + CrossLength * .5f) / Length, .05f, .95f);
            if (t < apex)
            {
                float u = t / apex;
                return apex * (1.65f * u - .65f * u * u);
            }
            float v = (t - apex) / (1 - apex);
            return apex + (1 - apex) * (.35f * v + .65f * v * v);
        }

        public Vector2 AtDistance(float distance)
        {
            // Extend the source straight backwards to hold the complete train.
            if (distance <= 0) return Start + Vector2.up * distance;
            if (distance >= Length) return Destination;
            if (distance < UpLength) return Start + Vector2.up * distance;
            distance -= UpLength;
            if (distance < TurnLength)
            {
                float angle = distance / Radius;
                return new Vector2(Start.x + direction * Radius * (1 - Mathf.Cos(angle)),
                    CrossingY - Radius + Radius * Mathf.Sin(angle));
            }
            distance -= TurnLength;
            if (distance < CrossLength)
            {
                return new Vector2(Start.x + direction * (Radius + distance), CrossingY);
            }
            distance -= CrossLength;
            if (distance < TurnLength)
            {
                float angle = distance / Radius;
                return new Vector2(Destination.x - direction * Radius + direction * Radius * Mathf.Sin(angle),
                    CrossingY - Radius + Radius * Mathf.Cos(angle));
            }
            distance -= TurnLength;
            return new Vector2(Destination.x, CrossingY - Radius - distance);
        }

        // Straight lines and circular turns have exact arc-length parameterization:
        // no uniform Bezier-t sampling, and no unmeasured bump over the crossing.
        public static float Transition(float progress, float power)
        {
            float t = Mathf.Clamp01(progress);
            power = Mathf.Clamp(power, 1f, 4f);
            float a = Mathf.Pow(t, power), b = Mathf.Pow(1 - t, power);
            t = a / (a + b);
            return t * t * (3 - 2 * t);
        }

        public float SharedSpeed(float distance, float pathBaseSpeed, float distanceRatio, PetTransferTiming timing)
        {
            float w = Mathf.SmoothStep(0f, 1f, distanceRatio);
            // Full crossing momentum from the first frame: no start ramp and
            // no multiplication by the previous rhythm/acceleration factors.
            float crossingMultiplier = Mathf.Lerp(Mathf.Max(.01f, timing.nearCrossingMultiplier),
                Mathf.Max(.01f, timing.farCrossingMultiplier), w);
            float fallingMultiplier = Mathf.Lerp(Mathf.Max(.01f, timing.nearFallingMultiplier),
                Mathf.Max(.01f, timing.farFallingMultiplier), w);
            float transitionDistance = Mathf.Min(Mathf.Max(.001f, timing.fallTransitionDistance),
                Mathf.Max(.001f, Length - FallStartDistance));
            // The leader's distance drives this phase for the entire train,
            // including pets that are still crossing when it starts descending.
            float fallingProgress = Transition((distance - FallStartDistance) /
                transitionDistance, timing.transitionCurvePower);
            float phaseMultiplier = crossingMultiplier * Mathf.Lerp(1f, fallingMultiplier, fallingProgress);

            float brakingDistance = Mathf.Min(Mathf.Max(.001f, timing.landingSlowdownDistance), DownLength);
            float remaining = Mathf.Clamp01((Length - distance) / brakingDistance);
            // Continuous at the braking boundary; sqrt near zero gives a finite
            // arrival time and zero terminal speed, rather than an endless ease.
            return pathBaseSpeed * phaseMultiplier * Mathf.Sqrt(remaining * (2 - remaining));
        }

        // Legacy workshop preview API, deliberately unused by AnimateColumnStream.
        public static float LaunchTime(int topFirstIndex, PetTransferTiming timing)
        {
            return topFirstIndex * Mathf.Max(.01f, timing.launchInterval);
        }

        public static float TravelDuration(PetTransferPath path, PetTransferTiming timing, float scale = 1)
        {
            return Mathf.Max(Mathf.Max(.08f, timing.jumpDuration), path.Length / (1200f * Mathf.Max(.001f, scale))) + .06f;
        }
    }
}
