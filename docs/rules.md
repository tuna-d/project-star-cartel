# Star Cartel — Kurallar ve Kart Tablosu

Kaynak: claude.ai "portfolio" projesindeki `star-cartel-kurallar-ve-kart-tablosu` dokümanı (2026-09-17). Kart sayıları ve vergi değerleri Monopoly Deal ile birebir aynıdır; isimler, tema ve para birimi orijinaldir.

## Para birimi: Kristal (Kr)
- Yazım: önce sayı, sonra kristal işareti, boşluk yok (`5◆`). Metin yedeği: `5 Kr`. "M" çarpanı yok.
- Değer renkleri: 1 #9FE8FF, 2 #2FE6C4, 3 #5FD36A, 4 #8C7BFF, 5 #E257C8, 10 #F2C14E.

## Kart dağılımı (110)
| Kategori | Adet | Detay |
|---|---|---|
| Para | 20 | 6×1, 5×2, 3×3, 3×4, 2×5, 1×10 Kr (toplam 57 Kr) |
| Gezegen | 28 | 10 yıldız sistemi (aşağıda) |
| Gezegen wildcard | 11 | 9 Çoklu Sistem Kolonisi + 2 Bağımsız Filo |
| Aksiyon | 34 | aşağıdaki tablo (vergi faturaları hariç) |
| Vergi faturası | 13 | 10 Bölgesel (5 çift × 2) + 3 Evrensel |
| Kural kartı | 4 | dijitalde oyun içi kullanılmaz, tutorial ekranına dönüşür |

Oynanan deste **106 karttır** (110 − 4 kural kartı). Kural kartları GameCore'da hiç yoktur; tutorial Presentation katmanının işidir.

## Yıldız sistemleri
Vergi = sahip olunan gezegen sayısına göre talep edilen tutar. Nakit değeri = kartın sol üst rozeti (yaygın bilinen orijinal değerler; veri girişinde tekrar doğrula).

| Sistem | Orijinal | Renk | Gezegen | Nakit | Vergi 1 | Vergi 2 | Vergi 3 | Vergi 4 |
|---|---|---|---|---|---|---|---|---|
| Orion | Railroad | #F1F4FA | 4 | 2 | 1 | 2 | 3 | 4 (tam) |
| Andromeda | Green | #2ECC71 | 3 | 4 | 2 | 4 | 7 (tam) | — |
| Cassiopeia | Red | #D63AF9 | 3 | 3 | 2 | 3 | 6 (tam) | — |
| Centaurus | Yellow | #FFD43B | 3 | 3 | 2 | 4 | 6 (tam) | — |
| Pegasus | Orange | #FF8C2B | 3 | 2 | 1 | 3 | 5 (tam) | — |
| Aquila | Pink/Purple | #FF7EB6 | 3 | 2 | 1 | 2 | 4 (tam) | — |
| Cygnus | Light Blue | #4CC9F0 | 3 | 1 | 1 | 2 | 3 (tam) | — |
| Draco (premium) | Dark Blue | #4361EE | 2 | 4 | 3 | 8 (tam) | — | — |
| Lyra | Brown | #A0683A | 2 | 1 | 1 | 2 (tam) | — | — |
| Phoenix | Utility | #B5E61D | 2 | 2 | 1 | 2 (tam) | — | — |

## Gezegen wildcard'ları
Eşleşmeler ve nakit değerleri orijinal oyunla birebir aynıdır (Railroad = Orion, Green = Andromeda, Dark Blue = Draco, Utility = Phoenix, Light Blue = Cygnus, Brown = Lyra, Pink = Aquila, Orange = Pegasus, Red = Cassiopeia, Yellow = Centaurus).

**Çoklu Sistem Kolonisi / Dual Planet (9)**, iki sistemden birine konur:
| Eşleşme | Adet | Nakit |
|---|---|---|
| Draco/Andromeda | 1 | 4 |
| Andromeda/Orion | 1 | 4 |
| Cygnus/Orion | 1 | 4 |
| Phoenix/Orion | 1 | 2 |
| Cygnus/Lyra | 1 | 1 |
| Aquila/Pegasus | 2 | 2 |
| Cassiopeia/Centaurus | 2 | 3 |

**Bağımsız Filo / Rogue Planet (2)**: herhangi bir sisteme konur, ama yalnızca o sistemde Rogue Planet olmayan bir gezegeninin bulunduğu ve yeri olan bir gruba; ya da hiçbir sisteme ait olmadan masaya konur (aşağıya bak). Nakit değeri 0; nakit olarak oynanamaz, ödemede kullanılamaz.

**Unassigned Rogue Planet (ev kuralı, ADR-0004):** Rogue Planet, hiçbir yıldız sistemine atanmadan masaya tek başına ya da diğer Unassigned Rogue Planet'lerle birlikte konabilir. Unassigned Rogue Planet'ler kendi başlarına asla tam sistem oluşturmaz ve vergi getirmez. Bir gezegeni (Planet ya da Dual Planet) elden oynarken, grubunda yer varsa onu bir Unassigned Rogue Planet'in üstüne koymayı seçebilirsin: o tek Rogue Planet gezegenin grubuna katılır, diğerleri unassigned kalır; bu tek bir hak kullanır. Ödeme, Uydu Casusluğu ya da Gezegen Takası ile sana bir gezegen geldiğinde ve Unassigned Rogue Planet'lerinden en az biri onun grubunda yer bulabiliyorsa, sana o gezegeni normal şekilde mi yoksa bir Unassigned Rogue Planet'in üstüne mi koymak istediğin sorulur (her gelen gezegen için ayrı ayrı). Üstüne koyarsan o tek Rogue Planet gezegenin grubuna katılır ve hak kullanılmaz; diğer Unassigned Rogue Planet'ler yerinde kalır, istersen onları sonra bir hak kullanarak taşıyabilirsin. Süre (Turn Timer) dolarsa katılmazlar. Bir Rogue Planet'i bir gruptan unassigned'a ya da unassigned'dan bir gruba taşımak wildcard taşımasıdır ve bir hak kullanır. Grubundaki diğer gezegenleri giden (ödeme, Uydu Casusluğu, Gezegen Takası ya da bir Dual Planet'in taşınmasıyla) wildcard Rogue Planet yeniden unassigned olur; Sistem İstilası ile alınmış (captured) Rogue Planet ise olmaz. Sadece Rogue Planet'lerden oluşan bir grup kurulamaz. Resmi kurallarda çok renkli joker tek başına masaya konamaz.

**Rogue Planet tek başına alınmaz (ev kuralı, ADR-0004):** Uydu Casusluğu ve Gezegen Takası bir Rogue Planet'i ne alabilir ne verebilir; ödemede de kullanılamaz. Rogue Planet el değiştirmenin tek yolu, içinde bulunduğu tamamlanmış sistemin Sistem İstilası ile alınmasıdır. Bu şekilde alınan Rogue Planet artık wildcard değildir (captured): taşınamaz ve o sistemde kalıcı olarak kalır, sistemin diğer gezegenleri gitse ve tek başına kalsa bile. Resmi kurallarda Rogue Planet (çok renkli joker) Sly Deal ve Forced Deal ile alınabilir.

**Wildcard taşıma (ev kuralı, ADR-0004):** Kendi turunda masandaki bir Dual Planet'i ya da Rogue Planet'i uyduğu başka bir sisteme taşıyabilirsin; her taşıma turun 3 hakkından birini kullanır, hakkın kalmadıysa taşıyamazsın. Resmi kurallarda bu taşıma bedavadır. Ödeme, Uydu Casusluğu ya da Gezegen Takası ile el değiştiren Dual Planet, önceki sahibinin masasında bulunduğu yıldız sistemine doğrudan geçer; kimseye sorulmaz ve hak kullanılmaz. Yeni sahibinde o sistem zaten tamamlanmışsa ikinci bir gezegen grubu başlatır; üçüncü tam sistemi tamamlıyorsa oyun hemen kazanılır. Yeni sahibi onu daha sonra kendi turunda, her wildcard taşıması gibi bir hak kullanarak diğer sistemine taşıyabilir. Resmi kurallarda alan oyuncu joker kartın rengini seçer.

## Vergi faturaları
**Bölgesel Vergi Faturası / Regional Tax Levy (10 = 5 çift × 2, nakit 1):** Draco/Andromeda, Cassiopeia/Centaurus, Aquila/Pegasus, Cygnus/Lyra, Orion/Phoenix. Karttaki iki sistemden birinin güncel vergisini **tüm rakiplerden** alırsın.
**Evrensel Vergi Faturası / Universal Tax Levy (3, nakit 3):** sahip olduğun herhangi bir sistemin güncel vergisini **seçtiğin tek rakipten** alırsın.

## Aksiyon kartları
| Kart (orijinal) | Adet | Nakit | Etki |
|---|---|---|---|
| Sistem İstilası (Deal Breaker) | 2 | 5 | Rakibin tamamlanmış bir sistemini, üzerindeki istasyon/kolonilerle ve Rogue Planet'lerle birlikte al; alınan Rogue Planet'ler artık wildcard değildir. |
| Uydu Casusluğu (Sly Deal) | 3 | 3 | Rakibin tamamlanmamış bir sistemindeki tek bir gezegeni çal (Rogue Planet hariç). |
| Gezegen Takası (Forced Deal) | 3 | 3 | Kendi gezegenlerinden birini, rakibin tamamlanmamış bir sistemindeki gezegenle takas et (Rogue Planet hariç). Vereceğin gezegen tam bir sistemden de olabilir, sistem bozulur; ama üzerinde Space Station ya da Orbital Colony olan sistemden verilemez. |
| Zorunlu Vergi Tahsilatı (Debt Collector) | 3 | 3 | Seçtiğin bir oyuncudan 5 Kr al. |
| Galaktik Kutlama (It's My Birthday) | 3 | 2 | Diğer tüm oyunculardan 2'şer Kr al. |
| Çifte Vergi (Double The Rent) | 2 | 1 | Aynı turda bir vergi faturasıyla birlikte oynanır, tutarı ikiye katlar (iki tanesi dörde katlar). Tek başına oynanamaz. |
| Uydu İstasyonu (House) | 3 | 3 | Sadece tamamlanmış sisteme (Orion ve Phoenix hariç); vergiye +3 Kr. |
| Yörünge Kolonisi (Hotel) | 2 | 4 | Sadece Uydu İstasyonu olan tamamlanmış sisteme; vergiye +4 Kr daha. |
| Kalkanları Kaldır (Just Say No) | 3 | 4 | Sana karşı oynanan bir aksiyonu (vergi dahil) iptal et. Karşı Kalkanları Kaldır ile zincirlenebilir. |
| Warp Sıçraması (Pass Go) | 10 | 1 | 2 kart çek. |

## Kurallar
**Amaç:** İlk 3 **farklı** tam yıldız sistemini oluşturan kazanır. Kontrol her durum değişiminden sonra yapılır; başkasının turunda (ör. ödeme olarak gezegen alarak) üç sisteme ulaşan da anında kazanır.
**Kartların tükenmesi (Deck Exhaustion):** Çekme destesi, atma destesi (Played Pile) ve bütün eller aynı anda boşalırsa (ve bekleyen bir karar yoksa) kimse kart çekemez ya da oynayamaz; oyun hemen biter. En çok farklı tam yıldız sistemine sahip oyuncu kazanır; bunda eşitlik varsa hazinesindeki toplam Kr değeri en yüksek olan kazanır.
**Beraberlik (Tie):** Kartların tükenmesinde hem tam sistem sayısında hem hazine değerinde eşit olan oyuncular birlikte kazanır.
**Kurulum:** 106 oynanabilir kart karıştırılır, herkese 5 kart. Kalanlar çekme destesi. 2-5 oyuncu.
**Tur:**
1. 2 kart çek. Turuna elinde 0 kartla başlıyorsan 5 kart çek.
2. En fazla 3 hamle yap (zorunlu değil). Elden oynanan her kart ve masadaki bir gezegen wildcard'ının taşınması bu hakka sayılır.
3. Hamle hakkın kalmışken elinde 7'den fazla kart varsa turu bitiremezsin: elin 7'ye inene ya da hakların bitene kadar oynamaya devam edersin (her kart her zaman oynanabilir). Tur sonunda elinde hâlâ 7'den fazla kart varsa fazlasını at. Turn Timer dolarsa tur yine biter ve fazlası atılır. (ADR 0007)

**Bir kartı oynamanın üç yolu:**
- Nakit: hazine alanına koy, rozetteki Kr değeri kadar sayılır. Para ve aksiyon kartları nakit olarak oynanabilir.
- Gezegen: gezegen veya wildcard, ilgili sisteme konur; Rogue Planet unassigned da konabilir.
- Aksiyon: etkisi uygulanır.

**Ödeme:**
1. Ödeyen, hazinesinden ve masasından (gezegenler, istasyon/koloniler) hangi kartlarla ödeyeceğini serbestçe seçer. Rogue Planet ödemede kullanılamaz.
2. Toplam varlığı borçtan azsa hepsini verir; borç birikmez. Hiç varlığı yoksa ödemez.
3. Para üstü verilmez; alacaklı fazla ödemeyi de kabul eder.
4. Alınan gezegenler alacaklının masasına, nakit kartlar hazinesine gider.
5. Eklentili bir sistem eksik kalırsa istasyon/koloniler sahibinin hazinesine nakit olarak geçer.

**Diğer:**
- İstasyon/koloni olan sistem Sistem İstilası ile alınırsa eklentiler de geçer.
- Çekme destesi biterse atma destesi (Played Pile) karıştırılıp yeni çekme destesi olur.
- Atma destesi (Played Pile) açıktır: herkes içindeki kartları atıldıkları sırayla görebilir.
- Konuma gelme/üzerinden geçme mekaniği yoktur.
- Kalkanları Kaldır, sana karşı oynanan bir aksiyona yanıt olarak oynandığında 3 kart hakkından sayılmaz; kendi turunda zincire karşılık oynanan sayılır; bu yüzden hakkı bitmiş oyuncu kendi aksiyonunu geri getiremez. Herkesi hedefleyen aksiyonlarda her hedef ayrı karar verir. Çifte Vergi'li bir faturaya kalkan kaldırılırsa ikisi birlikte iptal olur. Ödeme isteyen bir aksiyonda (vergi faturası, Zorunlu Vergi Tahsilatı, Galaktik Kutlama) ödeyebileceği hiçbir şeyi olmayan hedefe (Rogue Planet ödemede sayılmaz) kalkan sorulmaz; ödemesi boş olarak geçer (Nothing to Pay).
- Burada belirtilmeyen her durumda resmi Monopoly Deal kuralları geçerlidir.
