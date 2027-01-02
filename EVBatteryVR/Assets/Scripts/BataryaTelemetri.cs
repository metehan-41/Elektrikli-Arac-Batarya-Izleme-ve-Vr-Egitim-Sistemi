using UnityEngine;

using System;

[Serializable]
public class BataryaTelemetri
{
    public string packId;
    public string timestampUtc;
    public HucreTelemetri[] cells;
    public string trainingId;
    public string diagnosticModel;
    // Unity bu özelliği JSON'dan okumaz. Hedef, tahminlerin içinden seçilir.
    public int HedefHucre { get; internal set; } = -1;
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
    public string prediction;

    public bool ArizaVar => prediction == "gerilim" || prediction == "isinma" ||
                            prediction == "birlesik";
    public bool TahminGecerli => prediction == "normal" || ArizaVar;

    public string TeshisAdi => prediction switch
    {
        "normal" => "Normal",
        "gerilim" => "Düşük gerilim",
        "isinma" => "Aşırı ısınma",
        "birlesik" => "Düşük gerilim ve aşırı ısınma",
        _ => "Tahmin yok"
    };
}
