namespace MythMerge.ChristmasSort
{
    // Platform focus and pause can arrive in either order.
    internal sealed class PetApplicationSuspension
    {
        private bool paused;
        private bool focused = true;
        public bool IsSuspended => paused || !focused;

        public void SetPaused(bool value)
        {
            paused = value;
        }

        public void SetFocused(bool value)
        {
            focused = value;
        }
    }
}
