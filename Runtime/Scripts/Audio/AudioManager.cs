using System.Collections.Generic;
using AugustoLib.Settings;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;

namespace AugustoLib
{
    /// <summary>
    /// FMOD front-end: plays events by name (see <see cref="FMODEvents"/>) and drives the Master / Music / SFX /
    /// Ambience bus volumes from persisted settings (<see cref="AudioVolumeSettings"/>).
    /// </summary>
    public class AudioManager : Singleton<AudioManager>
    {
        static readonly TaggedLog Logger = Log.For("Audio");

        [Header("Default volumes (used until the player changes them)")]
        [Range(0, 1)] public float masterVolume = 1;
        [Range(0, 1)] public float musicVolume = 1;
        [Range(0, 1)] public float ambienceVolume = 1;
        [Range(0, 1)] public float SFXVolume = 1;

        [Header("FMOD bus paths")]
        [SerializeField] string masterBusPath = "bus:/";
        [SerializeField] string musicBusPath = "bus:/Music";
        [SerializeField] string ambienceBusPath = "bus:/Ambience";
        [SerializeField] string sfxBusPath = "bus:/SFX";

        readonly Dictionary<EnumAudioType, Bus> _buses = new();
        readonly Dictionary<string, EventInstance> eventInstances = new();
        readonly Dictionary<string, StudioEventEmitter> eventEmitters = new();

        protected override void Awake()
        {
            base.Awake();
            if (IsDuplicate) return;

            TryAddBus(EnumAudioType.MASTER, masterBusPath);
            TryAddBus(EnumAudioType.MUSIC, musicBusPath);
            TryAddBus(EnumAudioType.AMBIENCE, ambienceBusPath);
            TryAddBus(EnumAudioType.SFX, sfxBusPath);

            Bind(EnumAudioType.MASTER, masterVolume);
            Bind(EnumAudioType.MUSIC, musicVolume);
            Bind(EnumAudioType.AMBIENCE, ambienceVolume);
            Bind(EnumAudioType.SFX, SFXVolume);
        }

        void TryAddBus(EnumAudioType type, string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                var bus = RuntimeManager.GetBus(path);
                if (bus.isValid())
                    _buses[type] = bus;
            }
            catch (BusNotFoundException)
            {
                Logger.Warning($"FMOD bus '{path}' not found; {type} volume will have no effect.");
            }
        }

        void Bind(EnumAudioType type, float defaultVolume)
        {
            var setting = AudioVolumeSettings.GetOrRegister(type, defaultVolume);
            setting.WithApply(volume => ApplyVolume(type, volume));
        }

        void ApplyVolume(EnumAudioType type, float volume)
        {
            switch (type)
            {
                case EnumAudioType.MASTER: masterVolume = volume; break;
                case EnumAudioType.MUSIC: musicVolume = volume; break;
                case EnumAudioType.SFX: SFXVolume = volume; break;
                case EnumAudioType.AMBIENCE: ambienceVolume = volume; break;
            }

            if (_buses.TryGetValue(type, out var bus))
                bus.setVolume(volume);
        }

        public float getVolume(EnumAudioType audioType) => AudioVolumeSettings.GetOrRegister(audioType).Value;

        /// <summary>Changes a bus volume. The value is persisted with the other settings.</summary>
        public void updateVolume(EnumAudioType audioType, float newVolume) =>
            AudioVolumeSettings.GetOrRegister(audioType).Value = newVolume;

        public void PlayOneShot(string eventName, Vector3 worldPos)
        {
            if (FMODEvents.Instance && FMODEvents.Instance.TryGet(eventName, out var reference))
                RuntimeManager.PlayOneShot(reference, worldPos);
        }

        /// <summary>Plays a 2D (non-positional) one-shot.</summary>
        public void PlayOneShot(string eventName)
        {
            if (FMODEvents.Instance && FMODEvents.Instance.TryGet(eventName, out var reference))
                RuntimeManager.PlayOneShot(reference);
        }

        public void PlayOneShot(EventReference reference, Vector3 worldPos) => RuntimeManager.PlayOneShot(reference, worldPos);

        public EventInstance CreateOrGetEventInstance(string eventName)
        {
            if (eventInstances.TryGetValue(eventName, out var existing) && existing.isValid())
                return existing;

            if (!FMODEvents.Instance || !FMODEvents.Instance.TryGet(eventName, out var reference))
                return default;

            var eventInstance = RuntimeManager.CreateInstance(reference);
            eventInstances[eventName] = eventInstance;
            return eventInstance;
        }

        public StudioEventEmitter InitializeEventEmitter(string eventName, GameObject emitterGameObject)
        {
            if (!FMODEvents.Instance || !FMODEvents.Instance.TryGet(eventName, out var reference))
                return null;

            var emitter = emitterGameObject.GetOrAddComponent<StudioEventEmitter>();
            emitter.EventReference = reference;
            eventEmitters[eventName] = emitter;
            return emitter;
        }

        void CleanUp()
        {
            foreach (var eventInstance in eventInstances.Values)
            {
                if (!eventInstance.isValid()) continue;
                eventInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                eventInstance.release();
            }
            eventInstances.Clear();

            foreach (var emitter in eventEmitters.Values)
            {
                if (emitter) emitter.Stop();
            }
            eventEmitters.Clear();
        }

        protected override void OnDestroy()
        {
            if (!IsDuplicate)
                CleanUp();
            base.OnDestroy();
        }
    }

    /// <summary>Registers and exposes the four persisted bus volume settings.</summary>
    public static class AudioVolumeSettings
    {
        public static string KeyFor(EnumAudioType type) => type switch
        {
            EnumAudioType.MASTER => SettingKeys.MasterVolume,
            EnumAudioType.MUSIC => SettingKeys.MusicVolume,
            EnumAudioType.SFX => SettingKeys.SfxVolume,
            EnumAudioType.AMBIENCE => SettingKeys.AmbienceVolume,
            _ => SettingKeys.MasterVolume,
        };

        static string LabelFor(EnumAudioType type) => type switch
        {
            EnumAudioType.MASTER => "settings.audio.master",
            EnumAudioType.MUSIC => "settings.audio.music",
            EnumAudioType.SFX => "settings.audio.sfx",
            EnumAudioType.AMBIENCE => "settings.audio.ambience",
            _ => "settings.audio.master",
        };

        /// <summary>Returns the volume setting for <paramref name="type"/>, registering it with <paramref name="defaultVolume"/> if needed.</summary>
        public static FloatSetting GetOrRegister(EnumAudioType type, float defaultVolume = 1f) =>
            GameSettings.Store.Register(new FloatSetting(KeyFor(type), defaultVolume, 0f, 1f, 0f, "audio", LabelFor(type)) { DisplayFormat = "P0" });
    }
}
