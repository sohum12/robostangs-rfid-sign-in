namespace RFIDAttendance
{
    /// <summary>
    /// Makes one tap count once. A badge has to leave the reader before it can count again.
    /// </summary>
    public class BadgeTracker
    {
        // One missed read can happen while a badge is still there, so wait for two in a row.
        private const int MissedReadsBeforeRemoved = 2;

        private string? badgeOnReader;
        private int missedReads;

        /// <summary>
        /// Call once per scan with what the reader returned (empty if nothing).
        /// Returns true only when this is a new tap.
        /// </summary>
        public bool IsNewTap(string tagData)
        {
            if (string.IsNullOrEmpty(tagData))
            {
                missedReads++;
                if (missedReads >= MissedReadsBeforeRemoved) badgeOnReader = null;
                return false;
            }

            missedReads = 0;
            if (tagData == badgeOnReader) return false;

            badgeOnReader = tagData;
            return true;
        }

        public void Reset()
        {
            badgeOnReader = null;
            missedReads = 0;
        }
    }
}
