using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "BuildCatalog", menuName = "Rooftop/Build Catalog")]
public class BuildCatalog : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        [Tooltip("Ключ типа. Совпадает с PlaceableBuilding.TypeId на префабе.")]
        public string typeId = "workpoint";
        public string displayName = "Рабочая точка";
        public GameObject prefab;
        [Tooltip("Покаtrue — на сцене может быть только одна такая постройка.")]
        public bool singleInstance = true;
    }

    public List<Entry> entries = new List<Entry>();
}