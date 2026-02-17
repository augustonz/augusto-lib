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

        private List<EventInstance> eventInstances;
        private List<StudioEventEmitter> eventEmitters;

        private EventInstance ambienceEventInstance;
        private EventInstance musicEventInstance;

        void Awake()
        {
            Singleton<FMODEvents>.ShouldPersist = true;

            eventInstances = new List<EventInstance>();
            eventEmitters = new List<StudioEventEmitter>();

            masterBus = RuntimeManager.GetBus("bus:/");
            musicBus = RuntimeManager.GetBus("bus:/Music");
            ambienceBus = RuntimeManager.GetBus("bus:/Ambience");
            sfxBus = RuntimeManager.GetBus("bus:/SFX");
        }

        private void Start()
        {
            // InitializeAmbience(FMODEvents.instance.ambience);
            // InitializeMusic(FMODEvents.instance.music);
        }

        private void Update()
        {
            //Update so this isnt running in the Update loop, but listening to changes in volume options
            masterBus.setVolume(masterVolume);
            musicBus.setVolume(musicVolume);
            ambienceBus.setVolume(ambienceVolume);
            sfxBus.setVolume(SFXVolume);
        }

        private void InitializeAmbience(EventReference ambienceEventReference)
        {
            ambienceEventInstance = CreateEventInstance(ambienceEventReference);
            ambienceEventInstance.start();
        }

        private void InitializeMusic(EventReference musicEventReference)
        {
            musicEventInstance = CreateEventInstance(musicEventReference);
            musicEventInstance.start();
        }

        public void SetAmbienceParameter(string parameterName, float parameterValue)
        {
            ambienceEventInstance.setParameterByName(parameterName, parameterValue);
        }

        public void SetMusicParameter(string parameterName, float parameterValue)
        {
            musicEventInstance.setParameterByName(parameterName, parameterValue);
        }

        public void PlayOneShot(EventReference sound, Vector3 worldPos)
        {
            RuntimeManager.PlayOneShot(sound, worldPos);
        }

        public void PlayOneShot(string eventName, Vector3 worldPos)
        {
            EventReference eventReference = FMODEvents.Instance.eventsReferences[eventName];
            // if (eventReference is null) {
            //     Debug.LogError("FMOD event not found for given event name");
            //     return;
            // }
            RuntimeManager.PlayOneShot(eventReference, worldPos);
        }

        

        public EventInstance CreateEventInstance(EventReference eventReference)
        {
            EventInstance eventInstance = RuntimeManager.CreateInstance(eventReference);
            eventInstances.Add(eventInstance);
            return eventInstance;
        }

        public StudioEventEmitter InitializeEventEmitter(EventReference eventReference, GameObject emitterGameObject)
        {
            StudioEventEmitter emitter = emitterGameObject.GetComponent<StudioEventEmitter>();
            emitter.EventReference = eventReference;
            eventEmitters.Add(emitter);
            return emitter;
        }

        private void CleanUp()
        {
            foreach (EventInstance eventInstance in eventInstances)
            {
                eventInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                eventInstance.release();
            }
            foreach (StudioEventEmitter emitter in eventEmitters)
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
