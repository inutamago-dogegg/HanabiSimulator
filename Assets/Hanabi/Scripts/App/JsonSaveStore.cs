using System;
using System.IO;
using Hanabi.Core;
using UnityEngine;

namespace Hanabi.App
{
    [Serializable]
    public sealed class NightSave
    {
        public PlayerSettings settings = new();
        public FireworkLog log = new();
        public bool introduced;
        public bool fullscreen;
    }

    public interface ISaveStore
    {
        NightSave Load();
        void Save(NightSave data);
    }

    public sealed class JsonSaveStore : ISaveStore
    {
        readonly string path;

        public JsonSaveStore(string directory)
        {
            path = Path.Combine(directory, "hanabi.json");
        }

        public NightSave Load()
        {
            if (!File.Exists(path))
                return new NightSave();
            try
            {
                string json = File.ReadAllText(path);
                var data = JsonUtility.FromJson<NightSave>(json);
                if (data?.settings == null || data.log?.entries == null ||
                    data.log.entries.Exists(entry => entry == null || string.IsNullOrWhiteSpace(entry.id)
                        || entry.count < 1 || entry.firstSeenUtcTicks < 0 || entry.firstSeenUtcTicks > DateTime.MaxValue.Ticks))
                    throw new InvalidDataException("Invalid hanabi.json");
                data.settings.Clamp();
                return data;
            }
            catch (Exception error)
            {
                Debug.LogWarning(error.Message);
                if (error is ArgumentException || error is InvalidDataException)
                {
                    try
                    {
                        string backup = path + ".broken";
                        if (File.Exists(backup))
                            backup += "." + DateTime.UtcNow.Ticks;
                        File.Move(path, backup);
                    }
                    catch (IOException io)
                    {
                        Debug.LogWarning(io.Message);
                    }
                }
                return new NightSave();
            }
        }

        public void Save(NightSave data)
        {
            string temp = path + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(temp, JsonUtility.ToJson(data, true));
            if (File.Exists(path))
                File.Replace(temp, path, null);
            else
                File.Move(temp, path);
        }
    }

    public sealed class ShowSettingsService : IDisposable
    {
        readonly ISaveStore store;
        double saveAt = double.PositiveInfinity;
        public NightSave Data { get; }
        public event Action<PlayerSettings> Changed;

        public ShowSettingsService(ISaveStore store)
        {
            this.store = store;
            Data = store.Load();
        }

        public void Update(PlayerSettings settings, bool fullscreen)
        {
            settings.Clamp();
            Data.settings = settings;
            if (Data.fullscreen != fullscreen)
                Screen.fullScreen = Data.fullscreen = fullscreen;
            Changed?.Invoke(settings);
            Dirty();
        }

        public void Dirty() => saveAt = Time.realtimeSinceStartupAsDouble + 1;

        public void Tick()
        {
            if (Time.realtimeSinceStartupAsDouble >= saveAt)
                Save();
        }

        public void Save()
        {
            try
            {
                store.Save(Data);
                saveAt = double.PositiveInfinity;
            }
            catch (Exception error)
            {
                Debug.LogWarning(error.Message);
                saveAt = Time.realtimeSinceStartupAsDouble + 10;
            }
        }

        public void Dispose()
        {
            if (!double.IsPositiveInfinity(saveAt))
                Save();
        }
    }
}
