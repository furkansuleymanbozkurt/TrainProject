using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    [ExecuteAlways]
    public sealed class TrackLayout : MonoBehaviour
    {
        private const string ContainerName = "Pieces";

        [SerializeField, Min(0)] private int flatsX = 4;
        [SerializeField, Min(0)] private int flatsZ = 2;
        [SerializeField, Range(1, 32)] private int arcSegments = 12;

        [Header("Pieces")]
        [SerializeField] private GameObject flatPrefab;
        [SerializeField] private GameObject turnPrefab;
        [SerializeField, Min(0.1f)] private float flatLength = 3f;
        [SerializeField, Min(0.1f)] private float turnRadius = 3f;
        [SerializeField] private Vector3 flatCenter = new Vector3(0.022f, 0f, 0f);
        [SerializeField] private Vector3 turnArcCenter = new Vector3(1.382f, 0f, 1.7f);
        [SerializeField] private float pieceHeight;

        private Transform _container;
        private bool _dirty;

        public TrackPath Path { get; private set; }

        private float StraightX => flatsX * flatLength;
        private float StraightZ => flatsZ * flatLength;

        private void OnEnable()
        {
            Path = BuildPath();

            if (Application.isPlaying) Rebuild();
            else RequestRebuild();
        }

        private void OnValidate()
        {
            RequestRebuild();
        }

        private void Update()
        {
            if (_dirty) Rebuild();
        }

        private void RequestRebuild()
        {
            _dirty = true;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.EditorApplication.delayCall -= DelayedRebuild;
                UnityEditor.EditorApplication.delayCall += DelayedRebuild;
            }
#endif
        }

#if UNITY_EDITOR
        private void DelayedRebuild()
        {
            if (this == null || !_dirty) return;
            Rebuild();
        }
#endif

        public void Evaluate(float distance, out Vector3 position, out Quaternion rotation)
        {
            Path.Sample(distance, out var p, out var f);
            position = transform.TransformPoint(new Vector3(p.X, p.Y, p.Z));
            Vector3 forward = transform.TransformDirection(new Vector3(f.X, f.Y, f.Z));
            rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        private System.Numerics.Vector3[] BuildPoints()
        {
            return TrackShapes.RoundedLoop(StraightX, StraightZ, turnRadius, arcSegments);
        }

        private TrackPath BuildPath()
        {
            return new TrackPath(BuildPoints(), true);
        }

        private void Rebuild()
        {
            _dirty = false;
            Path = BuildPath();
            ClearPieces();

            _container = new GameObject(ContainerName).transform;
            _container.SetParent(transform, false);
            SpawnFlats();
            SpawnTurns();
        }

        private void ClearPieces()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child.name != ContainerName) continue;

                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }
        }

        private void SpawnFlats()
        {
            if (flatPrefab == null) return;

            float r = turnRadius;
            for (int i = 0; i < flatsX; i++)
            {
                float x = (i + 0.5f) * flatLength;
                Place(flatPrefab, flatCenter, new Vector3(x, 0f, -r), 90f, $"Flat_S_{i}");
                Place(flatPrefab, flatCenter, new Vector3(x, 0f, StraightZ + r), 90f, $"Flat_N_{i}");
            }

            for (int i = 0; i < flatsZ; i++)
            {
                float z = (i + 0.5f) * flatLength;
                Place(flatPrefab, flatCenter, new Vector3(StraightX + r, 0f, z), 0f, $"Flat_E_{i}");
                Place(flatPrefab, flatCenter, new Vector3(-r, 0f, z), 0f, $"Flat_W_{i}");
            }
        }

        private void SpawnTurns()
        {
            if (turnPrefab == null) return;

            Place(turnPrefab, turnArcCenter, new Vector3(StraightX, 0f, 0f), 270f, "Turn_SE");
            Place(turnPrefab, turnArcCenter, new Vector3(StraightX, 0f, StraightZ), 180f, "Turn_NE");
            Place(turnPrefab, turnArcCenter, new Vector3(0f, 0f, StraightZ), 90f, "Turn_NW");
            Place(turnPrefab, turnArcCenter, Vector3.zero, 0f, "Turn_SW");
        }

        private void Place(GameObject prefab, Vector3 pivot, Vector3 target, float yaw, string label)
        {
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 flatPivot = new Vector3(pivot.x, 0f, pivot.z);

            var piece = Instantiate(prefab, _container);
            piece.name = label;
            piece.transform.localRotation = rotation;
            piece.transform.localPosition = target - rotation * flatPivot + Vector3.up * pieceHeight;
        }

        private void OnDrawGizmos()
        {
            if (flatLength <= 0f || turnRadius <= 0f || arcSegments < 1) return;

            var points = BuildPoints();
            Gizmos.color = Color.yellow;
            for (int i = 0; i < points.Length; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % points.Length];
                Gizmos.DrawLine(
                    transform.TransformPoint(new Vector3(a.X, a.Y, a.Z)),
                    transform.TransformPoint(new Vector3(b.X, b.Y, b.Z)));
            }
        }
    }
}
