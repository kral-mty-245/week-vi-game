using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.7: now and then Unity itself fell over while it was taking itself apart after the game had ended, and Windows showed an error box.
    /// Everything of ours is saved by then (OnApplicationQuit comes first), so on Windows the process simply ends here.
    /// </summary>
    static class CleanExit
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern System.IntPtr GetCurrentProcess();
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool TerminateProcess(System.IntPtr h, uint code);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { Application.quitting += End; }

        static void End()
        {
            try { PlayerPrefs.Save(); Debug.Log("[Cikis] temiz"); System.Threading.Thread.Sleep(150); } catch (System.Exception) { }
            TerminateProcess(GetCurrentProcess(), 0);
        }
#endif
    }
}
