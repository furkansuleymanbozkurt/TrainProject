using System;
using System.Numerics;

namespace Game.Simulation
{
    public static class TrackShapes
    {
        public static Vector3[] RoundedRectangle(int width, int height, float cellSize, int arcSegments)
        {
            if (width < 2) throw new ArgumentOutOfRangeException(nameof(width));
            if (height < 2) throw new ArgumentOutOfRangeException(nameof(height));
            if (cellSize <= 0f) throw new ArgumentOutOfRangeException(nameof(cellSize));
            if (arcSegments < 1) throw new ArgumentOutOfRangeException(nameof(arcSegments));

            float maxX = (width - 1) * cellSize;
            float maxZ = (height - 1) * cellSize;
            float radius = cellSize * 0.5f;

            Vector3[] corners =
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(maxX, 0f, 0f),
                new Vector3(maxX, 0f, maxZ),
                new Vector3(0f, 0f, maxZ)
            };

            var points = new Vector3[corners.Length * (arcSegments + 1)];
            int index = 0;

            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 previous = corners[(i + corners.Length - 1) % corners.Length];
                Vector3 corner = corners[i];
                Vector3 next = corners[(i + 1) % corners.Length];

                Vector3 incoming = Vector3.Normalize(corner - previous);
                Vector3 outgoing = Vector3.Normalize(next - corner);
                Vector3 center = corner - incoming * radius + outgoing * radius;

                for (int s = 0; s <= arcSegments; s++)
                {
                    float angle = (float)s / arcSegments * MathF.PI * 0.5f;
                    points[index++] = center
                        - outgoing * (radius * MathF.Cos(angle))
                        + incoming * (radius * MathF.Sin(angle));
                }
            }

            return points;
        }

        public static Vector3[] RoundedLoop(float straightX, float straightZ, float radius, int arcSegments)
        {
            if (straightX < 0f) throw new ArgumentOutOfRangeException(nameof(straightX));
            if (straightZ < 0f) throw new ArgumentOutOfRangeException(nameof(straightZ));
            if (radius <= 0f) throw new ArgumentOutOfRangeException(nameof(radius));
            if (arcSegments < 1) throw new ArgumentOutOfRangeException(nameof(arcSegments));

            Vector3[] centers =
            {
                new Vector3(straightX, 0f, 0f),
                new Vector3(straightX, 0f, straightZ),
                new Vector3(0f, 0f, straightZ),
                new Vector3(0f, 0f, 0f)
            };

            var points = new Vector3[centers.Length * (arcSegments + 1)];
            int index = 0;

            for (int i = 0; i < centers.Length; i++)
            {
                float start = (i - 1) * MathF.PI * 0.5f;
                for (int s = 0; s <= arcSegments; s++)
                {
                    float angle = start + (float)s / arcSegments * MathF.PI * 0.5f;
                    points[index++] = centers[i] + new Vector3(MathF.Cos(angle) * radius, 0f, MathF.Sin(angle) * radius);
                }
            }

            return points;
        }
    }
}
