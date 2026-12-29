using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Hanabi.App;
using Hanabi.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hanabi.Editor
{
    /// <summary>Runs one line from _backup/cmd.txt, so checks can be scripted against the open, visible editor.</summary>
    [InitializeOnLoad]
    static class DevCommands
    {
        const string Input = "_backup/cmd.txt", Output = "_backup/cmd.out";
        static double next;

        static DevCommands()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += Changed;
        }

        static void Changed(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
                SessionState.SetString("Hanabi.PlayAt", DateTime.UtcNow.Ticks.ToString());
            if (change == PlayModeStateChange.EnteredPlayMode &&
                long.TryParse(SessionState.GetString("Hanabi.PlayAt", ""), out long from))
                Debug.Log($"[Hanabi] play in {(DateTime.UtcNow.Ticks - from) / 1e7:0.00}s mode={(int)EditorSettings.enterPlayModeOptions}");
            // Scripted arguments must not leak into the next Play pressed by hand.
            if (change == PlayModeStateChange.EnteredEditMode)
                SessionState.EraseString("Hanabi.Arguments");
        }

        // Everything a skipped reload could leave behind, on one line.
        static string State()
        {
            int Systems(UnityEngine.LowLevel.PlayerLoopSystem loop) =>
                (loop.type?.Namespace?.StartsWith("VContainer") == true ? 1 : 0) +
                (loop.subSystemList?.Sum(Systems) ?? 0);
            int Count<T>() where T : UnityEngine.Object => Resources.FindObjectsOfTypeAll<T>().Length;
            return $"playing={EditorApplication.isPlaying} time={Time.unscaledTime:0.0} frame={Time.frameCount} " +
                $"mute={EditorUtility.audioMasterMute} volume={AudioListener.volume} vsync={QualitySettings.vSyncCount} " +
                $"views={Count<NightView>()} sources={Count<AudioSource>()} materials={Count<Material>()} " +
                $"renderTextures={Count<RenderTexture>()} fonts={Count<Font>()} " +
                $"loops={Systems(UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop())} " +
                $"scopes={Count<NightLifetimeScope>()} mode={(int)EditorSettings.enterPlayModeOptions}";
        }

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < next || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;
            next = EditorApplication.timeSinceStartup + .5;
            if (!File.Exists(Input))
                return;
            string line;
            try
            {
                line = File.ReadAllText(Input).Trim();
                File.Delete(Input);
            }
            catch (IOException) { return; }
            string result;
            try { result = Run(line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)); }
            catch (Exception error) { result = "ERROR " + error; }
            File.WriteAllText(Output, result);
        }

        static string Run(string[] words)
        {
            switch (words[0])
            {
                case "refresh":
                    AssetDatabase.Refresh();
                    return "ok";
                case "reset":
                    HanabiSetup.ResetData();
                    return "ok failed=" + EditorUtility.scriptCompilationFailed;
                case "setup":
                    HanabiSetup.Run();
                    return "ok";
                case "build":
                    HanabiBuild.Windows();
                    return "ok";
                case "state":
                    return State();
                case "mode":
                    EditorSettings.enterPlayModeOptions = (EnterPlayModeOptions)int.Parse(words[1]);
                    AssetDatabase.SaveAssets();
                    return "ok";
                case "stop":
                    EditorApplication.isPlaying = false;
                    return "ok";
                case "sheets":
                    float aspect = float.Parse(words[2], System.Globalization.CultureInfo.InvariantCulture);
                    var catalog = AssetDatabase.LoadAssetAtPath<FireworkCatalogAsset>(HanabiSetup.Data + "Catalog.asset").Read();
                    foreach (var spec in catalog)
                        if (words.Length == 3 || words.Skip(3).Contains(spec.id))
                            ContactSheet.Render(spec.id, words[1] + "/" + spec.id + ".png", aspect);
                    return "ok";
                case "play":
                    if (!EditorUtility.audioMasterMute)
                        return "not muted";
                    if (EditorApplication.isPlaying)
                        return "already playing";
                    PlayModeWindow.SetCustomRenderingResolution(uint.Parse(words[1]), uint.Parse(words[2]), "night");
                    SessionState.SetString("Hanabi.Arguments", "x -hanabiMute " + string.Join(" ", words.Skip(3)));
                    EditorSceneManager.OpenScene(HanabiSetup.ScenePath);
                    EditorApplication.isPlaying = true;
                    return "ok";
                case "ui":
                    var view = UnityEngine.Object.FindAnyObjectByType<NightView>();
                    view.StartCoroutine(Tour(view, words[1]));
                    return "ok";
                default:
                    return "unknown " + words[0];
            }
        }

        static IEnumerator Tour(NightView view, string folder)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            object Field(object from, string name) => from.GetType().GetField(name, any).GetValue(from);
            void Call(object target, string name, params object[] arguments) =>
                target.GetType().GetMethod(name, any).Invoke(target, arguments);
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(2);
                ScreenCapture.CaptureScreenshot(folder + "/" + name + ".png");
                yield return new WaitForSecondsRealtime(.6f);
            }
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            Call(view, "Reveal");
            yield return Shot("1-edge");
            var book = Field(view, "book");
            Call(view, "Open", Field(book, "Panel"));
            Call(book, "Open", Field(view, "log"), Field(view, "catalog"));
            yield return Shot("2-book");
            Call(view, "Dismiss");
            yield return new WaitForSecondsRealtime(1);
            var settings = Field(view, "settings");
            Call(view, "Open", Field(settings, "Panel"));
            Call(settings, "Open");
            yield return Shot("3-settings");
            Call(view, "Dismiss");
            view.Announce("四尺玉");
            yield return Shot("4-name");
            EditorApplication.isPlaying = false;
        }
    }
}
