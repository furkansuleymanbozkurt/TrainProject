using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>Arrows along the planned trip, and bouncing markers over cells the tutorial talks about.</summary>
    public sealed class RouteView : MonoBehaviour
    {
        private readonly MeshForge _forge = new MeshForge();
        private readonly Transform[] _markers = new Transform[8];
        private GameSession _session;
        private Transform _arrows;
        private Route _shown;
        private int _shownAt;
        private int _markerCount;

        public void Bind(GameSession session)
        {
            _session = session;
            for (int i = 0; i < _markers.Length; i++)
            {
                _forge.Paint(Palette.Hex(0xFFC93C), Finish.Glow).Tube(new Vector3(0f, 1.3f, 0f), Vector3.zero, 0.75f, 0f, 4);
                _forge.Tube(new Vector3(0f, 2.3f, 0f), new Vector3(0f, 1.3f, 0f), 0.3f, 0.3f, 4);
                _markers[i] = _forge.Build("Marker", transform, false);
                _markers[i].gameObject.SetActive(false);
            }
        }

        public void ClearMarkers() => _markerCount = 0;

        public void Mark(Cell cell) => Mark(TrackGeometry.CellCenter(cell, GameSession.CellSize).ToUnity());

        public void Mark(Vector3 at)
        {
            if (_markerCount >= _markers.Length) return;
            _markers[_markerCount++].localPosition = at;
        }

        private void LateUpdate()
        {
            if (_session == null) return;
            var route = _session.Route;
            if (route != _shown || (route != null && route.At != _shownAt)) Redraw(route);
            if (_arrows != null) _arrows.localPosition = Vector3.up * (0.06f + 0.05f * Mathf.Sin(Time.time * 5f));

            for (int i = 0; i < _markers.Length; i++)
            {
                bool on = i < _markerCount;
                if (_markers[i].gameObject.activeSelf != on) _markers[i].gameObject.SetActive(on);
                if (!on) continue;
                var p = _markers[i].localPosition;
                p.y = 1.1f + Mathf.Abs(Mathf.Sin(Time.time * 3.2f + i * 0.4f)) * 0.9f;
                _markers[i].localPosition = p;
                _markers[i].localRotation = Quaternion.Euler(0f, Time.time * 80f, 0f);
            }
        }

        private void Redraw(Route route)
        {
            _shown = route;
            _shownAt = route?.At ?? 0;
            if (_arrows != null) Destroy(_arrows.gameObject);
            _arrows = null;
            if (route == null || route.At + 1 >= route.Count) return;

            _forge.Paint(Palette.Hex(0xFFD54F));
            for (int i = route.At + 1; i < route.Count; i++)
            {
                var s = route.Steps[i];
                float length = TrackGeometry.Length(s.Entry, s.Exit, GameSession.CellSize);
                for (int k = 0; k < 2; k++)
                {
                    TrackGeometry.Sample(s.Cell, s.Entry, s.Exit, GameSession.CellSize, length * (0.25f + 0.5f * k), out var p, out var f);
                    RailForge.Arrow(_forge, p.ToUnity() + Vector3.up * 0.42f, f.ToUnity(), 0.8f);
                }
            }
            _arrows = _forge.Build("Route", transform, false);
            BuildController.UseOverlay(_arrows);
        }
    }
}
