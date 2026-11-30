using UnityEngine;

using System;

[Serializable]
public class BataryaTelemetri
{
    public string packId;
    public string timestampUtc;
    public HucreTelemetri[] cells;
}

[Serializable]
public class HucreTelemetri
{
    public int id;
    public float voltageV;
    public float temperatureC;
}