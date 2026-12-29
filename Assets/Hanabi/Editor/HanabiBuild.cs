using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Hanabi.Editor
{
    public static class HanabiBuild
    {
        const string DevelopmentMenu = "Hanabi/開発ビルド";
        const string Key = "Hanabi.Development";

        [MenuItem(DevelopmentMenu)]
        static void Toggle() => EditorPrefs.SetBool(Key, !EditorPrefs.GetBool(Key));

        [MenuItem(DevelopmentMenu, true)]
        static bool Check()
        {
            UnityEditor.Menu.SetChecked(DevelopmentMenu, EditorPrefs.GetBool(Key));
            return true;
        }

        [MenuItem("Hanabi/Windows版を作る")]
        public static void Windows()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("エディターを表示し、再生を止めてからビルドしてください。");
            if (!File.Exists(HanabiSetup.ScenePath))
                HanabiSetup.Run();
            if (!File.Exists(HanabiSetup.ScenePath))
                return;
            CheckAudio();
            Directory.CreateDirectory("Builds/Windows");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { HanabiSetup.ScenePath },
                target = BuildTarget.StandaloneWindows64,
                locationPathName = "Builds/Windows/HanabiSimulator.exe",
                options = EditorPrefs.GetBool(Key) ? BuildOptions.Development : BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                Debug.LogError($"[Hanabi] {report.summary.result}: {report.summary.totalErrors} errors");
        }

        // Changing this while the editor runs crashes the audio thread, so only check it here.
        static void CheckAudio()
        {
            var audio = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset")[0]);
            if (audio.FindProperty("m_DisableAudio").boolValue)
                throw new InvalidOperationException("Project Settings の Audio で「Disable Unity Audio」を外し、エディターを開き直してください。");
        }
    }
}
