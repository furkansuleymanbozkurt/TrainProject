using Game.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Runtime
{
    public enum BuildTool
    {
        None,
        Rail,
        Bulldoze
    }

    /// <summary>
    /// Mouse building. With the rail tool the player drags a line and the pieces work themselves out:
    /// straights, curves, junctions, bridges. Without a tool a click throws a junction or picks a town.
    /// </summary>
    public sealed class BuildController : MonoBehaviour
    {
        private const float Cell = GameSession.CellSize;

        private readonly TrackPlan _plan = new TrackPlan();
        private readonly MeshForge _forge = new MeshForge();
        private IronCaravanGame _game;
        private BuildTool _tool;
        private int _rotation = 1;
        private bool _dragging;
        private Cell _dragCell;
        private Transform _ghost, _overlay;
        private int _ghostKey;
        private bool _overlayDirty;

        public BuildTool Tool => _tool;
        public TrackPlan Plan => _plan;
        public bool HasHover { get; private set; }
        public Cell Hover { get; private set; }
        public bool Dragging => _dragging;

        public void Bind(IronCaravanGame game)
        {
            _game = game;
            _dragging = false;
            _tool = BuildTool.None;
            _plan.Clear();
            _overlayDirty = true;
            DropGhost();
            game.Session.NetworkChanged += () => _overlayDirty = true;
        }

        public void SelectTool(BuildTool tool)
        {
            _tool = _tool == tool ? BuildTool.None : tool;
            _dragging = false;
            _overlayDirty = true;
            DropGhost();
            _game.Sfx.Click();
        }

        public void Undo()
        {
            var r = _game.Session.Editor.Undo();
            if (r == EditResult.Ok) _game.Sfx.Remove();
            else if (r == EditResult.NothingToDo) _game.Toast("Geri alınacak bir şey yok.");
            else _game.Report(r);
            _ghostKey = 0;
        }

        public void Redo()
        {
            var r = _game.Session.Editor.Redo();
            if (r == EditResult.Ok) _game.Sfx.Build();
            else if (r == EditResult.NothingToDo) _game.Toast("İleri alınacak bir şey yok.");
            else _game.Report(r);
            _ghostKey = 0;
        }

        private void Update()
        {
            if (_game == null || _game.Session == null) return;
            if (!_game.Running)
            {
                DropGhost();
                if (_overlay != null) _overlay.gameObject.SetActive(false);
                return;
            }

            ReadKeys();
            UpdateHover();
            ReadMouse();
            UpdateGhost();
            UpdateOverlay();
        }

        private void ReadKeys()
        {
            var k = Keyboard.current;
            if (k == null) return;

            if (k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed)
            {
                bool shift = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
                // Key names follow the US layout; on a Turkish Q keyboard Z and Y sit in the same places.
                if (k.zKey.wasPressedThisFrame)
                {
                    if (shift) Redo();
                    else Undo();
                }
                if (k.yKey.wasPressedThisFrame) Redo();
                return;
            }

            if (k.digit1Key.wasPressedThisFrame) SelectTool(BuildTool.Rail);
            if (k.digit2Key.wasPressedThisFrame) SelectTool(BuildTool.Bulldoze);
            if (k.rKey.wasPressedThisFrame) _rotation ^= 1;
        }

        /// <summary>Escape and right click first drop what is in hand. True when there was something to drop.</summary>
        public bool Cancel()
        {
            if (_dragging)
            {
                _dragging = false;
                _plan.Clear();
                return true;
            }
            if (_tool == BuildTool.None) return false;
            SelectTool(_tool);
            return true;
        }

        private void UpdateHover()
        {
            HasHover = false;
            var mouse = Mouse.current;
            var cam = _game.ViewCamera;
            if (mouse == null || cam == null || (!_dragging && UIInput.PointerOverUI())) return;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (ray.direction.y > -1e-4f) return;
            Vector3 hit = ray.origin - ray.direction * (ray.origin.y / ray.direction.y);
            var cell = TrackGeometry.CellAt(hit.x, hit.z, Cell);
            if (!_game.Session.Grid.InBounds(cell)) return;
            HasHover = true;
            Hover = cell;
        }

        private void ReadMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var session = _game.Session;

            if (_dragging && mouse.leftButton.wasReleasedThisFrame)
            {
                _dragging = false;
                if (_tool == BuildTool.Rail) Lay();
                return;
            }
            if (!HasHover) return;

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (_tool == BuildTool.None)
                {
                    ClickWorld();
                    return;
                }
                _dragging = true;
                _dragCell = Hover;
                _plan.Clear();
                _plan.Extend(Hover);
                if (_tool == BuildTool.Bulldoze) Demolish(Hover, true);
                return;
            }

            if (!_dragging || Hover == _dragCell) return;
            _dragCell = Hover;
            if (_tool == BuildTool.Rail) _plan.Extend(Hover);
            else Demolish(Hover, false);
        }

        private void ClickWorld()
        {
            var session = _game.Session;
            if (session.Grid[Hover].IsJunction)
            {
                var r = session.ToggleSwitch(Hover);
                if (r == EditResult.Ok) _game.Sfx.Switch();
                else _game.Sfx.Error();
                return;
            }

            foreach (var city in session.Cities)
            {
                bool hit = city.IsPlatform(Hover);
                foreach (var lot in GameSession.BuildingLots(city)) hit |= lot == Hover;
                if (!hit) continue;
                _game.ChooseTown(city.Index);
                return;
            }
        }

        private void Lay()
        {
            var session = _game.Session;
            _plan.Evaluate(session.Editor, session.IsUnderTrain, _rotation);
            var r = session.Editor.Place(_plan);
            if (r == EditResult.Ok)
            {
                _game.Sfx.Build();
                _game.OnRailsLaid(_plan);
            }
            else _game.Report(r);
            _plan.Clear();
            _ghostKey = 0;
        }

        private void Demolish(Cell cell, bool loud)
        {
            var session = _game.Session;
            if (session.Grid[cell].IsEmpty)
            {
                if (loud) _game.Toast("Burada sökülecek ray yok.");
                return;
            }
            var r = session.Editor.Remove(cell);
            if (r == EditResult.Ok) _game.Sfx.Remove();
            else if (loud) _game.Report(r);
            _ghostKey = 0;
        }

        // ----- preview -----

        private void DropGhost()
        {
            if (_ghost != null) Destroy(_ghost.gameObject);
            _ghost = null;
            _ghostKey = 0;
        }

        private void UpdateGhost()
        {
            if (!HasHover && !_dragging)
            {
                DropGhost();
                return;
            }

            var session = _game.Session;
            if (_tool == BuildTool.Rail)
            {
                if (!_dragging)
                {
                    _plan.Clear();
                    _plan.Extend(Hover);
                }
                _plan.Evaluate(session.Editor, session.IsUnderTrain, _rotation);
            }

            int key = ((((int)_tool * 31 + Hover.X) * 67 + Hover.Y) * 131 + _plan.Count) * 7 + (int)_plan.Result * 3 + _rotation + (_dragging ? 1000003 : 1);
            if (key == _ghostKey) return;
            DropGhost();
            _ghostKey = key;

            if (_tool == BuildTool.Rail)
            {
                bool ok = _plan.Result == EditResult.Ok || _plan.Result == EditResult.NoChange;
                for (int i = 0; i < _plan.Count; i++)
                {
                    var cell = _plan.CellAt(i);
                    Tile(cell, ok ? Palette.Ok : _plan.IsBad(i) || _plan.Result == EditResult.NoMoney ? Palette.Bad : Palette.Hex(0xE8C070), 0.94f);
                    if (_plan.Changes(i) && !_plan.IsBad(i)) RailForge.Add(_forge, _plan.PieceAt(i), cell, session.Grid.IsWater(cell));
                }
            }
            else if (_tool == BuildTool.Bulldoze)
                Tile(Hover, session.Grid.IsBuildable(Hover) && !session.Grid[Hover].IsEmpty ? Palette.Bad : Palette.Stone, 0.94f);
            else if (session.Grid[Hover].IsJunction)
                Tile(Hover, Palette.Hex(0xFFE08A), 0.94f);
            else return;

            _ghost = _forge.Build("Build Ghost", transform, false);
            _ghost.localPosition = Vector3.up * 0.12f;
            UseOverlay(_ghost);
        }

        private void Tile(Cell cell, Color color, float size)
        {
            Vector3 c = TrackGeometry.CellCenter(cell, Cell).ToUnity() + Vector3.up * 0.08f;
            float h = Cell * 0.5f * size;
            _forge.Matrix = Matrix4x4.identity;
            _forge.Paint(color).Quad(c + new Vector3(-h, 0f, -h), c + new Vector3(h, 0f, -h), c + new Vector3(h, 0f, h), c + new Vector3(-h, 0f, h), c - Vector3.up);
        }

        /// <summary>Grid lines plus arrows at every platform end that still has no rail.</summary>
        private void UpdateOverlay()
        {
            bool show = _tool != BuildTool.None;
            if (_overlay != null && _overlay.gameObject.activeSelf != show) _overlay.gameObject.SetActive(show);
            if (!show) return;

            if (_overlayDirty || _overlay == null)
            {
                _overlayDirty = false;
                if (_overlay != null) Destroy(_overlay.gameObject);
                var session = _game.Session;
                var grid = session.Grid;
                float w = grid.Width * Cell, d = grid.Height * Cell;
                _forge.Paint(Palette.Cream);
                for (int x = 0; x <= grid.Width; x++) Line(new Vector3(x * Cell, 0.05f, 0f), new Vector3(x * Cell, 0.05f, d), Vector3.right * 0.035f);
                for (int y = 0; y <= grid.Height; y++) Line(new Vector3(0f, 0.05f, y * Cell), new Vector3(w, 0.05f, y * Cell), Vector3.forward * 0.035f);

                _forge.Paint(Palette.Hex(0xFFC93C));
                foreach (var city in session.Cities)
                {
                    var side = city.EastWest ? Side.West : Side.South;
                    OpenEnd(grid, city.Platform, side);
                    OpenEnd(grid, city.PlatformEnd, Sides.Opposite(side));
                }
                _overlay = _forge.Build("Build Overlay", transform, false);
                UseOverlay(_overlay);
            }
        }

        private void OpenEnd(TrackGrid grid, Cell cell, Side side)
        {
            if (!grid.IsBuildable(cell.Step(side)) || grid.TryNext(cell, side, out _, out _)) return;
            Vector3 at = TrackGeometry.EdgeMid(cell, side, Cell).ToUnity() + Sides.Normal(side).ToUnity() * 1.6f + Vector3.up * 0.15f;
            RailForge.Arrow(_forge, at, Sides.Normal(side).ToUnity(), 1.5f);
        }

        private void Line(Vector3 a, Vector3 b, Vector3 half) => _forge.Quad(a - half, b - half, b + half, a + half, a - Vector3.up);

        public static void UseOverlay(Transform model)
        {
            var r = model.GetComponent<Renderer>();
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = VisualKit.Instance.overlay;
            r.sharedMaterials = mats;
            r.receiveShadows = false;
        }
    }
}
