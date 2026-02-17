using UnityEngine;
using FMODUnity;

namespace AugustoLib
{
    public class FMODEvents : Singleton<FMODEvents>
    {

        [field: Header("Button Click SFX")]
        [field: SerializeField] public EventReference buttonClicked { get; private set; }

        void Awake()
        {
            Singleton<FMODEvents>.ShouldPersist = true;
        }
    }
}