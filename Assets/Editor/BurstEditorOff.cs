#if UNITY_EDITOR_WIN
using Unity.Burst;
using UnityEditor;

namespace ViceCity.EditorTools
{
    /// <summary>
    /// Windows Smart App Control blocks the unsigned DLLs Burst JIT-compiles inside the editor (error 4551,
    /// "Unexpected error in Burst compilation"). Burst code only comes from the netcode/transport packages and runs
    /// fine as plain C#, so the editor turns Burst JIT off. Player builds (Android cloud build) are not affected.
    /// </summary>
    [InitializeOnLoad]
    static class BurstEditorOff
    {
        static BurstEditorOff()
        {
            if (BurstCompiler.Options.EnableBurstCompilation)
                BurstCompiler.Options.EnableBurstCompilation = false;
        }
    }
}
#endif
