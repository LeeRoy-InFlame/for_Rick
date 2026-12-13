using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "WetnessSettings", menuName = "Rooftop/Wetness Settings")]
public class WetnessSettings : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        [Tooltip("Материал, который мокнет под дождём. Только НАРУЖНЫЙ.")]
        public Material material;
        [Tooltip("Smoothness в полностью мокром состоянии.")]
        [Range(0f, 1f)] public float wetSmoothness = 0.85f;
        [Tooltip("Множитель цвета в мокром состоянии. 1 = не темнеет.")]
        [Range(0.3f, 1f)] public float darkenMul = 0.78f;
    }

    [Header("Наружные материалы")]
    public List<Entry> surfaces = new List<Entry>();

    [Header("Скорость (игровые часы)")]
    [Tooltip("За сколько часов поверхность намокает до максимума.")]
    public float wetHours = 0.5f;
    [Tooltip("За сколько часов высыхает после дождя.")]
    public float dryHours = 3f;
}