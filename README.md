# Iron Caravan

Bozkırda geçen, izometrik bir tren ticareti oyunu. Şehirleri rayla bağla, birinin ürettiğini ötekine sat, treni büyüt, hedef altına ulaş. Unity 6000.3.5f1, URP.

![Menü](Docs/Ekranlar/menu.jpg)
![İstasyon](Docs/Ekranlar/istasyon.jpg)
![Köprü](Docs/Ekranlar/kopru.jpg)

## Çalıştırma

1. Projeyi Unity 6000.3.5f1 ile aç.
2. Üst menüden **Iron Caravan > Oyunu Aç ve Oynat**, ya da `Assets/Scenes/IronCaravan.unity` sahnesini açıp Play.
3. Windows sürümü için **Iron Caravan > Build Windows Player** (çıktı: `Builds/Windows`).

`Assets/Scenes/Game.unity` ilk haftanın deneme sahnesidir, oyunun parçası değildir.

## Nasıl oynanır

Döngü: **istasyon → yolculuk → pazar → geliştirme**. İlk bölüm bunu adım adım öğretir.

| Tuş | İş |
| --- | --- |
| W / S | Hızlan / fren ve geri |
| 1, sol tuşla sürükle | Ray döşe (makas, viraj ve köprü kendiliğinden oluşur) |
| 2 | Ray sök |
| Ctrl+Z / Ctrl+Y | Geri al / yinele |
| Sağ tuşla sürükle, tekerlek | Kamerayı kaydır, yakınlaş |
| Şehir tabelasına tıkla | Hedef durağı seç (makaslar ayarlanır) |
| T / F / H | Treni çevir / takip et / düdük |
| Esc | Aracı bırak, duraklat |

Tabelada yeşil daire şehrin ürettiği, turuncu daire aradığı maldır.

- **Kazanma:** bütün şehirler bağlı ve kasa hedefte. Süreye göre 1-3 yıldız.
- **Kaybetme:** para, yük ve yolcu bitince.
- **Bölümler:** beş bölüm ve serbest mod. Yarım kalan sefer menüden sürer.

## Kod yapısı

| Derleme | İçerik |
| --- | --- |
| `Game.Collections` | Kendi veri yapılarımız |
| `Game.Simulation` | Saf C# oyun çekirdeği, UnityEngine referansı yok |
| `Game.Runtime` | Görüntü, girdi, arayüz ve ses |
| `Game.Editor` | Sahne kurucu ve derleme menüsü |
| `Tests` | EditMode testleri |

| Yapı | Kullanıldığı yer | Maliyet |
| --- | --- | --- |
| `ArrayStack` | Ray geri al / yinele | Push, Pop: O(1) amortize |
| `RingQueue` | Peronda bekleyen yolcular | Enqueue, Dequeue: O(1) amortize |
| `DoublyLinkedList` | Vagon dizisi | Ekle, çıkar: O(1); ters çevir: O(n) |
| `MinHeap` | Rota bulma (Dijkstra) | Push, Pop: O(log n) |
| `MergeSort` | Pazar listesi | O(n log n), kararlı |

Oynanış kodunda hazır `Stack`, `Queue`, `LinkedList`, `PriorityQueue`, `Sort` ve `OrderBy` kullanılmaz; `BannedApiTests` bunu denetler.

## Testler

**Window > General > Test Runner > EditMode > Run All**. Testlerden biri, beş bölümü baştan sona oynayan bir bottur; her bölümün kazanılabildiğini gösterir.

Haritalar `LevelCatalog.cs` içinde metin olarak durur, `Resources/Levels.asset` üzerinden düzenlenebilir.

## Lisans

Yazı tipleri Alfa Slab One ve Fira Sans, SIL Open Font License ile dağıtılır (`Assets/Main/Game/Fonts`). Tasarım belgesi: `Assets/GDD.pdf`.
