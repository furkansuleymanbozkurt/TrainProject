using Game.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Runtime
{
    /// <summary>
    /// The first trip, one instruction at a time. Each step watches the game itself, so doing the
    /// thing moves on and doing it early skips the step.
    /// </summary>
    public sealed class Tutorial
    {
        private enum Step
        {
            Welcome,
            LayRails,
            Load,
            PickTown,
            Drive,
            Sell,
            Plates,
            Connect,
            Finish,
            Done
        }

        private const int Home = 0, Second = 1, Third = 2;
        private const int StepCount = (int)Step.Done;

        private readonly IronCaravanGame _game;
        private readonly RectTransform _root, _pointer;
        private readonly Text _text, _count;
        private readonly Button _next;
        private Step _step = (Step)(-1);
        private RectTransform _highlight;
        private Watched _shown;

        public bool Active => _step != Step.Done;

        public Tutorial(IronCaravanGame game, RectTransform parent)
        {
            _game = game;
            _root = Ui.Put(Ui.Card("Tutorial", parent), Ui.Bottom, -76f, 112f, 840f, 132f);
            _count = Ui.Put(Ui.Label(_root, "", 20, TextAnchor.MiddleLeft, Ui.Gold, true), Ui.TopLeft, 24f, -8f, 300f, 28f);
            _text = Ui.Put(Ui.Label(_root, "", 23, TextAnchor.UpperLeft), Ui.TopLeft, 24f, -38f, 630f, 88f);
            _text.lineSpacing = 0.92f;
            _next = Ui.Put(Ui.MakeButton(_root, "Devam", 25, Next, out _, Ui.Good), Ui.Right, -20f, -12f, 150f, 56f);
            var skip = Ui.Put(Ui.MakeButton(_root, "Eğitimi geç", 18, Skip, out _, Ui.Quiet), Ui.TopRight, -20f, -8f, 150f, 28f);
            skip.GetComponent<Image>().color = Ui.Quiet;

            _pointer = Ui.Rect("Pointer", parent);
            var frame = Ui.Frame(_pointer, Ui.Gold, 14, 5f);
            Object.Destroy(frame.GetComponent<LayoutElement>());
            _pointer.gameObject.SetActive(false);

            _game.Session.ContractsEnabled = false;
            Go(Step.Welcome);
        }

        public void Destroy()
        {
            Object.Destroy(_root.gameObject);
            Object.Destroy(_pointer.gameObject);
        }

        private void Next()
        {
            _game.Sfx.Click();
            Go(_step + 1);
        }

        private void Skip()
        {
            _game.Sfx.Click();
            Go(Step.Done);
        }

        private void Go(Step step)
        {
            if (step == _step) return;
            if (_step >= 0 && step != Step.Done) _game.Sfx.Bell();
            _step = step;
            _shown = default;
            _game.Markers.ClearMarkers();
            if (step != Step.Done) return;

            _game.Session.ContractsEnabled = true;
            Profile.TutorialDone = true;
            Profile.Save();
            _root.gameObject.SetActive(false);
            _pointer.gameObject.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            _root.gameObject.SetActive(visible && Active);
            if (!visible) _pointer.gameObject.SetActive(false);
        }

        /// <summary>Text for the step; the variant changes when the player is somewhere unexpected.</summary>
        private void Say(int variant, string text, bool button = false)
        {
            if (!_shown.Changed((int)_step * 10 + variant)) return;
            _text.text = text;
            _count.text = $"İlk sefer · {(int)_step + 1}/{StepCount}";
            _next.gameObject.SetActive(button);
        }

        public void Update()
        {
            if (!Active) return;
            var s = _game.Session;
            var station = _game.Station;
            bool building = _game.Builder.Tool != BuildTool.None;
            _highlight = null;
            _game.Markers.ClearMarkers();

            switch (_step)
            {
                case Step.Welcome:
                    Say(0, "Hoş geldin, makinist! Şehirleri rayla bağla, mal taşı, kazan.\nHaritayı <color=#FFCF5C>sağ tuşla sürükle</color>, tekerlekle yakınlaş.", true);
                    break;

                case Step.LayRails:
                    if (s.IsConnected(Second)) { Go(Step.Load); break; }
                    if (!building)
                    {
                        Say(0, "Tuzlu'ya giden hatta bir boşluk var.\n<color=#FFCF5C>Ray Döşe</color>'ye bas (kısayol: 1).");
                        _highlight = _game.RailButton;
                    }
                    else Say(1, "İşaretlerin üstünde <color=#FFCF5C>sol tuşu basılı tutup sürükle</color>, bırak.\nMakas, viraj ve köprüler kendiliğinden oluşur.");
                    _game.Markers.Mark(new Cell(5, 3));
                    _game.Markers.Mark(new Cell(6, 3));
                    break;

                case Step.Load:
                    if (s.Train.CargoOf(Good.Grain) > 0) { Go(Step.PickTown); break; }
                    if (building) Say(0, "Hat tamam! Aracı bırakmak için <color=#FFCF5C>sağ tıkla</color> ya da Esc'e bas.");
                    else if (s.DockedCity == null || s.DockedCity.Index != Home) Say(1, "Kervanköy'e dön: tabelasına tıkla ve <color=#FFCF5C>W</color> ile sür.");
                    else
                    {
                        Say(2, "Kervanköy tahıl üretiyor, burada ucuz. Tuzlu ise tahıl arıyor.\nTahıl satırındaki <color=#FFCF5C>Al</color> düğmesine bas.");
                        _highlight = station.BuyButton(Good.Grain);
                    }
                    break;

                case Step.PickTown:
                    if ((s.Route != null && s.Route.City == Second) || IsAt(Second)) { Go(Step.Drive); break; }
                    Say(0, "Vagon doldu. Şimdi durağını seç: <color=#FFCF5C>Tuzlu</color>.\nHaritadaki tabelaya tıklamak da olur; makaslar kendiliğinden ayarlanır.");
                    if (station.Visible) _highlight = station.TownButton(Second);
                    break;

                case Step.Drive:
                    if (IsAt(Second)) { Go(Step.Sell); break; }
                    if (s.Route == null) Say(1, "Tuzlu'nun tabelasına tıkla, sonra <color=#FFCF5C>W</color> tuşunu basılı tut.");
                    else if (s.Route.Direction < 0) Say(2, "Hedef arkanda kaldı: <color=#FFCF5C>S</color> tuşunu basılı tut.");
                    else Say(0, "<color=#FFCF5C>W</color> tuşunu basılı tut. Tren durağa gelince kendi yavaşlar.\n<color=#FFCF5C>S</color> fren yapar, <color=#FFCF5C>H</color> düdük çalar.");
                    break;

                case Step.Sell:
                    if (s.Train.CargoOf(Good.Grain) == 0) { Go(Step.Plates); break; }
                    Say(0, "Vardın! Yolcular biletini ödeyip indi.\nTahılın yanındaki yeşil <color=#FFCF5C>Sat</color> düğmesiyle kârını al.");
                    if (station.Visible) _highlight = station.SellButton(Good.Grain);
                    break;

                case Step.Plates:
                    Say(0, "Tabelaları oku: <color=#9BE38A>yeşil</color> daire şehrin ürettiği, <color=#FFB04A>turuncu</color> daire aradığı mal.\nAradığını götürdükçe şehir büyür, daha iyi öder.", true);
                    _highlight = null;
                    break;

                case Step.Connect:
                    if (s.IsConnected(Third)) { Go(Step.Finish); break; }
                    if (!building)
                    {
                        Say(0, "Sıra Karadağ'da. <color=#FFCF5C>Ray Döşe</color> ile Tuzlu'nun öbür ucundan\nKaradağ'a hat çek.");
                        _highlight = _game.RailButton;
                    }
                    else Say(1, "İşaretleri tek çizgide takip et: sağa, sonra yukarı.\nHata yaparsan <color=#FFCF5C>Ctrl+Z</color> parayı da geri verir.");
                    _game.Markers.Mark(new Cell(10, 3));
                    _game.Markers.Mark(new Cell(11, 3));
                    _game.Markers.Mark(new Cell(11, 4));
                    _game.Markers.Mark(new Cell(11, 5));
                    break;

                case Step.Finish:
                    Say(0, $"Bütün şehirler bağlı! Kasada <color=#FFCF5C>{s.Level.TargetMoney} altın</color> olunca bölüm biter.\nSiparişler ve Atölye işini hızlandırır. İyi yolculuklar!", true);
                    _highlight = _game.GoalBox;
                    break;
            }

            ShowPointer();
        }

        private bool IsAt(int city) => _game.Session.DockedCity != null && _game.Session.DockedCity.Index == city;

        private void ShowPointer()
        {
            bool on = _highlight != null && _highlight.gameObject.activeInHierarchy;
            if (_pointer.gameObject.activeSelf != on) _pointer.gameObject.SetActive(on);
            if (!on) return;
            _pointer.pivot = _highlight.pivot;
            _pointer.position = _highlight.position;
            float grow = 8f + Mathf.Sin(Time.unscaledTime * 6f) * 5f;
            _pointer.sizeDelta = _highlight.rect.size + Vector2.one * grow * 2f;
            _pointer.anchoredPosition += (_highlight.pivot - Vector2.one * 0.5f) * grow * 2f;
        }
    }
}
