using UnityEngine;

using System;

[Serializable]
public class BataryaTelemetri
{
    public string packId;
    public string timestampUtc;
    public HucreTelemetri[] cells;
    public string trainingId;
    public int faultCellId;
    public bool replacementConfirmed;
}

[Serializable]
public class HucreDegisimBildirimi
{
    public string packId;
    public string trainingId;
    public int cellId;
}

[Serializable]
public class HucreTelemetri
{
    public int id;
    public float voltageV;
    public float temperatureC;
}
