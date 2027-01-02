using System;
using System.Collections.Concurrent;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MQTTnet;
using MQTTnet.Client;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MqttTelemetriDinleyici : MonoBehaviour
{
    [SerializeField] private string brokerAdresi = "127.0.0.1";
    [SerializeField] private int brokerPortu = 1883;
    [SerializeField] private string konu = "ev/battery/pack-01/telemetry";
    [SerializeField] private BataryaDurumPaneli durumPaneli;

    private BataryaPaketiGorunumu bataryaGorunumu;
    private IMqttClient mqttIstemcisi;
    private string oturumKimligi;
    private bool abone, baglaniyor, kapaniyor, istekSuruyor, sahneYukleniyor;
    private float sonrakiBaglanti, sonrakiIstek;
    private int oturumHucresi = -1;
    private readonly CancellationTokenSource iptal = new CancellationTokenSource();

    [Serializable]
    private class EgitimIstegi
    {
        public string packId = "pack-01";
        public string trainingId;
    }

    private bool bildirimSuruyor;
    private float sonMesajZamani;
    public BataryaTelemetri SonVeri { get; private set; }
    public bool VeriGuncel => SonVeri != null && Time.unscaledTime - sonMesajZamani < 4f;
    public bool OlcumNormal => VeriGuncel && durumPaneli != null && durumPaneli.SonOlcumNormal;
    private readonly ConcurrentQueue<string> gelenMesajlar =
        new ConcurrentQueue<string>();

    private void Start()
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

        // Her yeni Play veya sahne yüklemesi için tek kimlik. Bağlantı tekrarı bunu değiştirmez.
        oturumKimligi = Guid.NewGuid().ToString("N");
        BaglanVeAboneOl();
    }

    // Bir yeniden başlatma düğmesi de bu metodu çağırabilir.
    // Sahneyle birlikte görevler, sökülen parçalar ve tamir onayı sıfırlanır.
    [ContextMenu("Eğitimi yeniden başlat")]
    public void EgitimiYenidenBaslat()
    {
        if (!Application.isPlaying || sahneYukleniyor) return;
        var sahne = gameObject.scene;
        if (string.IsNullOrEmpty(sahne.path)) return;
#if UNITY_EDITOR
        sahneYukleniyor = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
            sahne.path, new LoadSceneParameters(LoadSceneMode.Single)) != null;
#else
        if (sahne.buildIndex < 0)
        {
            Debug.LogWarning("Garaj sahnesini derleme listesine ekle.");
            return;
        }
        sahneYukleniyor = SceneManager.LoadSceneAsync(sahne.buildIndex, LoadSceneMode.Single) != null;
#endif
    }

    private async void BaglanVeAboneOl()
    {
        baglaniyor = true;
        abone = false;
        try
        {
            mqttIstemcisi?.Dispose();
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
                iptal.Token
            );
            if (kapaniyor) return;

            MqttClientSubscribeOptions abonelik =
                new MqttClientSubscribeOptionsBuilder()
                    .WithTopicFilter(konu)
                    .Build();

            await mqttIstemcisi.SubscribeAsync(
                abonelik,
                iptal.Token
            );
            if (kapaniyor) return;
            abone = true;
            sonrakiIstek = 0f;
            Debug.Log("MQTT bağlantısı kuruldu. Konu: " + konu);
        }
        catch (Exception hata)
        {
            if (!kapaniyor)
            {
                sonrakiBaglanti = Time.unscaledTime + 3f;
                Debug.LogWarning("MQTT bağlantısı yeniden denenecek. " + hata.Message);
            }
        }
        finally
        {
            baglaniyor = false;
        }
    }

    private async void OturumuIste()
    {
        istekSuruyor = true;
        sonrakiIstek = Time.unscaledTime + 2f;
        try
        {
            var istek = new EgitimIstegi { trainingId = oturumKimligi };
            var mesaj = new MqttApplicationMessageBuilder()
                .WithTopic("ev/battery/pack-01/training/start")
                .WithPayload(Encoding.UTF8.GetBytes(JsonUtility.ToJson(istek)))
                .Build();
            await mqttIstemcisi.PublishAsync(mesaj, iptal.Token);
        }
        catch (Exception hata)
        {
            if (!kapaniyor) Debug.LogWarning("Eğitim isteği tekrarlanacak. " + hata.Message);
        }
        finally
        {
            istekSuruyor = false;
        }
    }

    private void Update()
    {
        if (kapaniyor || sahneYukleniyor || oturumKimligi == null) return;
        if (!baglaniyor && (!abone || !mqttIstemcisi.IsConnected) &&
            Time.unscaledTime >= sonrakiBaglanti)
            BaglanVeAboneOl();

        while (gelenMesajlar.TryDequeue(out string json))
        {
            try
            {
                BataryaTelemetri veri =
                    JsonUtility.FromJson<BataryaTelemetri>(json);

                if (veri == null || !TamPaket(veri, out int tahmin))
                {
                    Debug.LogWarning("12 hücrelik Random Forest verisi bekleniyor. Python yayıncısını kontrol et.");
                    continue;
                }

                // Eski oyunun geç gelen ölçümleri veya tamir onayı yeni oyuna taşınmasın.
                if (!string.IsNullOrEmpty(veri.trainingId))
                {
                    if (veri.trainingId != oturumKimligi) continue;
                    if (!veri.replacementConfirmed)
                    {
                        // Sonradan farklı bir hedefe geçme. Önceki ölçüm onayı geri alınamaz.
                        if (SonVeri != null && SonVeri.replacementConfirmed) continue;
                        if (oturumHucresi < 0)
                        {
                            oturumHucresi = tahmin;
                            Debug.Log("Random Forest arızalı hücreyi belirledi. Hücre " + oturumHucresi);
                        }
                        if (tahmin != oturumHucresi) continue;
                    }
                    else if (oturumHucresi < 0) continue;
                    // Onarımda 12 tahmin de normaldir. Yuvanın kimliğini oturumdan koru.
                    veri.HedefHucre = oturumHucresi;
                }
                else if (oturumHucresi >= 0) continue;

                bataryaGorunumu.TelemetriyiUygula(veri);
                durumPaneli.TelemetriyiGoster(veri);
                SonVeri = veri;
                sonMesajZamani = Time.unscaledTime;

            }
            catch (Exception hata)
            {
                Debug.LogError("Telemetri işleme hatası: " + hata.Message);
            }
        }
        // Python Unity'den sonra açılırsa da aynı kimlikle tekrar iste.
        if (abone && mqttIstemcisi.IsConnected && !istekSuruyor && !VeriGuncel &&
            konu == "ev/battery/pack-01/telemetry" && Time.unscaledTime >= sonrakiIstek)
            OturumuIste();
    }

    private static bool TamPaket(BataryaTelemetri veri, out int tahmin)
    {
        tahmin = -1;
        if (veri.packId != "pack-01" || veri.diagnosticModel != "batarya-rf-v1" ||
            veri.cells == null || veri.cells.Length != 12) return false;

        int maske = 0;
        int arizali = 0;
        foreach (var hucre in veri.cells)
        {
            if (hucre == null || hucre.id < 0 || hucre.id >= 12 ||
                float.IsNaN(hucre.temperatureC) || float.IsNaN(hucre.voltageV) ||
                float.IsInfinity(hucre.temperatureC) || float.IsInfinity(hucre.voltageV))
                return false;
            if (!hucre.TahminGecerli) return false;
            if (hucre.ArizaVar)
            {
                tahmin = hucre.id;
                arizali++;
            }
            maske |= 1 << hucre.id;
        }
        if (maske != 0xfff) return false;
        if (string.IsNullOrEmpty(veri.trainingId)) return !veri.replacementConfirmed;
        // Bu eğitimin senaryosunda servis öncesi tek arıza, sonrasında sıfır beklenir.
        return arizali == (veri.replacementConfirmed ? 0 : 1);
    }

    // Yalnızca eğitim simülatörüne bildir. Ölçümleri ve teşhisi yeni telemetri günceller.
    public async void DegisimiBildir(string oturum, int hucre)
    {
        if (bildirimSuruyor || !VeriGuncel || string.IsNullOrEmpty(oturum) ||
            SonVeri.trainingId != oturum || SonVeri.HedefHucre != hucre ||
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
        kapaniyor = true;
        iptal.Cancel();
        iptal.Dispose();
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

        }
        catch (Exception hata)
        {
            Debug.LogWarning("MQTT bağlantısı kapatılırken: " + hata.Message);
        }
        finally
        {
            mqttIstemcisi.Dispose();
        }
    }
}
