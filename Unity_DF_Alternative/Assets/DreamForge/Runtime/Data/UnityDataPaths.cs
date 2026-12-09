// SPDX-License-Identifier: GPL-3.0-only
// Tells DataPaths (Unity-free) where Unity keeps data-path.txt.
using System.IO;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.Data
{
    static class UnityDataPaths
    {
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            DataPaths.HostCandidates = new[]
            {
                Path.Combine(Application.persistentDataPath, DataPaths.FileName),
#if UNITY_EDITOR
                // Top of the repository (development only): Assets/../../data-path.txt
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", DataPaths.FileName)),
#endif
            };
        }
    }
}
