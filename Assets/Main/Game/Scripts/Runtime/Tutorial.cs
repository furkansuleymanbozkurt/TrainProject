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

        private readonly RailTownGame _game;
        private readonly RectTransform _root, _pointer;
        private readonly Text _text, _count;
        private readonly Button _next;
        private Step _step = (Step)(-1);
        private RectTransform _highlight;
        private Watched _shown;

        public bool Active => _step != Step.Done;

        public Tutorial(RailTownGame game, RectTransform parent)
        {
            _game = game;
            _root = Ui.Put(Ui.Card("Tutorial", parent), Ui.Bottom, -76f, 112f, 840f, 132f);
            _count = Ui.Put(Ui.Label(_root, "", 20, TextAnchor.MiddleLeft, Ui.Gold, true), Ui.TopLeft, 24f, -8f, 300f, 28f);
            _text = Ui.Put(Ui.Label(_root, "", 23, TextAnchor.UpperLeft), Ui.TopLeft, 24f, -38f, 630f, 88f);
            _text.lineSpacing = 0.92f;
            _next = Ui.Put(Ui.MakeButton(_root, "Next", 25, Next, out _, Ui.Good), Ui.Right, -20f, -12f, 150f, 56f);
            var skip = Ui.Put(Ui.MakeButton(_root, "Skip tutorial", 18, Skip, out _, Ui.Quiet), Ui.TopRight, -20f, -8f, 150f, 28f);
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
            _count.text = $"First trip · {(int)_step + 1}/{StepCount}";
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
                    Say(0, "Welcome, driver! Connect towns with rails, carry goods, earn money.\nMove the map with a <color=#FFCF5C>right drag</color>, zoom with the wheel.", true);
                    break;

                case Step.LayRails:
                    if (s.IsConnected(Second)) { Go(Step.Load); break; }
                    if (!building)
                    {
                        Say(0, "There is a gap in the line to Saltburn.\nClick <color=#FFCF5C>Build Rail</color> (shortcut: 1).");
                        _highlight = _game.RailButton;
                    }
                    else Say(1, "<color=#FFCF5C>Hold the left button and drag</color> over the marks, then let go.\nSwitches, curves and bridges are made for you.");
                    _game.Markers.Mark(new Cell(5, 3));
                    _game.Markers.Mark(new Cell(6, 3));
                    break;

                case Step.Load:
                    if (s.Train.CargoOf(Good.Grain) > 0) { Go(Step.PickTown); break; }
                    if (building) Say(0, "The line is ready! <color=#FFCF5C>Right click</color> or press Esc to put the tool down.");
                    else if (s.DockedCity == null || s.DockedCity.Index != Home) Say(1, "Go back to Wheatfield: click its sign and drive with <color=#FFCF5C>W</color>.");
                    else
                    {
                        Say(2, "Wheatfield makes grain, so it is cheap here. Saltburn wants grain.\nClick <color=#FFCF5C>Buy</color> in the Grain row.");
                        _highlight = station.BuyButton(Good.Grain);
                    }
                    break;

                case Step.PickTown:
                    if ((s.Route != null && s.Route.City == Second) || IsAt(Second)) { Go(Step.Drive); break; }
                    Say(0, "The wagon is full. Now choose your stop: <color=#FFCF5C>Saltburn</color>.\nYou can also click its sign on the map. The switches set themselves.");
                    if (station.Visible) _highlight = station.TownButton(Second);
                    break;

                case Step.Drive:
                    if (IsAt(Second)) { Go(Step.Sell); break; }
                    if (s.Route == null) Say(1, "Click the sign of Saltburn, then hold <color=#FFCF5C>W</color>.");
                    else if (s.Route.Direction < 0) Say(2, "The stop is behind you: hold <color=#FFCF5C>S</color>.");
                    else Say(0, "Hold <color=#FFCF5C>W</color>. The train slows down at the stop by itself.\n<color=#FFCF5C>S</color> is the brake, <color=#FFCF5C>H</color> is the whistle.");
                    break;

                case Step.Sell:
                    if (s.Train.CargoOf(Good.Grain) == 0) { Go(Step.Plates); break; }
                    Say(0, "You are here! The passengers paid and got off.\nClick the green <color=#FFCF5C>Sell</color> button next to Grain.");
                    if (station.Visible) _highlight = station.SellButton(Good.Grain);
                    break;

                case Step.Plates:
                    Say(0, "Read the signs: a <color=#9BE38A>green</color> circle is what a town makes, <color=#FFB04A>orange</color> is what it wants.\nBring what it wants: the town grows and pays more.", true);
                    _highlight = null;
                    break;

                case Step.Connect:
                    if (s.IsConnected(Third)) { Go(Step.Finish); break; }
                    if (!building)
                    {
                        Say(0, "Blackhill is next. Use <color=#FFCF5C>Build Rail</color> to lay a line\nfrom the other end of Saltburn to Blackhill.");
                        _highlight = _game.RailButton;
                    }
                    else Say(1, "Follow the marks in one drag: right, then up.\nMade a mistake? <color=#FFCF5C>Ctrl+Z</color> gives the money back too.");
                    _game.Markers.Mark(new Cell(10, 3));
                    _game.Markers.Mark(new Cell(11, 3));
                    _game.Markers.Mark(new Cell(11, 4));
                    _game.Markers.Mark(new Cell(11, 5));
                    break;

                case Step.Finish:
                    Say(0, $"All towns are connected! Reach <color=#FFCF5C>{s.Level.TargetMoney} gold</color> to finish the level.\nOrders and the Workshop make it faster. Have a good trip!", true);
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
