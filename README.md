# Elektrikli Araç Batarya İzleme ve VR Eğitim Sistemi

*Kocaeli Üniversitesi · Bilişim Sistemleri Mühendisliği · Bitirme Projesi - 241307137 Metehan Yüksek*

Bu projede Unity ile geliştirilen bir sanal garajda elektrikli araç bataryasını izler, arızalı hücreyi bulur ve değiştirilir. Eğitim, duvardaki izleme ekranında bir arıza görülmesiyle başlar ve batarya yeniden araca takılıp araç liftten indirildiğinde tamamlanır.

Projenin amacı, **ekrandaki ölçümlerle sanal garajda yapılan işlem arasındaki ilişkiyi** kurulabilinmesidir. Örneğin, sıcaklığı yükselen hücreyi önce izleme ekranında, ardından sökülen batarya paketinde bulunur. Yedek hücreyi takınca aynı yuvanın yeni ölçümlerini inceleyerek müdahalesinin sonucu görülür.

Python simülatörü her saniye 12 hücre için gerilim ve sıcaklık değerleri üretir. **Random Forest** modeli bu ölçümleri sınıflandırır. Unity, MQTT üzerinden aldığı sonuçlarla hem batarya görünümünü hem de servis görevlerini günceller.

## Örnek oturum · Hücre 05’te aşırı ısınma

Tamamlanan bir eğitim oturumunda batarya paketinin ortalama sıcaklığı **29,8 °C** iken **05 numaralı hücrenin sıcaklığı 67,7 °C** idi. Eğer yalnızca paket ortalamasına bakılsaydı hangi hücrede sorun olduğu anlaşılmayacaktı.

Batarya izleme ekranı, paket özetinin yanında 00 ile 11 arasındaki her hücrenin gerilimini ve sıcaklığını gösterir. Bu oturumda 05 numaralı hücrenin gerilimi diğer hücrelere yakındı. Model aşırı ısınma tespit edince Unity, ilgili hücreyi kırmızıyla işaretledi.

| İzleme ekranındaki değer | Değişim öncesi | Yedek hücre takıldıktan sonra |
|---|---:|---:|
| Paket ortalama sıcaklığı | 29,8 °C | 27,6 °C |
| 05 numaralı yuvadaki sıcaklık | 67,7 °C | 29,0 °C |
| 05 numaralı yuvadaki gerilim | 3,74 V | 3,75 V |
| Hücre 05 için model tahmini | Aşırı ısınma | Normal |
| Paket durumu | **KRİTİK** | **NORMAL** |

Yedek hücrenin gerilimi, çıkarılan hücreninkinden yalnızca 0,01 V farklıydı. Sıcaklığı ise 38,7 °C daha düşüktü. Değişimin ardından model 12 hücrenin tamamını normal olarak sınıflandırdı.

## Sanal garajda servis eğitimi

Servis alanında araç liftini, hidrolik batarya tablası ve şarjlı tornavida kullanılır. Liftin yanındaki görev paneli, tamamlanan işlemleri ve sıradaki görevi gösterir. Çalışma alanına geçildiğinde ilerleme tabla üzerindeki panelden de takip edebilir.

### Aracın kaldırılmasından geri montaja kadar 14 görev

| Görevler | Aşama | Sanal garajda yapılan işlemler |
|---|---|---|
| 1–2 | Hazırlık | Aracı liftle servis konumuna kaldırır. Tablayı bataryanın altına hizalayıp yükseltir. |
| 3–5 | Paketin sökülmesi | Şarjlı tornavidayla dört alt bağlantı vidasını söker. Paketi tablaya aktarır ve çalışma alanına taşır. |
| 6–7 | Hücrelere erişim | Dört kapak vidasını söker ve kapağı standa bırakır. |
| 8–9 | Hücre değişimi | İşaretli hücreyi kırmızı bölmeye bırakır. Yedek hücreyi boş yuvaya takar ve sistemin onayını bekler. |
| 10–11 | Kapağın kapatılması | Kapağı yerine yerleştirip dört vidayı sıkar. |
| 12–14 | Geri montaj | Paketi araca takar, dört alt bağlantı vidasını sıkar, tablayı park eder ve aracı indirir. |

### Etkileşim ve geri bildirim

 **Şarjlı tornavidanın** ucunu vida başındaki kılavuzla hizalayıp tetiği basılı tutar. Alt vidalara aşağıdan, kapak vidalarına yukarıdan yaklaşır. Her vida söküldüğünde veya sıkıldığında paneldeki sayaç ilerler. Yeni bir vidaya geçmek için tetiği bırakması gerekir.

Tornavida tezgâhtaki yuvasına yaklaştırıldığında **yarı saydam bir yerleşim kılavuzu** görünür. Aleti uygun mesafede bırakırsa tornavida yuvasına oturur. Başka bir yerde bırakırsa yer çekimiyle düşer. Lift, hidrolik tabla ve tornavida çalışırken üç boyutlu ses efektleri sesin hangi ekipmandan geldiğini ayırt etmeyi kolaylaştırır.

**Hatalı bir işlemde** görev paneli eksik adımı bulunmasına yardımcı olur. Örneğin dört alt vidadan yalnızca üçü sökülmüşse sistem paketin tablaya aktarılmasını engeller. Sağlam bir hücreyi arızalı hücre bölmesine bırakırsa hücre yuvasına döner ve ekranda arızalı hücrenin numarası görünür. İşlem düzeltildiğinde eğitim kaldığı yerden devam eder.

## Arıza senaryoları ve yapay zekâ

Rastgele eğitim modunda her oturumda tek bir hücre arızalanır. Python yayıncısı açık kaldığı sürece art arda iki oturumda aynı hücre seçilmez. Simülatör, her üç oturumluk turda düşük gerilim, aşırı ısınma ve birleşik arıza senaryolarını birer kez kullanır. Her oturumda güncel ölçümler yeniden değerlendirilir.

**Senaryo seçimi ile arıza tespiti ayrı işlemlerdir.** Python simülatörü hangi hücre için anormal ölçümler üreteceğini belirler. Random Forest modeli yalnızca gerilimi ve sıcaklığı alır. Hücre numarası ve senaryonun adı modele verilmez. Unity, modelden gelen tahminleri okuyarak hangi hücreyi işaretleyeceğine karar verir.

### İki ölçümden dört farklı sonuç

Aşağıdaki tablo, depodaki modelin dört örnek ölçüm çifti için ürettiği tahminleri gösterir. Bir satır boyunca sıcaklığın, bir sütun boyunca gerilimin etkisi görülebilir.

| Hücre gerilimi | Sıcaklık 29,0 °C | Sıcaklık 67,7 °C |
|---|---|---|
| **3,74 V** | Normal | Aşırı ısınma |
| **3,25 V** | Düşük gerilim | Düşük gerilim ve aşırı ısınma |

Örneğin sıcaklık 67,7 °C iken gerilim 3,74 V'tan 3,25 V'a düştüğünde model iki arızayı birlikte işaretler. Tablodaki değerler örnek olarak seçildi. Model karar eşiklerini eğitim verisinden öğrenir.

### Modelin eğitimi ve sonuçları

Model eğitim betiği, dört sınıfın her biri için 2.000 örnek üretir. Gerilim ve sıcaklık değerlerine rastgele ölçüm gürültüsü ekler. Bu 8.000 sentetik örnekle scikit-learn kütüphanesinde 48 karar ağacından oluşan bir Random Forest modeli eğitildi.

Her ağaç, yeni bir ölçümün dört sınıftan her birine ait olma olasılığını hesaplar. Model bu olasılıkların sınıf bazında ortalamasını alır ve en yüksek ortalamaya sahip sınıfı seçer. Simülatör, eğitilmiş ağaçları doğrudan yüklediği için her oturumda yeniden eğitim gerekmez.

Eğitim ve test verileri farklı rastgele tohumlarla üretildi. Model 2.000 test örneğinin 1.978'ini doğru sınıflandırdı. Genel doğruluk **%98,9**, dört sınıfa eşit ağırlık veren makro F1 skoru **0,989** oldu. Bu sonuçlar aynı yöntemle üretilen sentetik veriler için geçerlidir.

<summary><strong>Karışıklık matrisi ve 22 hatalı tahminin dağılımı</strong></summary>

Satırlar simülatörün ürettiği gerçek sınıfı, sütunlar modelin tahminini gösterir. Her satırda 500 örnek bulunur.

| Gerçek sınıf / Tahmin | Normal | Düşük gerilim | Aşırı ısınma | Birleşik |
|---|---:|---:|---:|---:|
| Normal | **491** | 6 | 3 | 0 |
| Düşük gerilim | 2 | **497** | 0 | 1 |
| Aşırı ısınma | 2 | 0 | **495** | 3 |
| Birleşik | 0 | 1 | 4 | **495** |

Model 9 normal örneği arızalı, 4 arızalı örneği normal olarak sınıflandırdı. Kalan 9 hatada arızayı tespit etti ancak arıza türünü yanlış belirledi.


## MQTT üzerinden izleme ve onarım doğrulaması

Unity MQTT istemcisi ile Python yayıncısı, Docker üzerinde çalışan Eclipse Mosquitto aracılığıyla haberleşir. Her eğitim oturumunun kendine özgü bir kimliği vardır. Bu sayede önceki oturumdan geç gelen bir mesaj yeni oturumdaki hücre değişimini onaylayamaz.

| Aşama | Sistemin yaptığı işlem |
|---|---|
| Oturum başlangıcı | Unity yeni bir oturum kimliği gönderir. Python simülatörü arızalı hücreyi ve arıza türünü seçer. |
| Canlı izleme | Python her saniye 12 hücrenin gerilim ve sıcaklık ölçümlerini Random Forest tahminleriyle birlikte Unity’ye iletir. |
| Hücre değişimi | Kullanıcı yedek hücreyi taktığında Unity paket, oturum ve hücre kimliklerini Python’a gönderir. |
| Onarım onayı | Python kimlikleri doğrularsa onayı yeni ölçümlerle birlikte yayımlar. Eşleşmeyen bildirimleri yok sayar. |

Örneğin hedef hücre 05 iken 06 numaralı hücreye ait bir bildirim gelirse Python değişimi onaylamaz. Paket, oturum ve hücre kimlikleri eşleştiğinde simülatör değişim onayını yeni ölçümlerle birlikte yayımlar.

Hücre değişim istasyonu, geri montajı açmadan önce onayın aynı oturuma ait olduğunu ve 12 hücrenin de normal göründüğünü kontrol eder. Son geçerli ölçümün üzerinden dört saniye geçerse Unity yeni ölçüm bekler. Bu kontrol, bağlantı kesildiğinde eski bir ölçümle değişimin doğrulanmasını önler.


## Projede kullanılan teknolojiler

| Alan | Teknoloji | Projedeki görevi |
|---|---|---|
| Sanal garaj | Unity 6.3 LTS ve C# | Lift, tabla, batarya ve görevler arasındaki işlem sırasını yönetir. |
| Sanal gerçeklik | XR Interaction Toolkit ve OpenXR | Sanal kontrolcülerle ekipmanları kavrama, taşıma ve kullanma etkileşimlerini sağlar. |
| Nesnelerin interneti (IoT) | MQTT, Mosquitto, Paho MQTT ve MQTTnet | Simüle edilen sensör ölçümlerini ve işlem bildirimlerini iki yönde taşır. |
| Yapay zekâ (AI) | Python, NumPy ve scikit-learn | Sentetik verileri üretir, Random Forest modelini eğitir ve ölçümleri sınıflandırır. |

## Testler ve kapsam

Beş otomatik test 12 hücre konumunu üç arıza türüyle birlikte kontrol eder. Ayrıca modelin yalnızca ölçümleri kullandığını, yanlış hücre veya oturum için onay verilmediğini, geçersiz ölçümün reddedildiğini ve serbest gösterim modunun çalıştığını doğrular.

Unity Editor'da **XR Device Simulator** ile klavye ve fare kullanılarak örnek servis senaryosu baştan sona tamamlandı. Hücre değişiminden sonra ekran **NORMAL** durumuna döndü. Paket araca takılıp araç indirildiğinde görev panelinde **14/14** görüldü. Paneldeki yüzde, tamamlanan görevlerin oranını gösterir.

Uygulama, bir oturumda tek bir hücrenin arızalandığı senaryoları ele alır. Birleşik arıza, aynı hücrede düşük gerilim ve aşırı ısınmanın birlikte görülmesidir. Model anlık ölçümleri sınıflandırır. Gelecekteki arızaların tahmini ve gerçek araç verileriyle doğrulama bu çalışmanın kapsamı dışındadır.

