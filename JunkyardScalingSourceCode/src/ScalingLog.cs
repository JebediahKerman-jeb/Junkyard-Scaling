using System.Diagnostics;
using UnityEngine;

namespace JunkyardScaling;

/// <summary>
/// Debug-only details are omitted at compile time in release builds.
/// Build with -p:VerboseLogs=true to include them when troubleshooting.
/// </summary>
internal static class ScalingLog
{
    [Conditional("JUNKYARD_VERBOSE_LOGS")]
    internal static void Debug(string message)
    {
        UnityEngine.Debug.Log(message);
    }
}
