using System;

namespace Game.Collections
{
    /// <summary>Stable O(n log n) sort for the market table: rows with equal profit keep their order.</summary>
    public static class MergeSort
    {
        // Sorts small parts, then joins them into bigger sorted parts
        public static void Sort<T>(T[] items, int count, T[] scratch, Comparison<T> compare)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            if (compare == null) throw new ArgumentNullException(nameof(compare));
            if (scratch == null || scratch.Length < count) throw new ArgumentException("Scratch is too small.", nameof(scratch));

            // Size of the sorted parts: 1, 2, 4, 8...
            for (int width = 1; width < count; width *= 2)
            {
                for (int lo = 0; lo < count; lo += width * 2)
                {
                    int mid = Math.Min(lo + width, count);
                    int hi = Math.Min(lo + width * 2, count);
                    int a = lo, b = mid;
                    // Take the smaller item from the left or the right part
                    for (int k = lo; k < hi; k++)
                        scratch[k] = a < mid && (b >= hi || compare(items[a], items[b]) <= 0) ? items[a++] : items[b++];
                }
                Array.Copy(scratch, items, count);
            }
        }
    }
}
