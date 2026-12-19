using UnityEditor;
using UnityEngine;

namespace Story.EditorTools
{
    /// <summary>Tools ▸ Story ▸ Audit Mission Arenas: <see cref="StoryArenaAudit.Run"/> (in play mode).</summary>
    public static class StoryArenaAuditMenu
    {
        [MenuItem("Tools/Story/Audit Mission Arenas")]
        static void Audit()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Audit Mission Arenas", "Enter play mode first: the arenas are built from play-mode pieces.", "OK");
                return;
            }
            StoryArenaAudit.Run(true);
        }
    }
}
