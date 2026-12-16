using System;
using System.Collections.Generic;
using UnityEngine;

public enum JobKind { None, Move, Work, Sleep, Eat, Cook, Doctor, Garden, Haul, Help, Treat }

[Serializable]
public class UnitSave
{
    public string name;
    public string profile;
    public int profession;
    public float stamina;
    public float satiety;
    public bool unconscious;
    public Vector3 position;
    public float yaw;
    public float carried;
    public int job;
    public string target;
    public Vector3 moveTarget;
    public string victim;

    // --- Слепок 2.0: контракт места ---
    public int slot;
    public bool arrived;
    public string workTarget;
    public int workSlot;
}

[Serializable]
public class SaveData
{
    public int version = 4;
    public float totalHours;
    public bool paused;
    public bool fast;
    public float workProduced;
    public float foodStock;
    public int gardenStage;
    public float gardenGrowth;
    public float gardenMoisture;

    // --- Погода ---
    public int weatherState;
    public float weatherIntensity;
    public float weatherHoursLeft;
    public float weatherRollLeft;

    // --- Влажность поверхностей: одна цифра ---
    public float wetness;

    public List<UnitSave> units = new List<UnitSave>();
}