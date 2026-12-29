using UnityEditor;
using UnityEngine;

namespace Hanabi.Editor
{
    /// <summary>開発中のエディタは必ず消音で始める。聴く時は Hanabi > 音を出す で切り替える。</summary>
    [InitializeOnLoad]
    static class EditorMute
    {
        const string Key = "Hanabi.AllowSound", Menu = "Hanabi/音を出す";

        static EditorMute()
        {
            Apply();
            EditorApplication.delayCall += Apply;
            EditorApplication.playModeStateChanged += _ => Apply();
        }

        static bool Allowed => SessionState.GetBool(Key, false);

        static void Apply()
        {
            EditorUtility.audioMasterMute = !Allowed;
            Debug.Log($"[Hanabi] editor mute = {EditorUtility.audioMasterMute}");
        }

        [MenuItem(Menu)]
        static void Toggle() { SessionState.SetBool(Key, !Allowed); Apply(); }

        [MenuItem(Menu, true)]
        static bool Validate() { UnityEditor.Menu.SetChecked(Menu, Allowed); return true; }
    }
}
