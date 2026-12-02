using System;
using System.Numerics;

namespace Game.Simulation
{
    public sealed class TrackPath
    {
        private readonly Vector3[] _points;
        private readonly float[] _cumulative;
        private readonly int _segmentCount;

        public bool IsLoop { get; }
        public float Length { get; }
        public int PointCount => _points.Length;

        public TrackPath(Vector3[] points, bool isLoop)
        {
            if (points == null || points.Length < 2)
                throw new ArgumentException("A track needs at least two points.", nameof(points));

            _points = (Vector3[])points.Clone();
            IsLoop = isLoop;
            _segmentCount = isLoop ? _points.Length : _points.Length - 1;
            _cumulative = new float[_segmentCount + 1];

            for (int i = 0; i < _segmentCount; i++)
            {
                Vector3 a = _points[i];
                Vector3 b = _points[(i + 1) % _points.Length];
                _cumulative[i + 1] = _cumulative[i] + Vector3.Distance(a, b);
            }

            Length = _cumulative[_segmentCount];
            if (Length <= 0f)
                throw new ArgumentException("Track length must be greater than zero.", nameof(points));
        }

        public float Wrap(float distance)
        {
            if (!IsLoop)
                return Math.Clamp(distance, 0f, Length);

            float wrapped = distance % Length;
            return wrapped < 0f ? wrapped + Length : wrapped;
        }

        public void Sample(float distance, out Vector3 position, out Vector3 forward)
        {
            float d = Wrap(distance);
            int segment = FindSegment(d);

            Vector3 a = _points[segment];
            Vector3 b = _points[(segment + 1) % _points.Length];
            float segmentLength = _cumulative[segment + 1] - _cumulative[segment];

            if (segmentLength <= 0f)
            {
                position = a;
                forward = Vector3.UnitZ;
                return;
            }

            float t = (d - _cumulative[segment]) / segmentLength;
            position = Vector3.Lerp(a, b, t);
            forward = (b - a) / segmentLength;
        }

        private int FindSegment(float distance)
        {
            int low = 0;
            int high = _segmentCount - 1;

            while (low < high)
            {
                int mid = (low + high + 1) / 2;
                if (_cumulative[mid] <= distance) low = mid;
                else high = mid - 1;
            }

            return low;
        }
    }
}
