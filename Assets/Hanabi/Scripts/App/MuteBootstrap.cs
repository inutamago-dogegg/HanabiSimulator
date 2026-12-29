using System;
using Hanabi.Audio;
using UnityEngine;

namespace Hanabi.App
{
    public sealed class MuteBootstrap : IMutePolicy
    {
        readonly bool forced = Array.IndexOf(Environment.GetCommandLineArgs(), "-hanabiMute") >= 0;

        public bool IsMuted
        {
            get
            {
#if UNITY_EDITOR
                return forced || UnityEditor.EditorUtility.audioMasterMute;
#else
                return forced;
#endif
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void BeforeSceneLoad()
        {
            if (!new MuteBootstrap().IsMuted)
                return;
            AudioListener.volume = 0;
            Debug.Log("[Hanabi] mute=on volume=0");
        }
    }
}
