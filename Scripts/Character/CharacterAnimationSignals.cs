using System;
using UnityEngine;

// Приёмник Animation Event. ОБЯЗАН висеть на том же GameObject, что и Animator.
// В клипе: Function = Signal, String = ключ (например cup_taken).
public class CharacterAnimationSignals : MonoBehaviour
{
    public event Action<string> Signaled;

    [SerializeField] private bool log = true;

    [Header("Отладка (смотреть в Play)")]
    [SerializeField] private string dbgLastKey = "";
    [SerializeField] private int dbgCount;
    [SerializeField] private float dbgLastTime;

    public void Signal(string key)
    {
        dbgLastKey = key;
        dbgCount++;
        dbgLastTime = Time.time;
        if (log) Debug.Log($"[Anim] {name}: ключ '{key}' (#{dbgCount})", this);
        Signaled?.Invoke(key);
    }
}