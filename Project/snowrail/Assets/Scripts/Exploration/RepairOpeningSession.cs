using UnityEngine;

namespace Snowrail.Exploration
{
    // Intro opt-in only. Direct map previews and ordinary disembarking bypass this prologue.
    public static class RepairOpeningSession
    {
        public static bool Pending { get; private set; }
        public static bool Active { get; private set; }
        public static bool Completed { get; private set; }
        public static void Request() { Pending = true; Completed = false; RepairOpeningLeadIn.Begin(); }
        public static void Begin() { Pending = false; Active = true; }
        public static void Complete() { Active = false; Completed = true; }
        public static void Cancel() { Pending = false; Active = false; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Cancel(); Completed = false; }
    }
}
