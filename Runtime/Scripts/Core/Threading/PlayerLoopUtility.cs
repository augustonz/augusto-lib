using System;
using System.Collections.Generic;
using UnityEngine.LowLevel;

namespace AugustoLib
{
    /// <summary>
    /// Inserts callbacks into Unity's PlayerLoop so plain C# systems can tick without a MonoBehaviour.
    /// </summary>
    public static class PlayerLoopUtility
    {
        /// <summary>
        /// Adds <paramref name="callback"/> as a subsystem of the phase <typeparamref name="TPhase"/>
        /// (e.g. <c>UnityEngine.PlayerLoop.Update</c>). <paramref name="marker"/> identifies the entry so the same
        /// system is never inserted twice.
        /// </summary>
        public static void Insert<TPhase>(Type marker, PlayerLoopSystem.UpdateFunction callback, bool atEnd = true)
        {
            var root = PlayerLoop.GetCurrentPlayerLoop();
            Remove(ref root, marker);

            var system = new PlayerLoopSystem { type = marker, updateDelegate = callback };
            if (InsertInto(ref root, typeof(TPhase), system, atEnd))
                PlayerLoop.SetPlayerLoop(root);
        }

        public static void Remove(Type marker)
        {
            var root = PlayerLoop.GetCurrentPlayerLoop();
            if (Remove(ref root, marker))
                PlayerLoop.SetPlayerLoop(root);
        }

        static bool InsertInto(ref PlayerLoopSystem system, Type phase, PlayerLoopSystem toInsert, bool atEnd)
        {
            if (system.type == phase)
            {
                var list = new List<PlayerLoopSystem>(system.subSystemList ?? Array.Empty<PlayerLoopSystem>());
                if (atEnd) list.Add(toInsert);
                else list.Insert(0, toInsert);
                system.subSystemList = list.ToArray();
                return true;
            }

            if (system.subSystemList == null)
                return false;

            for (var i = 0; i < system.subSystemList.Length; i++)
            {
                if (InsertInto(ref system.subSystemList[i], phase, toInsert, atEnd))
                    return true;
            }

            return false;
        }

        static bool Remove(ref PlayerLoopSystem system, Type marker)
        {
            if (system.subSystemList == null)
                return false;

            var removed = false;
            var list = new List<PlayerLoopSystem>(system.subSystemList);
            if (list.RemoveAll(s => s.type == marker) > 0)
                removed = true;

            for (var i = 0; i < list.Count; i++)
            {
                var child = list[i];
                if (Remove(ref child, marker))
                {
                    list[i] = child;
                    removed = true;
                }
            }

            if (removed)
                system.subSystemList = list.ToArray();

            return removed;
        }
    }
}
