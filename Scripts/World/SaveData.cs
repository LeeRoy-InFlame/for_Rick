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

    // --- Контракт места ---
    public int slot;
    public bool arrived;
    public string workTarget;
    public int workSlot;

    // --- 5.0 ---
    public int seat;                 // место в очереди за едой
    public int gardenTask;           // чем занят на грядке
    public float gardenProgress;     // прогресс задания 0..1
    public string lastWorkTarget;    // куда вернуться после потребностей
}

[Serializable]
public class SaveData
{
    public int version = 5;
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

    // --- Влажность поверхностей ---
    public float wetness;

    // --- Чашка ---
    public bool cupFull;

    public List<UnitSave> units = new List<UnitSave>();
}