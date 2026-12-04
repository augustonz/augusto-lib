using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using FMODUnity;
using FMOD.Studio;

namespace AugustoLib
{
    public class AudioManager : Singleton<AudioManager>
    {
        [Header("Volume")]
        [Range(0, 1)]
        public float masterVolume = 1;
        [Range(0, 1)]
        public float musicVolume = 1;
        [Range(0, 1)]
        public float ambienceVolume = 1;
        [Range(0, 1)]
        public float SFXVolume = 1;

        private Bus masterBus;
        private Bus musicBus;
        private Bus ambienceBus;
        private Bus sfxBus;

        private Dictionary<string, EventInstance> eventInstances = new();
        private Dictionary<string, StudioEventEmitter> eventEmitters = new();

        private EventInstance ambienceEventInstance;
        private EventInstance musicEventInstance;

        void Awake()
        {
            Singleton<FMODEvents>.ShouldPersist = true;

            masterBus = RuntimeManager.GetBus("bus:/");
            musicBus = RuntimeManager.GetBus("bus:/Music");
            ambienceBus = RuntimeManager.GetBus("bus:/Ambience");
            sfxBus = RuntimeManager.GetBus("bus:/SFX");
        }

        private void Start()
        {
            updateVolume(EnumAudioType.MASTER, masterVolume);
            updateVolume(EnumAudioType.MUSIC, musicVolume);
            updateVolume(EnumAudioType.SFX, SFXVolume);
            updateVolume(EnumAudioType.AMBIENCE, ambienceVolume);
        }

        public float getVolume(EnumAudioType audioType)
        {
            switch (audioType)
            {
                case EnumAudioType.MASTER:
                    return masterVolume;
                case EnumAudioType.MUSIC:
                    return musicVolume;
                case EnumAudioType.SFX:
                    return SFXVolume;
                case EnumAudioType.AMBIENCE:
                    return ambienceVolume;
                default:
                    return 0;
            }
        }

        public void updateVolume(EnumAudioType audioType, float newVolume)
        {
            switch (audioType)
            {
                case EnumAudioType.MASTER:
                    masterBus.setVolume(newVolume);
                    masterVolume = newVolume;
                    break;
                case EnumAudioType.MUSIC:
                    musicBus.setVolume(newVolume);
                    musicVolume = newVolume;
                    break;
                case EnumAudioType.SFX:
                    sfxBus.setVolume(newVolume);
                    SFXVolume = newVolume;
                    break;
                case EnumAudioType.AMBIENCE:
                    ambienceBus.setVolume(newVolume);
                    ambienceVolume = newVolume;
                    break;
            }
        }

        public void PlayOneShot(string eventName, Vector3 worldPos)
        {
            EventReference eventReference = FMODEvents.Instance.eventsReferences[eventName];
            RuntimeManager.PlayOneShot(eventReference, worldPos);
        }

        

        public EventInstance CreateOrGetEventInstance(string eventName)
        {
            if (eventInstances.ContainsKey(eventName)) return eventInstances[eventName];
            EventReference eventReference = FMODEvents.Instance.eventsReferences[eventName];
            EventInstance eventInstance = RuntimeManager.CreateInstance(eventReference);
            eventInstances[eventName] = eventInstance;
            return eventInstance;
        }

        public StudioEventEmitter InitializeEventEmitter(string eventName, GameObject emitterGameObject)
        {
            EventReference eventReference = FMODEvents.Instance.eventsReferences[eventName];
            StudioEventEmitter emitter = emitterGameObject.GetComponent<StudioEventEmitter>();
            emitter.EventReference = eventReference;
            eventEmitters[eventName] = emitter;
            return emitter;
        }

        private void CleanUp()
        {
            foreach (EventInstance eventInstance in eventInstances.Values)
            {
                eventInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                eventInstance.release();
            }
            foreach (StudioEventEmitter emitter in eventEmitters.Values)
            {
                emitter.Stop();
            }
        }

        private void OnDestroy()
        {
            CleanUp();
        }
    }
}
