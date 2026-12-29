using System.Collections.Generic;
using Game.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.Runtime
{
    /// <summary>Everything on screen while driving: goals, orders, tools, speed, town plates, hints and messages.</summary>
    public sealed class Hud
    {
        private sealed class OrderCard
        {
            public RectTransform Root, Time;
            public Image Icon, TimeImage;
            public Text Info, Reward;
            public Contract Shown;
            public Watched Count;
        }

        private sealed class Plate
        {
            public RectTransform Root;
            public Image Back, Edge;
            public Text Crowd;
            public GameObject CrowdIcon;
            public Watched Waiting;
        }

        private readonly IronCaravanGame _game;
        private readonly RectTransform _root, _plateRoot;
        private readonly Text _money, _goal, _towns, _clock, _speedUp, _speed, _target, _hint, _cost;
        private readonly RectTransform _goalFill, _speedFill, _hintBox, _costBox, _toastBox;
        private readonly Image[] _stars = new Image[3];
        private readonly OrderCard[] _orders = new OrderCard[GameSession.MaxContracts];
        private readonly RectTransform _orderBox;
        private readonly Plate[] _plates;
        private readonly List<(RectTransform rect, CanvasGroup group, float until)> _toasts = new List<(RectTransform, CanvasGroup, float)>();
        private readonly List<(RectTransform rect, CanvasGroup group, float born)> _pops = new List<(RectTransform, CanvasGroup, float)>();
        private readonly Button _railTool, _bulldozeTool;
        private Watched _wMoney, _wTowns, _wClock, _wSpeed, _wStars, _wTarget, _wCost, _wAdvice, _wRate;
        private float _shownMoney;
        private float _slow;

        public StationPanel Station { get; }
        public RectTransform RailButton => (RectTransform)_railTool.transform;
        public RectTransform GoalBox { get; }
        public string HintOverride { get; set; }

        public Hud(IronCaravanGame game, RectTransform parent)
        {
            _game = game;
            var s = game.Session;
            _root = Ui.Rect("HUD", parent);
            Ui.Stretch(_root);
            _root.SetAsFirstSibling();
            _plateRoot = Ui.Rect("Town Plates", _root);
            Ui.Stretch(_plateRoot);

            // Top row.
            var purse = Ui.Put(Ui.Card("Purse", _root), Ui.TopLeft, 18f, -16f, 200f, 64f);
            Ui.Put(Ui.Icon(purse, "coin"), Ui.Left, 12f, 0f, 42f, 42f);
            _money = Ui.Put(Ui.Label(purse, "", 32, TextAnchor.MiddleLeft, Ui.Gold, true), Ui.Left, 64f, 0f, 130f, 50f);

            GoalBox = Ui.Put(Ui.Card("Goals", _root), Ui.Top, 0f, -16f, s.Level.Endless ? 420f : 760f, 64f);
            Ui.Put(Ui.Icon(GoalBox, "town", Ui.Text), Ui.Left, 18f, 0f, 32f, 32f);
            _towns = Ui.Put(Ui.Label(GoalBox, "", 25, TextAnchor.MiddleLeft, null, true), Ui.Left, 58f, 0f, 120f, 40f);
            if (!s.Level.Endless)
            {
                Ui.Put(Ui.Icon(GoalBox, "coin"), Ui.Left, 180f, 0f, 32f, 32f);
                _goalFill = Ui.Bar(GoalBox, Ui.Gold, out var back);
                Ui.Put(back, Ui.Left, 222f, -14f, 250f, 12f);
                _goal = Ui.Put(Ui.Label(GoalBox, "", 21, TextAnchor.MiddleLeft), Ui.Left, 222f, 10f, 260f, 28f);
                for (int i = 0; i < 3; i++) _stars[i] = Ui.Put(Ui.Icon(GoalBox, "star", Ui.Gold), Ui.Right, -116f - (2 - i) * 34f, 0f, 30f, 30f);
            }
            else Ui.Put(Ui.Label(GoalBox, "Serbest Mod", 22, TextAnchor.MiddleCenter, Ui.Muted), Ui.Center, 20f, 0f, 160f, 40f);
            _clock = Ui.Put(Ui.Label(GoalBox, "", 25, TextAnchor.MiddleRight, null, true), Ui.Right, -20f, 0f, 90f, 40f);

            var pause = Ui.Put(Ui.MakeButton(_root, "", 20, () => _game.Pause(), out _, Ui.Quiet), Ui.TopRight, -18f, -16f, 64f, 64f);
            Ui.Put(Ui.Icon(pause.transform, "pause"), Ui.Center, 0f, 0f, 36f, 36f);
            var fast = Ui.Put(Ui.MakeButton(_root, "", 24, () => _game.CycleSpeed(), out _speedUp, Ui.Quiet), Ui.TopRight, -90f, -16f, 100f, 64f);
            Ui.Put(Ui.Icon(fast.transform, "speed"), Ui.Left, 14f, 0f, 32f, 32f);
            _speedUp.rectTransform.offsetMin = new Vector2(44f, 0f);

            // Orders.
            _orderBox = Ui.Put(Ui.Rect("Orders", _root), Ui.TopLeft, 18f, -96f, 330f, 340f);
            for (int i = 0; i < _orders.Length; i++) _orders[i] = BuildOrder(i);

            // Tools.
            var tools = Ui.Put(Ui.Card("Tools", _root), Ui.Bottom, 0f, 16f, 548f, 84f);
            _railTool = Tool(tools, 10f, 176f, "rail", "Ray Döşe", "1", () => _game.Builder.SelectTool(BuildTool.Rail));
            _bulldozeTool = Tool(tools, 192f, 130f, "bulldoze", "Sök", "2", () => _game.Builder.SelectTool(BuildTool.Bulldoze));
            Tool(tools, 328f, 102f, "undo", "", "^Z", () => _game.Builder.Undo());
            Tool(tools, 436f, 102f, "redo", "", "^Y", () => _game.Builder.Redo());

            _hintBox = Ui.Put(Ui.Card("Hint", _root), Ui.Bottom, 0f, 110f, 760f, 48f);
            _hint = Ui.Label(_hintBox, "", 23, TextAnchor.MiddleCenter);
            Ui.Stretch(_hint.rectTransform, 14f);

            // Driving.
            var cab = Ui.Put(Ui.Card("Cab", _root), Ui.BottomLeft, 18f, 16f, 330f, 116f);
            _speed = Ui.Put(Ui.Label(cab, "", 30, TextAnchor.MiddleLeft, null, true), Ui.TopLeft, 18f, -10f, 150f, 36f);
            _speedFill = Ui.Bar(cab, Ui.Active, out var speedBack);
            Ui.Put(speedBack, Ui.TopLeft, 18f, -48f, 146f, 10f);
            _target = Ui.Put(Ui.Label(cab, "", 20, TextAnchor.MiddleLeft, Ui.Muted), Ui.BottomLeft, 18f, 10f, 296f, 40f);
            Small(cab, -94f, "turn", "T", () => _game.TurnTrain());
            Small(cab, -16f, "eye", "F", () => _game.FollowTrain());

            _toastBox = Ui.Put(Ui.Rect("Toasts", _root), Ui.Top, 0f, -94f, 760f, 200f);
            _costBox = Ui.Box("Cost", _root, Ui.Panel, 10);
            _costBox.anchorMin = _costBox.anchorMax = Vector2.zero;
            _costBox.pivot = new Vector2(0f, 0f);
            _costBox.sizeDelta = new Vector2(150f, 42f);
            _costBox.GetComponent<Image>().raycastTarget = false;
            _cost = Ui.Label(_costBox, "", 23, TextAnchor.MiddleCenter, null, true);
            Ui.Stretch(_cost.rectTransform);

            _plates = new Plate[s.Cities.Length];
            for (int i = 0; i < _plates.Length; i++) _plates[i] = BuildPlate(s.Cities[i]);
            Station = new StationPanel(game, _root);
            _shownMoney = s.Wallet.Money;
        }

        public void Destroy() => Object.Destroy(_root.gameObject);

        public void SetVisible(bool visible) => _root.gameObject.SetActive(visible);

        private static Button Tool(RectTransform parent, float x, float width, string icon, string label, string key, UnityEngine.Events.UnityAction action)
        {
            var b = Ui.Put(Ui.MakeButton(parent, label, 23, action, out var text, Ui.Quiet), Ui.Left, x, 0f, width, 64f);
            Ui.Put(Ui.Icon(b.transform, icon), Ui.Left, 10f, 0f, 40f, 40f);
            text.alignment = TextAnchor.MiddleLeft;
            text.rectTransform.offsetMin = new Vector2(58f, 0f);
            Ui.Put(Ui.Label(b.transform, key, 17, TextAnchor.UpperRight, Ui.Muted, true), Ui.TopRight, -8f, -4f, 40f, 20f);
            return b;
        }

        private static void Small(RectTransform parent, float x, string icon, string key, UnityEngine.Events.UnityAction action)
        {
            var b = Ui.Put(Ui.MakeButton(parent, "", 18, action, out _, Ui.Quiet), Ui.TopRight, x, -10f, 70f, 54f);
            Ui.Put(Ui.Icon(b.transform, icon), Ui.Left, 8f, 0f, 34f, 34f);
            Ui.Put(Ui.Label(b.transform, key, 17, TextAnchor.UpperRight, Ui.Muted, true), Ui.TopRight, -6f, -3f, 24f, 20f);
        }

        private OrderCard BuildOrder(int i)
        {
            var o = new OrderCard { Root = Ui.Put(Ui.Card("Order", _orderBox), Ui.TopLeft, 0f, -i * 98f, 320f, 90f) };
            o.Icon = Ui.Put(Ui.Icon(o.Root, "Grain"), Ui.Left, 12f, 4f, 50f, 50f);
            o.Info = Ui.Put(Ui.Label(o.Root, "", 22), Ui.TopLeft, 74f, -8f, 160f, 58f);
            o.Info.lineSpacing = 0.88f;
            o.Reward = Ui.Put(Ui.Label(o.Root, "", 26, TextAnchor.MiddleRight, Ui.Gold, true), Ui.TopRight, -16f, -14f, 100f, 40f);
            o.Time = Ui.Bar(o.Root, Ui.Good, out var back);
            o.TimeImage = o.Time.GetComponent<Image>();
            Ui.Put(back, Ui.BottomLeft, 74f, 10f, 230f, 8f);
            o.Root.gameObject.SetActive(false);
            return o;
        }

        private Plate BuildPlate(City city)
        {
            int icons = 0;
            for (int g = 0; g < Goods.Count; g++) if (city.DemandFor((Good)g) != Demand.Neutral) icons++;
            float width = Mathf.Max(150f, 24f + icons * 38f);

            var button = Ui.MakeButton(_plateRoot, city.Name, 22, () => _game.ChooseTown(city.Index), out var name, Ui.Panel);
            var root = (RectTransform)button.transform;
            root.anchorMin = root.anchorMax = Vector2.zero;
            root.pivot = new Vector2(0.5f, 0f);
            root.sizeDelta = new Vector2(width, 78f);
            name.rectTransform.offsetMin = new Vector2(8f, 42f);
            var plate = new Plate { Root = root, Back = button.GetComponent<Image>(), Edge = Ui.Frame(root, Ui.Edge, 12, 2.5f) };

            float x = -(icons - 1) * 19f;
            for (int pass = 0; pass < 2; pass++)
                for (int g = 0; g < Goods.Count; g++)
                {
                    if (city.DemandFor((Good)g) != (pass == 0 ? Demand.Produces : Demand.Wants)) continue;
                    var disc = Ui.Put(Ui.Icon(root, "disc", pass == 0 ? Ui.Good : Palette.Hex(0xD98A2B)), Ui.Bottom, x, 6f, 35f, 35f);
                    Ui.Put(Ui.Icon(disc.transform, ((Good)g).ToString()), Ui.Center, 0f, 0f, 26f, 26f);
                    x += 38f;
                }

            var crowd = Ui.Put(Ui.Box("Crowd", root, Ui.Button, 12), new Vector2(1f, 1f), 16f, 16f, 60f, 32f);
            Ui.Put(Ui.Icon(crowd, "person"), Ui.Left, 7f, 0f, 20f, 20f);
            plate.Crowd = Ui.Put(Ui.Label(crowd, "", 20, TextAnchor.MiddleLeft, null, true), Ui.Left, 32f, 0f, 26f, 28f);
            plate.CrowdIcon = crowd.gameObject;
            return plate;
        }

        // ----- messages -----

        public void Toast(string message, Color? color = null)
        {
            var box = Ui.Card("Toast", _toastBox);
            var text = Ui.Label(box, message, 24, TextAnchor.MiddleCenter, color);
            Ui.Stretch(text.rectTransform, 16f);
            float width = Mathf.Min(760f, text.preferredWidth + 48f);
            Ui.Put(box, Ui.Top, 0f, 0f, width, 46f);
            var group = box.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            _toasts.Insert(0, (box, group, Time.unscaledTime + 3.6f));
            while (_toasts.Count > 3)
            {
                Object.Destroy(_toasts[3].rect.gameObject);
                _toasts.RemoveAt(3);
            }
        }

        public void Income(int amount, string what)
        {
            var text = Ui.Label(_root, $"+{amount}  <size=24><color=#FFF1D8>{what}</color></size>", 42, TextAnchor.MiddleCenter, Ui.Gold, false, true);
            Ui.Shade(text, 3f);
            Ui.Put(text, Ui.Center, 0f, 60f, 600f, 60f);
            _pops.Add((text.rectTransform, text.gameObject.AddComponent<CanvasGroup>(), Time.unscaledTime + _pops.Count * 0.7f));
        }

        // ----- update -----

        public void Update()
        {
            var s = _game.Session;
            float dt = Time.unscaledDeltaTime;

            _shownMoney = Mathf.Lerp(_shownMoney, s.Wallet.Money, 1f - Mathf.Exp(-10f * dt));
            int money = Mathf.Abs(_shownMoney - s.Wallet.Money) < 1f ? s.Wallet.Money : Mathf.RoundToInt(_shownMoney);
            if (_wMoney.Changed(money))
            {
                _money.text = money.ToString();
                _money.color = money < 30 ? Ui.Bad : Ui.Gold;
                if (_goal != null)
                {
                    _goal.text = $"{Mathf.Max(0, money)} / {s.Level.TargetMoney}";
                    Ui.Fill(_goalFill, (float)money / s.Level.TargetMoney);
                }
            }
            if (_wTowns.Changed(s.ConnectedCount)) _towns.text = $"{s.ConnectedCount} / {s.Cities.Length}";
            if (_wClock.Changed((int)s.Elapsed)) _clock.text = Ui.Time(s.Elapsed);
            if (!s.Level.Endless && _wStars.Changed(s.Level.StarsFor(s.Elapsed)))
                for (int i = 0; i < 3; i++) _stars[i].color = i < s.Level.StarsFor(s.Elapsed) ? Ui.Gold : new Color(1f, 1f, 1f, 0.16f);
            if (_wRate.Changed(_game.SpeedFactor)) _speedUp.text = $"{_game.SpeedFactor}x";

            float speed = Mathf.Abs(s.Train.Speed);
            if (_wSpeed.Changed(Mathf.RoundToInt(speed * 7f))) _speed.text = $"{Mathf.RoundToInt(speed * 7f)} <size=20>km/sa</size>";
            Ui.Fill(_speedFill, speed / s.Train.MaxSpeed);

            int target = s.Route == null ? -1 : s.Route.City * 10000 + Mathf.Max(0, Mathf.RoundToInt(s.RouteRemaining)) * 2 + (s.Route.Direction > 0 ? 1 : 0);
            if (_wTarget.Changed(target))
                _target.text = s.Route == null
                    ? "Durak seçilmedi"
                    : $"<color=#FFCF5C>{s.Cities[s.Route.City].Name}</color>  {Mathf.Max(0, Mathf.RoundToInt(s.RouteRemaining)) * 10} m  ·  <color=#FFF1D8>{(s.Route.Direction > 0 ? "W" : "S")}</color> basılı tut";

            _railTool.GetComponent<Image>().color = _game.Builder.Tool == BuildTool.Rail ? Ui.Active : Ui.Quiet;
            _bulldozeTool.GetComponent<Image>().color = _game.Builder.Tool == BuildTool.Bulldoze ? Ui.Active : Ui.Quiet;

            UpdateHint(s);
            UpdateCost(s);
            UpdatePlates(s);
            UpdateMessages();
            UpdateOrders(s);

            _slow -= dt;
            if (_slow <= 0f)
            {
                _slow = 0.2f;
                Station.Refresh();
            }
        }

        private void UpdateHint(GameSession s)
        {
            if (HintOverride != null)
            {
                if (_hintBox.gameObject.activeSelf) _hintBox.gameObject.SetActive(false);
                _wAdvice = default;
                return;
            }

            var tool = _game.Builder.Tool;
            var a = tool == BuildTool.None ? s.Advise() : default;
            int key = (int)tool * 1000 + (int)a.Kind * 100 + (int)a.Good * 10 + a.City + 1;
            if (!_wAdvice.Changed(key)) return;

            string text = "";
            if (tool == BuildTool.Rail) text = "Bir raydan ya da sarı oktan başla, sol tuşla sürükle, bırak.  Sağ tık: vazgeç";
            else if (tool == BuildTool.Bulldoze) text = "Sökmek istediğin rayların üstünde sol tuşla sürükle.  Yarı parası geri gelir.";
            else
                switch (a.Kind)
                {
                    case AdviceKind.Sell: text = $"{Goods.Name(a.Good)} burada iyi para ediyor: <color=#FFCF5C>Sat</color>."; break;
                    case AdviceKind.Load: text = $"{Goods.Name(a.Good)} al, {(a.City >= 0 ? s.Cities[a.City].Name : "başka şehirde")} iyi fiyat veriyor."; break;
                    case AdviceKind.PickTown: text = "Sıradaki durağı seç: haritada bir şehrin tabelasına tıkla."; break;
                    case AdviceKind.Drive: text = "Yola çık: <color=#FFCF5C>W</color> tuşunu basılı tut. Tren durakta kendi yavaşlar."; break;
                    case AdviceKind.Reverse: text = "Hedef arkanda: <color=#FFCF5C>S</color> tuşunu basılı tut."; break;
                    case AdviceKind.Connect: text = $"{(a.City >= 0 ? s.Cities[a.City].Name : "Yeni şehir")} hâlâ bağlı değil. <color=#FFCF5C>Ray Döşe</color> ile hattı uzat."; break;
                }
            if (_hintBox.gameObject.activeSelf != text.Length > 0) _hintBox.gameObject.SetActive(text.Length > 0);
            _hint.text = text;
        }

        private void UpdateCost(GameSession s)
        {
            var b = _game.Builder;
            bool show = b.HasHover && (b.Tool == BuildTool.Rail && b.Plan.ChangeCount > 0 || b.Tool == BuildTool.Bulldoze && s.Grid.IsBuildable(b.Hover) && !s.Grid[b.Hover].IsEmpty);
            if (_costBox.gameObject.activeSelf != show) _costBox.gameObject.SetActive(show);
            if (!show || Mouse.current == null) return;

            _costBox.position = Mouse.current.position.ReadValue() + new Vector2(26f, 22f);
            int cost = b.Tool == BuildTool.Rail ? b.Plan.Cost : -s.Editor.RefundAt(b.Hover, s.Grid[b.Hover].Kind);
            int state = b.Tool == BuildTool.Rail ? (int)b.Plan.Result : 0;
            if (!_wCost.Changed(cost * 16 + state)) return;
            _cost.text = state == (int)EditResult.NotBuildable ? "Engel var" : state == (int)EditResult.UnderTrain ? "Tren burada" : cost >= 0 ? $"-{cost} altın" : $"+{-cost} altın";
            _cost.color = state == (int)EditResult.Ok ? (cost > 0 ? Ui.Gold : Ui.Profit) : Ui.Bad;
        }

        private void UpdatePlates(GameSession s)
        {
            var cam = _game.ViewCamera;
            var anchors = _game.World.CityAnchors;
            float scale = Mathf.Clamp(20f / cam.orthographicSize, 0.72f, 1.08f);
            for (int i = 0; i < _plates.Length; i++)
            {
                var p = _plates[i];
                p.Root.position = (Vector2)cam.WorldToScreenPoint(anchors[i].position);
                p.Root.localScale = Vector3.one * scale;
                bool target = s.Route != null && s.Route.City == i;
                p.Edge.color = target ? Ui.Gold : s.IsConnected(i) ? Ui.Profit : new Color(1f, 1f, 1f, 0.2f);
                p.Back.color = s.IsConnected(i) ? Ui.Panel : new Color(0.25f, 0.23f, 0.21f, 0.9f);
                int waiting = s.IsConnected(i) ? s.Cities[i].WaitingCount : 0;
                if (!p.Waiting.Changed(waiting)) continue;
                p.CrowdIcon.SetActive(waiting > 0);
                p.Crowd.text = waiting.ToString();
            }
        }

        private void UpdateMessages()
        {
            float now = Time.unscaledTime;
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                var (rect, group, until) = _toasts[i];
                if (now > until)
                {
                    Object.Destroy(rect.gameObject);
                    _toasts.RemoveAt(i);
                    continue;
                }
                group.alpha = Mathf.Clamp01((until - now) / 0.4f);
                rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, new Vector2(0f, -i * 52f), 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            }
            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                var (rect, group, born) = _pops[i];
                float age = now - born;
                if (age > 1.9f)
                {
                    Object.Destroy(rect.gameObject);
                    _pops.RemoveAt(i);
                    continue;
                }
                group.alpha = age < 0f ? 0f : Mathf.Clamp01((1.9f - age) / 0.5f);
                rect.anchoredPosition = new Vector2(-120f, 60f + Mathf.Max(0f, age) * 70f);
                rect.localScale = Vector3.one * (1f + 0.35f * Mathf.Exp(-Mathf.Max(0f, age) * 9f));
            }
        }

        private void UpdateOrders(GameSession s)
        {
            for (int i = 0; i < _orders.Length; i++)
            {
                var o = _orders[i];
                bool on = i < s.Contracts.Count;
                if (o.Root.gameObject.activeSelf != on) o.Root.gameObject.SetActive(on);
                if (!on) continue;

                var c = s.Contracts[i];
                bool fresh = o.Shown != c;
                o.Shown = c;
                if (o.Count.Changed(c.Delivered) || fresh)
                {
                    o.Icon.sprite = Icons.Of(c.Good);
                    o.Info.text = $"<color=#FFCF5C>{s.Cities[c.City].Name}</color>\n{Goods.Name(c.Good)} {c.Delivered}/{c.Units}";
                    o.Reward.text = $"+{c.Reward}";
                }
                float left = c.TimeLeft / c.Duration;
                Ui.Fill(o.Time, left);
                o.TimeImage.color = left > 0.4f ? Ui.Good : left > 0.2f ? Ui.Active : Ui.Bad;
            }
        }
    }
}
