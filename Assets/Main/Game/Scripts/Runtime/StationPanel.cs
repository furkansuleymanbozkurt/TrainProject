using System.Collections.Generic;
using Game.Collections;
using Game.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Runtime
{
    /// <summary>What the player can do while standing at a platform: trade, workshop, next destination.</summary>
    public sealed class StationPanel
    {
        private sealed class GoodRow
        {
            public RectTransform Root;
            public Image Icon;
            public Text Name, Best;
            public Button Buy, Sell;
            public Text BuyText, SellText;
            public Image SellImage;
            public Good Good;
        }

        private sealed class UpgradeRow
        {
            public Text Info, Price;
            public Button Button;
            public Image[] Dots;
        }

        private readonly RailTownGame _game;
        private readonly RectTransform _root, _lower, _market, _workshop, _consist, _towns;
        private readonly Text _title, _rank, _people, _where;
        private readonly RectTransform _growth;
        private readonly Button _marketTab, _workshopTab;
        private readonly GoodRow[] _rows = new GoodRow[Goods.Count];
        private readonly UpgradeRow[] _upgrades = new UpgradeRow[Upgrades.Count];
        private readonly List<(Button button, Image icon, Text text)> _wagons = new List<(Button, Image, Text)>();
        private readonly Button[] _townButtons;
        private readonly Button _cargo, _coach;
        private LinkedNode<Wagon> _sellAsked;
        private float _sellAskedAt;
        private bool _showWorkshop;
        private int _marketRows;

        public bool Visible => _root.gameObject.activeSelf;
        public bool WorkshopOpen => _showWorkshop;
        public RectTransform WorkshopTab => (RectTransform)_workshopTab.transform;

        // Builds the station window
        public StationPanel(RailTownGame game, RectTransform parent)
        {
            _game = game;
            _root = Ui.Put(Ui.Card("Station", parent), Ui.TopRight, -18f, -96f, 580f, 812f);

            _title = Ui.Put(Ui.Label(_root, "", 32, TextAnchor.MiddleLeft, Ui.Gold, false, true), Ui.TopLeft, 22f, -14f, 340f, 42f);
            _rank = Ui.Put(Ui.Label(_root, "", 20, TextAnchor.MiddleRight, Ui.Muted), Ui.TopRight, -22f, -12f, 200f, 26f);
            _growth = Ui.Bar(_root, Ui.Good, out var back);
            Ui.Put(back, Ui.TopRight, -22f, -42f, 170f, 10f);

            _marketTab = Ui.Put(Ui.MakeButton(_root, "Market", 23, () => Show(false), out _), Ui.TopLeft, 18f, -66f, 268f, 42f);
            _workshopTab = Ui.Put(Ui.MakeButton(_root, "Workshop", 23, () => Show(true), out _), Ui.TopLeft, 294f, -66f, 268f, 42f);

            _market = Ui.Put(Ui.Rect("Market", _root), Ui.TopLeft, 0f, -114f, 580f, 396f);
            _workshop = Ui.Put(Ui.Rect("Workshop", _root), Ui.TopLeft, 0f, -114f, 580f, 396f);
            for (int i = 0; i < _rows.Length; i++) _rows[i] = BuildRow(i);

            _cargo = Ui.Put(Ui.MakeButton(_workshop, $"Cargo wagon  <color=#FFCF5C>{Wagon.Price(WagonKind.Cargo)}</color>", 22, () => BuyWagon(WagonKind.Cargo), out var ct), Ui.TopLeft, 18f, -2f, 268f, 62f);
            _coach = Ui.Put(Ui.MakeButton(_workshop, $"Coach  <color=#FFCF5C>{Wagon.Price(WagonKind.Passenger)}</color>", 22, () => BuyWagon(WagonKind.Passenger), out var pt), Ui.TopLeft, 294f, -2f, 268f, 62f);
            WithIcon(_cargo, ct, "Cargo");
            WithIcon(_coach, pt, "Passenger");
            for (int i = 0; i < _upgrades.Length; i++) _upgrades[i] = BuildUpgrade(i);

            // Slides up under the goods list, so a small town gets a small panel.
            _lower = Ui.Put(Ui.Rect("Lower", _root), Ui.TopLeft, 0f, -506f, 580f, 306f);
            var person = Ui.Put(Ui.Icon(_lower, "person", Ui.Gold), Ui.TopLeft, 20f, -8f, 24f, 24f);
            person.raycastTarget = false;
            _people = Ui.Put(Ui.Label(_lower, "", 20), Ui.TopLeft, 52f, -6f, 510f, 28f);

            _consist = Ui.Put(Ui.Rect("Consist", _lower), Ui.TopLeft, 18f, -40f, 544f, 84f);
            for (int i = 0; i < Train.MaxWagons; i++) BuildWagonChip(i);

            _where = Ui.Label(_lower, "", 23, TextAnchor.MiddleLeft, Ui.Gold, true);
            Ui.Put(_where, Ui.TopLeft, 20f, -132f, 540f, 30f);
            _towns = Ui.Put(Ui.Rect("Towns", _lower), Ui.TopLeft, 18f, -168f, 544f, 124f);
            var cities = game.Session.Cities;
            _townButtons = new Button[cities.Length];
            for (int i = 0; i < cities.Length; i++)
            {
                int town = i;
                _townButtons[i] = Ui.MakeButton(_towns, cities[i].Name, 22, () => _game.ChooseTown(town), out _, Ui.Quiet);
            }
            Show(false);
            _root.gameObject.SetActive(false);
        }

        public void Destroy() => Object.Destroy(_root.gameObject);

        public RectTransform BuyButton(Good good) => ButtonOf(good, true);
        public RectTransform SellButton(Good good) => ButtonOf(good, false);
        public RectTransform TownButton(int city) => (RectTransform)_townButtons[city].transform;

        private RectTransform ButtonOf(Good good, bool buy)
        {
            foreach (var r in _rows)
                if (r.Root.gameObject.activeSelf && r.Good == good) return (RectTransform)(buy ? r.Buy : r.Sell).transform;
            return null;
        }

        private static void WithIcon(Button button, Text text, string icon)
        {
            Ui.Put(Ui.Icon(button.transform, icon), Ui.Left, 10f, 0f, 44f, 44f);
            Ui.Stretch(text.rectTransform, 8f);
            text.rectTransform.offsetMin = new Vector2(56f, 0f);
        }

        // Makes one row for a good
        private GoodRow BuildRow(int i)
        {
            var row = new GoodRow { Root = Ui.Put(Ui.Box("Good", _market, Ui.Row, 10), Ui.TopLeft, 18f, -2f - i * 65f, 544f, 60f) };
            row.Icon = Ui.Put(Ui.Icon(row.Root, "Grain"), Ui.Left, 8f, 0f, 46f, 46f);
            row.Name = Ui.Put(Ui.Label(row.Root, "", 22, TextAnchor.MiddleLeft, null, true), Ui.Left, 62f, 0f, 130f, 56f);
            row.Name.lineSpacing = 0.85f;
            row.Best = Ui.Put(Ui.Label(row.Root, "", 19, TextAnchor.MiddleLeft, Ui.Muted), Ui.Left, 190f, 0f, 156f, 56f);
            row.Best.lineSpacing = 0.85f;
            row.Buy = Ui.Put(Ui.MakeButton(row.Root, "", 21, () => Buy(row.Good), out row.BuyText, Ui.Button), Ui.Right, -98f, 0f, 92f, 48f);
            row.Sell = Ui.Put(Ui.MakeButton(row.Root, "", 21, () => Sell(row.Good), out row.SellText, Ui.Quiet), Ui.Right, -6f, 0f, 88f, 48f);
            row.SellImage = row.Sell.GetComponent<Image>();
            return row;
        }

        // Makes one row for an upgrade
        private UpgradeRow BuildUpgrade(int i)
        {
            var kind = (UpgradeKind)i;
            var row = Ui.Put(Ui.Box("Upgrade", _workshop, Ui.Row, 10), Ui.TopLeft, 18f, -74f - i * 80f, 544f, 74f);
            Ui.Put(Ui.Icon(row, kind.ToString()), Ui.Left, 10f, 0f, 50f, 50f);
            var u = new UpgradeRow { Info = Ui.Put(Ui.Label(row, $"{Upgrades.Name(kind)}\n<size=18><color=#CDB596>{Upgrades.Effect(kind)}</color></size>", 22), Ui.Left, 72f, 0f, 300f, 70f) };
            u.Dots = new Image[Upgrades.MaxLevel];
            for (int d = 0; d < u.Dots.Length; d++) u.Dots[d] = Ui.Put(Ui.Icon(row, "disc"), Ui.TopLeft, 190f + d * 20f, -14f, 14f, 14f);
            u.Button = Ui.Put(Ui.MakeButton(row, "", 22, () => BuyUpgrade(kind), out u.Price), Ui.Right, -10f, 0f, 130f, 52f);
            return u;
        }

        private void BuildWagonChip(int i)
        {
            var b = Ui.Put(Ui.MakeButton(_consist, "", 18, () => AskSell(i), out var text, Ui.Quiet), Ui.TopLeft, i * 91f, 0f, 86f, 82f);
            var icon = Ui.Put(Ui.Icon(b.transform, "Cargo"), Ui.Top, 0f, -4f, 48f, 44f);
            text.alignment = TextAnchor.LowerCenter;
            _wagons.Add((b, icon, text));
        }

        // Switches between Market and Workshop
        private void Show(bool workshop)
        {
            if (_game.Sfx != null && _root.gameObject.activeSelf) _game.Sfx.Click();
            _showWorkshop = workshop;
            _market.gameObject.SetActive(!workshop);
            _workshop.gameObject.SetActive(workshop);
            _marketTab.GetComponent<Image>().color = workshop ? Ui.Quiet : Ui.Active;
            _workshopTab.GetComponent<Image>().color = workshop ? Ui.Active : Ui.Quiet;
        }

        // Updates everything on the window
        public void Refresh()
        {
            var s = _game.Session;
            var city = s.DockedCity;
            bool show = city != null && _game.Running && _game.Builder.Tool == BuildTool.None;
            if (_root.gameObject.activeSelf != show)
            {
                _root.gameObject.SetActive(show);
                if (show) Show(false);
            }
            if (!show) return;

            _title.text = city.Name;
            _rank.text = city.Level < City.MaxLevel ? $"{city.Rank} · growing" : city.Rank;
            Ui.Fill(_growth, city.LevelProgress);

            if (_showWorkshop) RefreshWorkshop(s);
            else RefreshMarket(s, city);

            _people.text = s.Train.FreeSeats + s.Train.Riders == 0
                ? $"Waiting: {city.WaitingCount}. Buy a coach to carry passengers."
                : $"Waiting {city.WaitingCount}  ·  On board {s.Train.Riders}  ·  Free seats {s.Train.FreeSeats}";
            RefreshConsist(s);
            int towns = RefreshTowns(s, city);
            _where.text = towns > 0 ? "Next stop" : "First connect another town with rails";

            float top = _showWorkshop ? 506f : 116f + _marketRows * 65f;
            _lower.anchoredPosition = new Vector2(0f, -top);
            _root.sizeDelta = new Vector2(580f, top + 182f + (towns + 2) / 3 * 62f);
        }

        // Updates the goods list
        private void RefreshMarket(GameSession s, City city)
        {
            var market = s.Market(out int count);
            _marketRows = count;
            for (int i = 0; i < _rows.Length; i++)
            {
                var row = _rows[i];
                if (row.Root.gameObject.activeSelf != i < count) row.Root.gameObject.SetActive(i < count);
                if (i >= count) continue;

                var m = market[i];
                row.Good = m.Good;
                row.Icon.sprite = Icons.Of(m.Good);
                row.Name.text = m.Onboard > 0 ? $"{Goods.Name(m.Good)}\n<size=18><color=#FFCF5C>on train {m.Onboard}</color></size>" : Goods.Name(m.Good);

                bool wanted = city.DemandFor(m.Good) == Demand.Wants;
                if (wanted) row.Best.text = "<color=#9BE38A>Wanted\nhere</color>";
                else if (m.BestCity < 0) row.Best.text = "No buyer\nconnected";
                else if (m.Buy > 0) row.Best.text = m.Profit > 0
                    ? $"{s.Cities[m.BestCity].Name}: {m.BestPrice}\n<color=#9BE38A>profit +{m.Profit}</color>"
                    : $"{s.Cities[m.BestCity].Name}: {m.BestPrice}\n<color=#FF7C5E>no profit</color>";
                else row.Best.text = $"{s.Cities[m.BestCity].Name}: {m.BestPrice}";

                row.Buy.gameObject.SetActive(m.Buy > 0);
                row.BuyText.text = $"Buy {m.Buy}";
                row.Buy.interactable = s.Train.RoomFor(m.Good) > 0 && s.Wallet.Money >= m.Buy;
                row.SellText.text = $"Sell {m.SellHere}";
                row.Sell.interactable = m.Onboard > 0;
                row.SellImage.color = m.Onboard > 0 && (wanted || s.HasContract(m.Good, city.Index)) ? Ui.Good : Ui.Quiet;
            }
        }

        // Updates the upgrades
        private void RefreshWorkshop(GameSession s)
        {
            bool room = s.Train.Wagons.Count < Train.MaxWagons;
            _cargo.interactable = room && s.Wallet.Money >= Wagon.Price(WagonKind.Cargo);
            _coach.interactable = room && s.Wallet.Money >= Wagon.Price(WagonKind.Passenger);
            for (int i = 0; i < _upgrades.Length; i++)
            {
                int level = s.Train.UpgradeLevel((UpgradeKind)i);
                int price = Upgrades.Price(level);
                _upgrades[i].Price.text = price > 0 ? $"<color=#FFCF5C>{price}</color> gold" : "Max";
                _upgrades[i].Button.interactable = price > 0 && s.Wallet.Money >= price;
                for (int d = 0; d < _upgrades[i].Dots.Length; d++) _upgrades[i].Dots[d].color = d < level ? Ui.Gold : new Color(1f, 1f, 1f, 0.18f);
            }
        }

        // Updates the wagon boxes
        private void RefreshConsist(GameSession s)
        {
            var node = s.Train.Wagons.Head;
            for (int i = 0; i < _wagons.Count; i++)
            {
                var (button, icon, text) = _wagons[i];
                button.gameObject.SetActive(node != null);
                if (node == null) continue;
                var w = node.Value;
                icon.sprite = w.Kind == WagonKind.Cargo && w.Amount > 0 ? Icons.Of(w.Good) : Icons.Get(w.Kind.ToString());
                bool asked = node == _sellAsked && Time.unscaledTime - _sellAskedAt < 3f;
                text.text = asked ? "Sell it?" : $"{w.Load}/{w.Capacity}";
                text.color = asked ? Ui.Gold : w.Free == 0 ? Ui.Profit : Ui.Text;
                node = node.Next;
            }
        }

        // Updates the next stop buttons
        private int RefreshTowns(GameSession s, City here)
        {
            int slot = 0;
            for (int i = 0; i < _townButtons.Length; i++)
            {
                bool show = i != here.Index && s.IsConnected(i);
                var b = _townButtons[i];
                if (b.gameObject.activeSelf != show) b.gameObject.SetActive(show);
                if (!show) continue;
                Ui.Put(b, Ui.TopLeft, (slot % 3) * 183f, -(slot / 3) * 62f, 178f, 56f);
                b.GetComponent<Image>().color = s.Route != null && s.Route.City == i ? Ui.Active : Ui.Quiet;
                slot++;
            }
            return slot;
        }

        // Buy button
        private void Buy(Good good)
        {
            if (_game.Session.BuyGood(good) > 0) _game.Sfx.Load();
            else _game.Sfx.Error();
            Refresh();
        }

        // Sell button
        private void Sell(Good good)
        {
            if (_game.Session.SellGood(good) <= 0) _game.Sfx.Error();
            Refresh();
        }

        // Buy wagon button
        private void BuyWagon(WagonKind kind)
        {
            if (_game.Session.BuyWagon(kind)) _game.Sfx.Upgrade();
            else _game.Sfx.Error();
            Refresh();
        }

        // Buy upgrade button
        private void BuyUpgrade(UpgradeKind kind)
        {
            if (_game.Session.BuyUpgrade(kind)) _game.Sfx.Upgrade();
            else _game.Sfx.Error();
            Refresh();
        }

        private void AskSell(int index)
        {
            var node = _game.Session.Train.Wagons.Head;
            while (index-- > 0 && node != null) node = node.Next;
            if (node == null) return;

            // The second click within three seconds confirms.
            if (node == _sellAsked && Time.unscaledTime - _sellAskedAt < 3f)
            {
                if (_game.Session.SellWagon(node)) _game.Sfx.Remove();
                else _game.Sfx.Error();
                _sellAsked = null;
            }
            else
            {
                _sellAsked = node;
                _sellAskedAt = Time.unscaledTime;
                _game.Sfx.Click();
            }
            Refresh();
        }
    }
}
