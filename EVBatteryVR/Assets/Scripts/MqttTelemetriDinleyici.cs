using System;
using System.Collections.Concurrent;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MQTTnet;
using MQTTnet.Client;
using UnityEngine;

public class MqttTelemetriDinleyici : MonoBehaviour
{
    [SerializeField] private string brokerAdresi = "127.0.0.1";
    [SerializeField] private int brokerPortu = 1883;
    [SerializeField] private string konu = "ev/battery/pack-01/telemetry";
    [SerializeField] private BataryaDurumPaneli durumPaneli;

    private BataryaPaketiGorunumu bataryaGorunumu;
    private IMqttClient mqttIstemcisi;
    private bool bildirimSuruyor;
    private float sonMesajZamani;
    public BataryaTelemetri SonVeri { get; private set; }
    public bool VeriGuncel => SonVeri != null && Time.unscaledTime - sonMesajZamani < 4f;
    public bool OlcumNormal => VeriGuncel && durumPaneli != null && durumPaneli.SonOlcumNormal;
    private readonly ConcurrentQueue<string> gelenMesajlar =
        new ConcurrentQueue<string>();

    private async void Start()
    {
        bataryaGorunumu = GetComponent<BataryaPaketiGorunumu>();

        if (bataryaGorunumu == null)
        {
            Debug.LogError("BataryaGorunumu bileşeni bulunamadı.");
            return;
        }

        if (durumPaneli == null)
        {
            Debug.LogError("Durum paneli bu script'e atanmamış.");
            return;
        }

        await BaglanVeAboneOl();
    }

    private async Task BaglanVeAboneOl()
    {
        try
        {
            MqttFactory fabrika = new MqttFactory();
            mqttIstemcisi = fabrika.CreateMqttClient();

            // MQTT mesajı ayrı bir iş parçacığında gelir.
            // JSON'u kuyruğa koyup Unity ana döngüsünde işleyeceğiz.
            mqttIstemcisi.ApplicationMessageReceivedAsync += mesaj =>
            {
                ArraySegment<byte> parca =
                    mesaj.ApplicationMessage.PayloadSegment;

                if (parca.Array != null && parca.Count > 0)
                {
                    string json = Encoding.UTF8.GetString(
                        parca.Array,
                        parca.Offset,
                        parca.Count
                    );

                    gelenMesajlar.Enqueue(json);
                }

                return Task.CompletedTask;
            };

            MqttClientOptions ayarlar = new MqttClientOptionsBuilder()
                .WithClientId("ev-battery-vr-unity")
                .WithTcpServer(brokerAdresi, brokerPortu)
                .WithCleanSession()
                .Build();

            await mqttIstemcisi.ConnectAsync(
                ayarlar,
                CancellationToken.None
            );

            MqttClientSubscribeOptions abonelik =
                new MqttClientSubscribeOptionsBuilder()
                    .WithTopicFilter(konu)
                    .Build();

            await mqttIstemcisi.SubscribeAsync(
                abonelik,
                CancellationToken.None
            );

            Debug.Log("MQTT bağlantısı kuruldu. Konu: " + konu);
        }
        catch (Exception hata)
        {
            Debug.LogError("MQTT bağlantı hatası: " + hata.Message);
        }
    }

    private void Update()
    {
        while (gelenMesajlar.TryDequeue(out string json))
        {
            try
            {
                BataryaTelemetri veri =
                    JsonUtility.FromJson<BataryaTelemetri>(json);

                if (veri == null || veri.cells == null ||
                    (!string.IsNullOrEmpty(veri.trainingId) && !TamPaket(veri)))
                {
                    Debug.LogWarning("MQTT mesajı batarya verisine çevrilemedi.");
                    continue;
                }

                bataryaGorunumu.TelemetriyiUygula(veri);
                durumPaneli.TelemetriyiGoster(veri);
                SonVeri = veri;
                sonMesajZamani = Time.unscaledTime;

                Debug.Log("MQTT telemetrisi işlendi: " + veri.packId);
            }
            catch (Exception hata)
            {
                Debug.LogError("Telemetri işleme hatası: " + hata.Message);
            }
        }
    }

    private static bool TamPaket(BataryaTelemetri veri)
    {
        if (veri.packId != "pack-01" || veri.cells.Length != 12 ||
            veri.faultCellId < 0 || veri.faultCellId >= 12)
            return false;

        int maske = 0;
        foreach (var hucre in veri.cells)
        {
            if (hucre == null || hucre.id < 0 || hucre.id >= 12 ||
                float.IsNaN(hucre.temperatureC) || float.IsNaN(hucre.voltageV) ||
                float.IsInfinity(hucre.temperatureC) || float.IsInfinity(hucre.voltageV))
                return false;
            maske |= 1 << hucre.id;
        }
        return maske == 0xfff;
    }

    // Yalnızca eğitim simülatörüne bildir. Ölçümleri ve teşhisi yeni telemetri günceller.
    public async void DegisimiBildir(string oturum, int hucre)
    {
        if (bildirimSuruyor || !VeriGuncel || string.IsNullOrEmpty(oturum) ||
            SonVeri.trainingId != oturum || SonVeri.faultCellId != hucre ||
            SonVeri.replacementConfirmed || mqttIstemcisi == null || !mqttIstemcisi.IsConnected)
            return;

        var bildirim = new HucreDegisimBildirimi
        {
            packId = SonVeri.packId, trainingId = oturum, cellId = hucre
        };
        bildirimSuruyor = true;
        try
        {
            int ayrac = konu.LastIndexOf('/');
            string bildirimKonusu = konu.Substring(0, ayrac + 1) + "repair";
            var mesaj = new MqttApplicationMessageBuilder()
                .WithTopic(bildirimKonusu)
                .WithPayload(Encoding.UTF8.GetBytes(JsonUtility.ToJson(bildirim)))
                .Build();
            await mqttIstemcisi.PublishAsync(mesaj, CancellationToken.None);
        }
        catch (Exception hata)
        {
            Debug.LogWarning("Hücre değişimi bildirilemedi: " + hata.Message);
        }
        finally
        {
            bildirimSuruyor = false;
        }
    }

    private async void OnDestroy()
    {
        if (mqttIstemcisi == null)
            return;

        try
        {
            if (mqttIstemcisi.IsConnected)
            {
                await mqttIstemcisi.DisconnectAsync(
                    new MqttClientDisconnectOptions(),
                    CancellationToken.None
                );
            }

            mqttIstemcisi.Dispose();
        }
        catch (Exception hata)
        {
            Debug.LogWarning("MQTT bağlantısı kapatılırken: " + hata.Message);
        }
    }
}
