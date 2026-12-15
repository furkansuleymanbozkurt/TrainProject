using System.Collections.Generic;
using System.Text;
using Game.Simulation;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Game.Runtime
{
    /// <summary>
    /// The whole HUD, built in code: top status bar, town list, build toolbar, station market,
    /// toasts, income pop-ups, town name tags, title and end screens.
    /// </summary>
    public sealed class GameUI : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color(0.13f, 0.1f, 0.08f, 0.88f);
        private static readonly Color PanelLight = new Color(0.24f, 0.18f, 0.13f, 0.95f);
        private static readonly Color ButtonColor = new Color(0.55f, 0.3f, 0.14f, 1f);
        private static readonly Color ButtonActive = new Color(0.9f, 0.58f, 0.2f, 1f);
        private static readonly Color TextColor = new Color(0.98f, 0.93f, 0.84f);
        private static readonly Color Muted = new Color(0.78f, 0.7f, 0.6f);
        private static readonly Color Gold = new Color(1f, 0.82f, 0.35f);
        private static readonly Color Bad = new Color(1f, 0.45f, 0.35f);

        private IronCaravanGame _game;
        private Font _font;
        private RectTransform _root;

        private Text _money, _goal, _towns, _speed, _clock;
        private Text _townList;
        private readonly Dictionary<BuildTool, Image> _toolButtons = new Dictionary<BuildTool, Image>();
        private Text _toolHint;

        private RectTransform _station;
        private Text _stationTitle, _stationInfo, _consist;
        private readonly Text[] _goodLines = new Text[Goods.Count];
        private readonly Button[] _buyButtons = new Button[Goods.Count];
        private readonly Button[] _sellButtons = new Button[Goods.Count];
        private readonly Text[] _buyLabels = new Text[Goods.Count];
        private readonly Text[] _sellLabels = new Text[Goods.Count];

        private RectTransform _toastBox;
        private readonly List<(Text text, float until)> _toasts = new List<(Text, float)>();
        private readonly List<(RectTransform rect, Text text, float born)> _pops = new List<(RectTransform, Text, float)>();

        private RectTransform _tagsRoot;
        private readonly List<(Text text, Transform anchor)> _tags = new List<(Text, Transform)>();

        private GameObject _title, _end;
        private Text _endTitle, _endBody;
        private float _slowTimer;

        public void Init(IronCaravanGame game)
        {
            _game = game;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildCanvas();
            BuildTopBar();
            BuildTownList();
            BuildToolbar();
            BuildStation();
            BuildToasts();
            BuildTitle();
            BuildEnd();
            Rebind();
        }

        /// <summary>Hooks the HUD to the current session after a (re)start.</summary>
        public void Rebind()
        {
            if (_end != null) _end.SetActive(false);
            foreach (var (text, _) in _tags) Destroy(text.gameObject);
            _tags.Clear();

            var anchors = _game.World.CityAnchors;
            foreach (var city in _game.Session.Cities)
            {
                var t = MakeText(_tagsRoot, city.Name, 26, TextAnchor.MiddleCenter, TextColor);
                t.rectTransform.sizeDelta = new Vector2(260f, 40f);
                var outline = t.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
                outline.effectDistance = new Vector2(2f, -2f);
                _tags.Add((t, anchors[city.Index]));
            }

            RefreshCities();
            RefreshStation();
        }

        public void ShowTitle() => _title.SetActive(true);

        public void Toast(string message)
        {
            var t = MakeText(_toastBox, message, 26, TextAnchor.MiddleCenter, TextColor);
            var bg = t.gameObject.AddComponent<Outline>();
            bg.effectColor = new Color(0f, 0f, 0f, 0.85f);
            bg.effectDistance = new Vector2(2f, -2f);
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 36f;
            _toasts.Add((t, Time.unscaledTime + 3.5f));
            while (_toasts.Count > 4)
            {
                Destroy(_toasts[0].text.gameObject);
                _toasts.RemoveAt(0);
            }
        }

        public void Income(int amount, string what)
        {
            var t = MakeText(_root, $"+{amount} altın  ({what})", 30, TextAnchor.MiddleCenter, Gold);
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.9f);
            o.effectDistance = new Vector2(2f, -2f);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(600f, 50f);
            rt.anchoredPosition = new Vector2(0f, 80f);
            _pops.Add((rt, t, Time.unscaledTime));
        }

        public void OnDocked(City city) => RefreshStation();

        public void RefreshCities()
        {
            if (_townList == null || _game.Session == null) return;
            var s = _game.Session;
            var sb = new StringBuilder();
            foreach (var city in s.Cities)
            {
                bool linked = s.IsConnected(city.Index);
                sb.Append(linked ? "<color=#8CE67F>●</color> " : "<color=#B0A090>○</color> ");
                sb.Append("<b>").Append(city.Name).Append("</b>");
                if (city.WaitingCount > 0) sb.Append("  <color=#F2D27A>").Append(city.WaitingCount).Append(" yolcu</color>");
                sb.Append('\n');
                sb.Append("   <size=17><color=#C8B8A0>");
                AppendGoods(sb, city, Demand.Produces, "Üretir: ");
                AppendGoods(sb, city, Demand.Wants, "  İster: ");
                sb.Append("</color></size>\n");
            }
            _townList.text = sb.ToString();
        }

        private static void AppendGoods(StringBuilder sb, City city, Demand demand, string label)
        {
            bool first = true;
            for (int g = 0; g < Goods.Count; g++)
            {
                if (city.DemandFor((Good)g) != demand) continue;
                sb.Append(first ? label : ", ").Append(Goods.Name((Good)g));
                first = false;
            }
        }

        public void ShowEnd(SessionState state)
        {
            if (state == SessionState.Playing) return;
            var s = _game.Session;
            _end.SetActive(true);
            bool won = state == SessionState.Won;
            _endTitle.text = won ? "Bozkır Seninle!" : "İflas";
            _endTitle.color = won ? Gold : Bad;
            int minutes = (int)(s.Elapsed / 60f);
            int seconds = (int)(s.Elapsed % 60f);
            _endBody.text = (won
                    ? "Bütün şehirler demiryoluna bağlandı ve hedef servete ulaştın."
                    : "Kasada para kalmadı, satacak yükün de yok.")
                + $"\n\nSüre: {minutes:00}:{seconds:00}    Kazanç: {s.Earned} altın    Taşınan: {s.Delivered}"
                + $"\nBağlı şehir: {s.ConnectedCount}/{s.Cities.Length}    Kasa: {s.Wallet.Money} altın";
        }

        private void Update()
        {
            if (_game == null || _game.Session == null) return;
            var s = _game.Session;

            _money.text = $"{s.Wallet.Money} altın";
            _money.color = s.Wallet.Money < 60 ? Bad : Gold;
            _goal.text = $"Hedef {s.Level.TargetMoney}";
            _towns.text = $"Şehir {s.ConnectedCount}/{s.Cities.Length}";
            _speed.text = $"{Mathf.Abs(s.Train.Speed) * 8f:0} km/s" + (s.Train.Speed < -0.05f ? " (geri)" : "");
            int m = (int)(s.Elapsed / 60f);
            _clock.text = $"{m:00}:{(int)(s.Elapsed % 60f):00}";

            UpdateToolbar();
            UpdateToasts();
            UpdatePops();
            UpdateTags();

            _slowTimer -= Time.unscaledDeltaTime;
            if (_slowTimer <= 0f)
            {
                _slowTimer = 0.25f;
                RefreshCities();
                RefreshStation();
            }
        }

        private void UpdateToolbar()
        {
            var b = _game.Builder;
            foreach (var pair in _toolButtons) pair.Value.color = pair.Key == b.Tool ? ButtonActive : ButtonColor;

            string rot = "↑→↓←".Substring(b.Rotation, 1);
            if (b.Tool == BuildTool.None)
                _toolHint.text = "Araç yok: makasa tıkla, yönünü değiştir.";
            else if (b.HasHover)
            {
                int cost = b.CostAt(b.Hover);
                string price = cost >= 0 ? $"{cost} altın" : $"+{-cost} altın iade";
                _toolHint.text = b.Tool == BuildTool.Bulldoze ? $"Sök: {price}" : $"Yön {rot}  ·  {price}";
            }
            else _toolHint.text = $"Yön {rot}";
        }

        private void UpdateToasts()
        {
            float now = Time.unscaledTime;
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                var (t, until) = _toasts[i];
                float left = until - now;
                if (left <= 0f)
                {
                    Destroy(t.gameObject);
                    _toasts.RemoveAt(i);
                    continue;
                }
                var c = t.color;
                c.a = Mathf.Clamp01(left / 0.6f);
                t.color = c;
            }
        }

        private void UpdatePops()
        {
            float now = Time.unscaledTime;
            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                var (rt, text, born) = _pops[i];
                float age = now - born;
                if (age > 1.8f)
                {
                    Destroy(rt.gameObject);
                    _pops.RemoveAt(i);
                    continue;
                }
                rt.anchoredPosition = new Vector2(0f, 80f + age * 70f);
                var c = text.color;
                c.a = Mathf.Clamp01((1.8f - age) / 0.5f);
                text.color = c;
            }
        }

        private void UpdateTags()
        {
            var cam = _game.ViewCamera;
            if (cam == null) return;
            var s = _game.Session;
            for (int i = 0; i < _tags.Count; i++)
            {
                var (text, anchor) = _tags[i];
                if (anchor == null) continue;
                Vector3 p = cam.WorldToScreenPoint(anchor.position);
                bool visible = p.z > 0f;
                text.enabled = visible;
                if (!visible) continue;
                text.rectTransform.position = p;
                text.color = s.IsConnected(i) ? TextColor : Muted;
            }
        }

        private void RefreshStation()
        {
            if (_station == null) return;
            var s = _game.Session;
            var city = s.DockedCity;
            _station.gameObject.SetActive(city != null && s.State == SessionState.Playing);
            if (city == null) return;

            _stationTitle.text = $"{city.Name} İstasyonu";
            for (int g = 0; g < Goods.Count; g++)
            {
                var good = (Good)g;
                int onboard = s.Train.CargoOf(good);
                var demand = city.DemandFor(good);
                string tag = demand == Demand.Wants ? " <color=#8CE67F>(ister)</color>" : demand == Demand.Produces ? " <color=#F2D27A>(üretir)</color>" : "";
                _goodLines[g].text = $"{Goods.Name(good)}{tag}\n<size=17><color=#C8B8A0>Vagonda {onboard}</color></size>";

                bool canBuy = city.Produces(good);
                _buyButtons[g].gameObject.SetActive(canBuy);
                _buyLabels[g].text = canBuy ? $"Al {city.BuyPrice(good)}" : "";
                _sellButtons[g].interactable = onboard > 0;
                _sellLabels[g].text = $"Sat {city.SellPrice(good)}";
            }

            _stationInfo.text = $"Bekleyen yolcu: {city.WaitingCount}    Boş koltuk: {s.Train.FreeSeats}    Yolcu: {s.Train.Riders}";

            var sb = new StringBuilder("Tren: ");
            if (s.Train.Wagons.Count == 0) sb.Append("sadece lokomotif");
            foreach (var w in s.Train.Wagons)
            {
                if (w.Kind == WagonKind.Cargo)
                    sb.Append(w.Load > 0 ? $"[{Goods.Name(w.Good)} {w.Load}/{w.Capacity}] " : $"[Yük boş] ");
                else
                    sb.Append($"[Yolcu {w.Load}/{w.Capacity}] ");
            }
            _consist.text = sb.ToString();
        }

        // ----- construction -----

        private void BuildCanvas()
        {
            var go = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _root = (RectTransform)go.transform;

            _tagsRoot = NewRect("Town Tags", _root);
            Stretch(_tagsRoot);
        }

        private void BuildTopBar()
        {
            var bar = Panel("Top Bar", _root, PanelColor);
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(0f, 64f);
            bar.anchoredPosition = Vector2.zero;

            var row = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(24, 24, 8, 8);
            row.spacing = 36f;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childForceExpandWidth = false;
            row.childControlWidth = true;
            row.childControlHeight = true;

            var title = MakeText(bar, "IRON CARAVAN", 30, TextAnchor.MiddleLeft, ButtonActive);
            title.fontStyle = FontStyle.Bold;
            Fixed(title, 270f);
            _money = MakeText(bar, "", 30, TextAnchor.MiddleLeft, Gold);
            _money.fontStyle = FontStyle.Bold;
            Fixed(_money, 220f);
            _goal = MakeText(bar, "", 24, TextAnchor.MiddleLeft, Muted);
            Fixed(_goal, 160f);
            _towns = MakeText(bar, "", 26, TextAnchor.MiddleLeft, TextColor);
            Fixed(_towns, 160f);
            _speed = MakeText(bar, "", 26, TextAnchor.MiddleLeft, TextColor);
            Fixed(_speed, 200f);
            _clock = MakeText(bar, "", 26, TextAnchor.MiddleLeft, Muted);
            Fixed(_clock, 100f);

            var spacer = NewRect("Spacer", bar);
            spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var mute = MakeButton(bar, "Ses (M)", () => _game.Sfx.SetMuted(!_game.Sfx.Muted), out _);
            mute.gameObject.AddComponent<LayoutElement>().preferredWidth = 130f;
        }

        private void BuildTownList()
        {
            var panel = Panel("Towns", _root, PanelColor);
            panel.anchorMin = panel.anchorMax = new Vector2(0f, 1f);
            panel.pivot = new Vector2(0f, 1f);
            panel.anchoredPosition = new Vector2(16f, -80f);
            panel.sizeDelta = new Vector2(380f, 400f);

            var head = MakeText(panel, "Şehirler", 24, TextAnchor.UpperLeft, ButtonActive);
            head.fontStyle = FontStyle.Bold;
            Place(head.rectTransform, new Vector2(16f, -12f), new Vector2(340f, 32f));

            _townList = MakeText(panel, "", 21, TextAnchor.UpperLeft, TextColor);
            _townList.supportRichText = true;
            _townList.lineSpacing = 1.05f;
            Place(_townList.rectTransform, new Vector2(16f, -48f), new Vector2(350f, 340f));
        }

        private void BuildToolbar()
        {
            var bar = Panel("Toolbar", _root, PanelColor);
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.anchoredPosition = new Vector2(0f, 14f);
            bar.sizeDelta = new Vector2(1120f, 96f);

            var row = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(12, 12, 12, 34);
            row.spacing = 10f;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;

            ToolButton(bar, BuildTool.Straight, $"1  Düz ray\n<size=17>{TrackEditor.StraightPrice} altın</size>");
            ToolButton(bar, BuildTool.Curve, $"2  Viraj\n<size=17>{TrackEditor.CurvePrice} altın</size>");
            ToolButton(bar, BuildTool.Switch, $"3  Makas\n<size=17>{TrackEditor.SwitchPrice} altın</size>");
            ToolButton(bar, BuildTool.Bulldoze, "4  Sök\n<size=17>yarı iade</size>");
            MakeButton(bar, "R  Döndür", () => _game.Builder.Rotate(1), out _);
            MakeButton(bar, "Geri al\n<size=17>Ctrl+Z</size>", () => _game.Builder.Undo(), out _);
            MakeButton(bar, "İleri al\n<size=17>Ctrl+Y</size>", () => _game.Builder.Redo(), out _);

            _toolHint = MakeText(bar, "", 19, TextAnchor.MiddleCenter, Muted);
            var hintRect = _toolHint.rectTransform;
            _toolHint.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            hintRect.anchorMin = new Vector2(0f, 0f);
            hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.sizeDelta = new Vector2(0f, 28f);
            hintRect.anchoredPosition = new Vector2(0f, 4f);

            var help = MakeText(_root, "W/S sür · Sol tık döşe · Sağ tık makas/iptal · Orta tık ya da oklar kaydır · Tekerlek yakınlaş · F treni takip · H düdük",
                19, TextAnchor.MiddleCenter, Muted);
            var o = help.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.7f);
            var hr = help.rectTransform;
            hr.anchorMin = hr.anchorMax = new Vector2(0.5f, 0f);
            hr.pivot = new Vector2(0.5f, 0f);
            hr.sizeDelta = new Vector2(1400f, 30f);
            hr.anchoredPosition = new Vector2(0f, 116f);
        }

        private void ToolButton(RectTransform parent, BuildTool tool, string label)
        {
            var b = MakeButton(parent, label, () => _game.Builder.SelectTool(tool), out _);
            _toolButtons[tool] = b.GetComponent<Image>();
        }

        private void BuildStation()
        {
            _station = Panel("Station", _root, PanelColor);
            _station.anchorMin = _station.anchorMax = new Vector2(1f, 1f);
            _station.pivot = new Vector2(1f, 1f);
            _station.anchoredPosition = new Vector2(-16f, -80f);
            _station.sizeDelta = new Vector2(500f, 560f);

            _stationTitle = MakeText(_station, "", 28, TextAnchor.UpperLeft, ButtonActive);
            _stationTitle.fontStyle = FontStyle.Bold;
            Place(_stationTitle.rectTransform, new Vector2(18f, -14f), new Vector2(460f, 36f));

            var hint = MakeText(_station, "Fiyat birim başına. Satış fiyatı sattıkça düşer.", 17, TextAnchor.UpperLeft, Muted);
            Place(hint.rectTransform, new Vector2(18f, -50f), new Vector2(460f, 24f));

            for (int g = 0; g < Goods.Count; g++)
            {
                int index = g;
                float y = -84f - g * 66f;
                var rowBg = Panel($"Good {g}", _station, PanelLight);
                Place(rowBg, new Vector2(12f, y), new Vector2(476f, 58f));

                var swatch = Panel("Swatch", rowBg, Palette.GoodColor((Good)g));
                Place(swatch, new Vector2(8f, -14f), new Vector2(30f, 30f));

                _goodLines[g] = MakeText(rowBg, "", 21, TextAnchor.MiddleLeft, TextColor);
                Place(_goodLines[g].rectTransform, new Vector2(48f, -2f), new Vector2(190f, 54f));

                _buyButtons[g] = MakeButton(rowBg, "", () => Buy(index), out _buyLabels[g]);
                Place((RectTransform)_buyButtons[g].transform, new Vector2(246f, -8f), new Vector2(108f, 42f));
                _sellButtons[g] = MakeButton(rowBg, "", () => Sell(index), out _sellLabels[g]);
                Place((RectTransform)_sellButtons[g].transform, new Vector2(360f, -8f), new Vector2(108f, 42f));
            }

            _stationInfo = MakeText(_station, "", 19, TextAnchor.UpperLeft, TextColor);
            Place(_stationInfo.rectTransform, new Vector2(18f, -354f), new Vector2(470f, 28f));

            var cargo = MakeButton(_station, $"+ Yük vagonu\n<size=17>{Wagon.Price(WagonKind.Cargo)} altın</size>", () => BuyWagon(WagonKind.Cargo), out _);
            Place((RectTransform)cargo.transform, new Vector2(18f, -390f), new Vector2(225f, 58f));
            var coach = MakeButton(_station, $"+ Yolcu vagonu\n<size=17>{Wagon.Price(WagonKind.Passenger)} altın</size>", () => BuyWagon(WagonKind.Passenger), out _);
            Place((RectTransform)coach.transform, new Vector2(257f, -390f), new Vector2(225f, 58f));

            _consist = MakeText(_station, "", 18, TextAnchor.UpperLeft, Muted);
            Place(_consist.rectTransform, new Vector2(18f, -460f), new Vector2(466f, 90f));

            _station.gameObject.SetActive(false);
        }

        private void Buy(int good)
        {
            int units = _game.Session.BuyGood((Good)good);
            if (units > 0)
            {
                _game.Sfx.Click();
                Toast($"{units} {Goods.Name((Good)good)} yüklendi.");
            }
            else _game.Sfx.Error();
            RefreshStation();
        }

        private void Sell(int good)
        {
            int revenue = _game.Session.SellGood((Good)good);
            if (revenue <= 0) _game.Sfx.Error();
            RefreshStation();
        }

        private void BuyWagon(WagonKind kind)
        {
            if (_game.Session.BuyWagon(kind))
            {
                _game.Sfx.Build();
                Toast(kind == WagonKind.Cargo ? "Yük vagonu bağlandı." : "Yolcu vagonu bağlandı.");
            }
            else _game.Sfx.Error();
            RefreshStation();
        }

        private void BuildToasts()
        {
            _toastBox = NewRect("Toasts", _root);
            _toastBox.anchorMin = _toastBox.anchorMax = new Vector2(0.5f, 1f);
            _toastBox.pivot = new Vector2(0.5f, 1f);
            _toastBox.anchoredPosition = new Vector2(0f, -90f);
            _toastBox.sizeDelta = new Vector2(1000f, 170f);
            var col = _toastBox.gameObject.AddComponent<VerticalLayoutGroup>();
            col.childAlignment = TextAnchor.UpperCenter;
            col.spacing = 4f;
            col.childControlHeight = true;
            col.childControlWidth = true;
            col.childForceExpandHeight = false;
        }

        private void BuildTitle()
        {
            _title = Overlay("Title", out var box);
            var head = MakeText(box, "IRON CARAVAN", 84, TextAnchor.MiddleCenter, ButtonActive);
            head.fontStyle = FontStyle.Bold;
            Place(head.rectTransform, new Vector2(0f, -40f), new Vector2(900f, 100f), true);

            var sub = MakeText(box, "1871 · Bozkır demiryolu", 30, TextAnchor.MiddleCenter, Muted);
            Place(sub.rectTransform, new Vector2(0f, -140f), new Vector2(900f, 40f), true);

            var s = _game.Session;
            var body = MakeText(box,
                $"Kervanköy'de, iki vagonlu küçük bir buharlı trenle başlıyorsun.\n" +
                $"Şehirlerin ürettiğini ucuza al, isteyen şehre pahalıya sat. Yolcular sırayla biner, varınca bilet öder.\n" +
                $"Kazancınla ray döşe ve <b>{s.Cities.Length} şehri</b> birbirine bağla.\n\n" +
                $"<color=#F2D27A>Kazanmak:</color> tüm şehirler bağlı ve kasada {s.Level.TargetMoney} altın.\n" +
                $"<color=#FF7359>Kaybetmek:</color> paran biter ve satacak yükün kalmaz.\n\n" +
                "<size=22><color=#C8B8A0>W/S sür · 1-4 araç · R döndür · Sol tık döşe · Sağ tık makas · Ctrl+Z/Y · Orta tık/oklar kaydır · Tekerlek yakınlaş</color></size>",
                26, TextAnchor.UpperCenter, TextColor);
            body.supportRichText = true;
            Place(body.rectTransform, new Vector2(0f, -200f), new Vector2(980f, 320f), true);

            var start = MakeButton(box, "Başla", () =>
            {
                _title.SetActive(false);
                _game.Begin();
            }, out var label);
            label.fontSize = 34;
            Place((RectTransform)start.transform, new Vector2(0f, -540f), new Vector2(280f, 72f), true);
            _title.SetActive(false);
        }

        private void BuildEnd()
        {
            _end = Overlay("End", out var box);
            _endTitle = MakeText(box, "", 72, TextAnchor.MiddleCenter, Gold);
            _endTitle.fontStyle = FontStyle.Bold;
            Place(_endTitle.rectTransform, new Vector2(0f, -90f), new Vector2(900f, 100f), true);
            _endBody = MakeText(box, "", 28, TextAnchor.UpperCenter, TextColor);
            Place(_endBody.rectTransform, new Vector2(0f, -210f), new Vector2(980f, 220f), true);
            var again = MakeButton(box, "Yeniden", () => _game.Restart(), out var label);
            label.fontSize = 32;
            Place((RectTransform)again.transform, new Vector2(0f, -470f), new Vector2(280f, 72f), true);
            _end.SetActive(false);
        }

        private GameObject Overlay(string name, out RectTransform box)
        {
            var dim = Panel(name, _root, new Color(0.05f, 0.03f, 0.02f, 0.82f));
            Stretch(dim);
            box = Panel("Box", dim, PanelColor);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(1100f, 660f);
            box.anchoredPosition = Vector2.zero;
            return dim.gameObject;
        }

        // ----- helpers -----

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static RectTransform Panel(string name, Transform parent, Color color)
        {
            var rt = NewRect(name, parent);
            rt.gameObject.AddComponent<Image>().color = color;
            return rt;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>Top-left placement inside the parent, or top-centre when <paramref name="centered"/>.</summary>
        private static void Place(RectTransform rt, Vector2 offset, Vector2 size, bool centered = false)
        {
            float x = centered ? 0.5f : 0f;
            rt.anchorMin = rt.anchorMax = new Vector2(x, 1f);
            rt.pivot = new Vector2(x, 1f);
            rt.sizeDelta = size;
            rt.anchoredPosition = offset;
        }

        private static void Fixed(Text text, float width)
        {
            if (text == null || width <= 0f) return;
            text.gameObject.AddComponent<LayoutElement>().preferredWidth = width;
        }

        private Text MakeText(Transform parent, string value, int size, TextAnchor align, Color color)
        {
            var rt = NewRect("Text", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = _font;
            t.text = value;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private Button MakeButton(Transform parent, string label, UnityAction onClick, out Text text)
        {
            var rt = Panel("Button", parent, ButtonColor);
            var button = rt.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(1.15f, 1.1f, 1f);
            colors.pressedColor = new Color(0.8f, 0.75f, 0.7f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            button.colors = colors;
            button.onClick.AddListener(onClick);

            text = MakeText(rt, label, 22, TextAnchor.MiddleCenter, TextColor);
            text.lineSpacing = 0.9f;
            Stretch(text.rectTransform);
            return button;
        }
    }
}
