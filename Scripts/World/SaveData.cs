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
}

[Serializable]
public class SaveData
{
    public int version = 1;
    public float totalHours;
    public bool paused;
    public bool fast;
    public float workProduced;
    public float foodStock;
    public int gardenStage;
    public float gardenGrowth;
    public float gardenMoisture;
    public List<UnitSave> units = new List<UnitSave>();
}