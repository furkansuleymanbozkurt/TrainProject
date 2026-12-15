using Game.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Runtime
{
    public enum BuildTool
    {
        None,
        Straight,
        Curve,
        Switch,
        Bulldoze,
    }

    /// <summary>
    /// Mouse building: pick a tool (1-4), rotate with R, left click to place, right click toggles
    /// a switch or drops the tool. Straight rails can be dragged out in a line. Ctrl+Z / Ctrl+Y undo and redo.
    /// </summary>
    public sealed class BuildController : MonoBehaviour
    {
        private IronCaravanGame _game;
        private BuildTool _tool;
        private int _rotation;

        private Transform _ghostRoot;
        private GameObject _ghostModel;
        private GameObject _cursor;
        private Cell _ghostCell = new Cell(-1, -1);
        private TrackPiece _ghostPiece;
        private bool _ghostValid;

        private bool _dragging;
        private Cell _lastDragCell;

        public BuildTool Tool => _tool;
        public int Rotation => _rotation;
        public bool HasHover { get; private set; }
        public Cell Hover { get; private set; }

        public void Bind(IronCaravanGame game)
        {
            _game = game;
            _dragging = false;
            ForceGhostRebuild();
        }

        public void SelectTool(BuildTool tool)
        {
            _tool = _tool == tool ? BuildTool.None : tool;
            _dragging = false;
            ForceGhostRebuild();
            _game.Sfx.Click();
        }

        public void Rotate(int steps)
        {
            _rotation = ((_rotation + steps) % 4 + 4) % 4;
            ForceGhostRebuild();
        }

        public void Undo()
        {
            var r = _game.Session.Editor.Undo();
            if (r == EditResult.Ok) _game.Sfx.Remove();
            else if (r == EditResult.NothingToDo) _game.Toast("Geri alınacak bir şey yok.");
            else _game.Report(r);
        }

        public void Redo()
        {
            var r = _game.Session.Editor.Redo();
            if (r == EditResult.Ok) _game.Sfx.Build();
            else if (r == EditResult.NothingToDo) _game.Toast("İleri alınacak bir şey yok.");
            else _game.Report(r);
        }

        /// <summary>Cost of the current tool on a cell, after the refund for what it replaces. Negative means money back.</summary>
        public int CostAt(Cell cell)
        {
            var existing = _game.Session.Grid[cell];
            int refund = existing.IsEmpty ? 0 : TrackEditor.Refund(existing.Kind);
            if (_tool == BuildTool.Bulldoze) return -refund;
            return TrackEditor.Price(KindOf(_tool)) - refund;
        }

        private void Awake()
        {
            _ghostRoot = new GameObject("Build Ghost").transform;
            _ghostRoot.SetParent(transform, false);

            _cursor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _cursor.name = "Cell Cursor";
            Destroy(_cursor.GetComponent<Collider>());
            _cursor.transform.SetParent(_ghostRoot, false);
            _cursor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _cursor.transform.localScale = new Vector3(GameSession.CellSize * 0.96f, GameSession.CellSize * 0.96f, 1f);
            _cursor.SetActive(false);
        }

        private void Update()
        {
            if (_game == null || !_game.Running)
            {
                HideGhost();
                return;
            }

            ReadKeys();
            UpdateHover();
            ReadMouse();
            UpdateGhost();
        }

        private void ReadKeys()
        {
            var k = Keyboard.current;
            if (k == null) return;

            bool ctrl = k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed;
            bool shift = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;

            if (ctrl)
            {
                if (k.zKey.wasPressedThisFrame)
                {
                    if (shift) Redo();
                    else Undo();
                }
                if (k.yKey.wasPressedThisFrame) Redo();
                return;
            }

            if (k.digit1Key.wasPressedThisFrame) SelectTool(BuildTool.Straight);
            if (k.digit2Key.wasPressedThisFrame) SelectTool(BuildTool.Curve);
            if (k.digit3Key.wasPressedThisFrame) SelectTool(BuildTool.Switch);
            if (k.digit4Key.wasPressedThisFrame) SelectTool(BuildTool.Bulldoze);
            if (k.escapeKey.wasPressedThisFrame && _tool != BuildTool.None) SelectTool(_tool);
            if (k.rKey.wasPressedThisFrame) Rotate(shift ? -1 : 1);
        }

        private void UpdateHover()
        {
            HasHover = false;
            var mouse = Mouse.current;
            var cam = _game.ViewCamera;
            if (mouse == null || cam == null || UIInput.PointerOverUI()) return;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return;
            float t = -ray.origin.y / ray.direction.y;
            if (t < 0f) return;

            Vector3 hit = ray.origin + ray.direction * t;
            var cell = TrackGeometry.CellAt(hit.x, hit.z, GameSession.CellSize);
            if (!_game.Session.Grid.InBounds(cell)) return;

            HasHover = true;
            Hover = cell;
        }

        private void ReadMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            if (mouse.leftButton.wasReleasedThisFrame) _dragging = false;
            if (!HasHover) return;

            var session = _game.Session;

            if (mouse.rightButton.wasPressedThisFrame)
            {
                if (session.Grid[Hover].Kind == PieceKind.Switch) Toggle(Hover);
                else if (_tool != BuildTool.None) SelectTool(_tool);
                return;
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (_tool == BuildTool.None)
                {
                    if (session.Grid[Hover].Kind == PieceKind.Switch) Toggle(Hover);
                    return;
                }

                Apply(Hover, true);
                _dragging = _tool == BuildTool.Straight || _tool == BuildTool.Bulldoze;
                _lastDragCell = Hover;
                return;
            }

            if (_dragging && mouse.leftButton.isPressed && Hover != _lastDragCell)
            {
                // Dragging a straight lays it along the direction of the drag.
                if (_tool == BuildTool.Straight && Hover.ManhattanTo(_lastDragCell) == 1)
                {
                    int r = Hover.X != _lastDragCell.X ? 1 : 0;
                    if (r != (_rotation & 1)) Rotate(1);
                }
                _lastDragCell = Hover;
                Apply(Hover, false);
            }
        }

        private void Toggle(Cell cell)
        {
            var r = _game.Session.ToggleSwitch(cell);
            if (r == EditResult.Ok) _game.Sfx.Click();
            else if (r != EditResult.UnderTrain) _game.Report(r);
            else _game.Sfx.Error();
        }

        private void Apply(Cell cell, bool loud)
        {
            var editor = _game.Session.Editor;
            EditResult r;
            if (_tool == BuildTool.Bulldoze)
            {
                if (_game.Session.Grid[cell].IsEmpty) return;
                r = editor.Remove(cell);
                if (r == EditResult.Ok) _game.Sfx.Remove();
            }
            else
            {
                var piece = new TrackPiece(KindOf(_tool), _rotation);
                if (_game.Session.Grid[cell].Equals(piece)) return;
                r = editor.Place(cell, piece);
                if (r == EditResult.Ok) _game.Sfx.Build();
            }

            if (r != EditResult.Ok && (loud || r == EditResult.NoMoney)) _game.Report(r);
            ForceGhostRebuild();
        }

        private static PieceKind KindOf(BuildTool tool)
        {
            switch (tool)
            {
                case BuildTool.Straight: return PieceKind.Straight;
                case BuildTool.Curve: return PieceKind.Curve;
                case BuildTool.Switch: return PieceKind.Switch;
                default: return PieceKind.None;
            }
        }

        private void ForceGhostRebuild() => _ghostCell = new Cell(-1, -1);

        private void HideGhost()
        {
            if (_cursor != null) _cursor.SetActive(false);
            if (_ghostModel != null) _ghostModel.SetActive(false);
        }

        private void UpdateGhost()
        {
            if (!HasHover)
            {
                HideGhost();
                return;
            }

            var session = _game.Session;
            var grid = session.Grid;
            TrackPiece piece = _tool == BuildTool.None || _tool == BuildTool.Bulldoze ? TrackPiece.Empty : new TrackPiece(KindOf(_tool), _rotation);

            bool valid;
            if (_tool == BuildTool.None) valid = grid[Hover].Kind == PieceKind.Switch;
            else if (_tool == BuildTool.Bulldoze) valid = grid.IsBuildable(Hover) && !grid[Hover].IsEmpty && !session.IsUnderTrain(Hover);
            else valid = grid.IsBuildable(Hover) && !session.IsUnderTrain(Hover) && session.Wallet.CanPay(CostAt(Hover));

            Vector3 center = TrackGeometry.CellCenter(Hover, GameSession.CellSize).ToUnity();
            _cursor.SetActive(true);
            _cursor.transform.position = center + Vector3.up * 0.03f;
            Color tint = _tool == BuildTool.None ? new Color(1f, 0.95f, 0.8f) : valid ? Palette.Ok : Palette.Bad;
            _cursor.GetComponent<Renderer>().sharedMaterial = Palette.Mat(tint * (valid ? 0.9f : 0.8f));

            if (Hover == _ghostCell && piece.Equals(_ghostPiece) && valid == _ghostValid) return;

            _ghostCell = Hover;
            _ghostPiece = piece;
            _ghostValid = valid;

            if (_ghostModel != null) Destroy(_ghostModel);
            _ghostModel = null;
            if (piece.IsEmpty) return;

            _ghostModel = _game.Rails.Build(piece, Hover, _ghostRoot, "Ghost Piece");
            _ghostModel.transform.localPosition = Vector3.up * 0.25f;
            var mat = Palette.Mat(valid ? Palette.Ok : Palette.Bad);
            foreach (var r in _ghostModel.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
