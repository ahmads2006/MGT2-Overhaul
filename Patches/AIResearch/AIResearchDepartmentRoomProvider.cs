using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using UnityEngine;

namespace MGT2_OverhaulMod.Patches.AIResearch
{
    internal static class AIResearchDepartmentRoomProvider
    {
        internal static IEnumerable<DepartmentRoomSnapshot> GetLoadedRooms()
        {
            GameObject[] roomObjects = GameObject.FindGameObjectsWithTag("Room");
            if (roomObjects == null)
                throw new InvalidOperationException("Unity returned a null Room-tagged object collection.");

            return roomObjects
                .Where(gameObject => gameObject != null)
                .Select(gameObject => gameObject.GetComponent<roomScript>())
                .Where(room => room != null)
                .Select(room => new DepartmentRoomSnapshot(room.myID, room.typ))
                .ToArray();
        }
    }
}
