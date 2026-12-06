using Aardvark.Base.Sorting;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;

namespace Aardvark.Base
{
    // AUTO GENERATED CODE - DO NOT CHANGE!

    public static partial class GeometryFun
    {
        #region Bresenham

        /// <summary>
        /// Iterates along Bresenham Discrete Line Raster from P0 to P1. 
        /// Yields each integer position V2i.
        /// </summary>
        public static IEnumerable<V2i> BresenhamLineIterator(V2i p0, V2i p1)
        {
            int x0 = p0.X, y0 = p0.Y, x1 = p1.X, y1 = p1.Y;
            int dx, dy;
            int incx, incy;
            int balance;

            if (x1 >= x0)
            {
                dx = x1 - x0;
                incx = 1;
            }
            else
            {
                dx = x0 - x1;
                incx = -1;
            }

            if (y1 >= y0)
            {
                dy = y1 - y0;
                incy = 1;
            }
            else
            {
                dy = y0 - y1;
                incy = -1;
            }

            if (dx >= dy)
            {
                dy <<= 1;
                balance = dy - dx;
                dx <<= 1;

                while (x0 != x1)
                {
                    yield return new V2i(x0, y0);
                    if (balance >= 0)
                    {
                        y0 += incy;
                        balance -= dx;
                    }
                    balance += dy;
                    x0 += incx;
                }

                yield return new V2i(x0, y0);
            }
            else
            {
                dx <<= 1;
                balance = dx - dy;
                dy <<= 1;

                while (y0 != y1)
                {
                    yield return new V2i(x0, y0);
                    if (balance >= 0)
                    {
                        x0 += incx;
                        balance -= dy;
                    }
                    balance += dx;
                    y0 += incy;
                }

                yield return new V2i(x0, y0);
            }
        }

        /// <summary>
        /// Iterates along Bresenham discrete line raster from p0 to p1. 
        /// Yields each integer position V2l.
        /// </summary>
        public static IEnumerable<V2l> BresenhamLineIterator(V2l p0, V2l p1)
        {
            long x0 = p0.X, y0 = p0.Y, x1 = p1.X, y1 = p1.Y;
            long dx, dy;
            long incx, incy;
            long balance;

            if (x1 >= x0)
            {
                dx = x1 - x0;
                incx = 1;
            }
            else
            {
                dx = x0 - x1;
                incx = -1;
            }

            if (y1 >= y0)
            {
                dy = y1 - y0;
                incy = 1;
            }
            else
            {
                dy = y0 - y1;
                incy = -1;
            }

            if (dx >= dy)
            {
                dy <<= 1;
                balance = dy - dx;
                dx <<= 1;

                while (x0 != x1)
                {
                    yield return new V2l(x0, y0);
                    if (balance >= 0)
                    {
                        y0 += incy;
                        balance -= dx;
                    }
                    balance += dy;
                    x0 += incx;
                }

                yield return new V2l(x0, y0);
            }
            else
            {
                dx <<= 1;
                balance = dx - dy;
                dy <<= 1;

                while (y0 != y1)
                {
                    yield return new V2l(x0, y0);
                    if (balance >= 0)
                    {
                        x0 += incx;
                        balance -= dy;
                    }
                    balance += dx;
                    y0 += incy;
                }

                yield return new V2l(x0, y0);
            }
        }

        #endregion

        //# foreach (var isDouble in new[] { false, true }) {
        //#   var rtype = isDouble ? "double" : "float";
        //#   var tc = isDouble ? "d" : "f";
        //#   var v2t = "V2" + tc;
        //#   var v3t = "V3" + tc;
        //#   var box2t = "Box2" + tc;
        //#   var line2t = "Line2" + tc;
        //#   var box3t = "Box3" + tc;
        //#   var triangle2t = "Triangle2" + tc;
        //#   var zerodotone = isDouble ? "0.1" : "0.1f";
        //#   var onedotone = isDouble ? "1.1" : "1.1f";
        //#   var ipolygon2t = "IndexPolygon2" + tc;
        #region Convex Hull in 2D (__rtype__)

        /// <summary>
        /// Returns those indices of the supplied index array to the supplied
        /// points set that constitute the convex hull. The returned indices
        /// enumerate the convex hull in counter-clockwise fashion.
        /// Implemented via Andrew's monotone chain 2d convex hull algorithm.
        /// </summary>
        public static __ipolygon2t__ ConvexHullIndexPolygon(
                this int[] indexArray, __v2t__[] pointArray)
        {
            var sortedIndex = indexArray.Copy();
            sortedIndex.PermutationQuickSort(pointArray, Vec.LexicalCompare);
            return ConvexHullIndexPolygonOfSortedIndexArray(sortedIndex, pointArray);
        }

        /// <summary>
        /// Returns the indices of the points of the supplied point set that
        /// constitute the convex hull. The returned indices enumerate the
        /// convex hull in counter-clockwise fashion. Implemented via Andrew's
        /// monotone chain 2d convex hull algorithm.
        /// </summary>
        public static __ipolygon2t__ ConvexHullIndexPolygon(this __v2t__[] pointArray, int pointCount = 0)
        {
            if (pointCount == 0) pointCount = pointArray.Length;
            var sortedIndex = new int[pointCount].SetByIndex(i => i);
            sortedIndex.PermutationQuickSort(pointArray, Vec.LexicalCompare);
            return ConvexHullIndexPolygonOfSortedIndexArray(sortedIndex, pointArray);
        }

        private static __ipolygon2t__ ConvexHullIndexPolygonOfSortedIndexArray(int[] idx, __v2t__[] p)
        {
            // Copyright 2001, softSurfer (www.softsurfer.com)
            // This code may be freely used and modified for any purpose
            // providing that this copyright notice is included with it.
            // SoftSurfer makes no warranty for this code, and cannot be held
            // liable for any real or imagined damage resulting from its use.
            // Users of this code must verify correctness for their application.

            int n = idx.Length;
            var hull = new int[n + 1];
            // the output array hull[] will be used as the stack
            int bot = 0, top = -1;  // indices for bottom and top of the stack
            int i;                // array scan index

            // Get the indices of points with min x-coord and min|max y-coord
            int minmin = 0, minmax;
            __rtype__ xmin = p[idx[0]].X;
            for (i = 1; i < n; i++)
                if (p[idx[i]].X != xmin) break;
            minmax = i - 1;
            if (minmax == n - 1)
            {       // degenerate case: all x-coords == xmin
                hull[++top] = idx[minmin];
                if (p[idx[minmax]].Y != p[idx[minmin]].Y) // a nontrivial segment
                    hull[++top] = idx[minmax];
                return new __ipolygon2t__(hull, 0, top + 1, p);
            }

            // get the indices of points with max x-coord and min|max y-coord
            int maxmin, maxmax = n - 1;
            __rtype__ xmax = p[idx[maxmax]].X;
            for (i = n - 2; i >= 0; i--)
                if (p[idx[i]].X != xmax) break;
            maxmin = i + 1;

            // compute the lower hull on the stack hull
            hull[++top] = idx[minmin]; // push minmin point onto stack
            i = minmax;
            var pimaxmin = p[idx[maxmin]];
            var phtop = p[hull[top]];
            while (++i <= maxmin)
            {
                int ii = idx[i]; var pii = p[ii];
                // ignore points above or on line p[idx[minmin], p[idx[maxmin]]
                if (pii.PosLeftOfLineValue(phtop, pimaxmin) >= 0 && i < maxmin) continue;
                while (top > 0)         // at least 2 points on the stack
                {
                    // test if p[ii] is left of the line at the stack top
                    if (pii.PosLeftOfLineValue(p[hull[top - 1]], p[hull[top]]) > 0)
                        break;          // p[ii] is a new hull vertex
                    top--;              // pop top point off stack
                }
                hull[++top] = ii;       // push p[ii] onto stack
                phtop = pii;
            }

            // compute the upper hull on the stack hull above the bottom hull
            if (maxmax != maxmin)      // if distinct xmax points
                hull[++top] = idx[maxmax]; // push maxmax point onto stack
            bot = top;                  // the bottom point of the upper hull stack
            i = maxmin;
            var piminmax = p[idx[minmax]];
            phtop = p[hull[top]];
            while (--i >= minmax)
            {
                int ii = idx[i]; var pii = p[ii];
                // ignore points below the line p[idx[maxmax]], p[idx[minmax]]
                if (pii.PosLeftOfLineValue(phtop, piminmax) >= 0 && i > minmax) continue;
                while (top > bot)       // at least 2 points on the upper stack
                {
                    // test if p[ii] is left of the line at the stack top
                    if (pii.PosLeftOfLineValue(p[hull[top - 1]], p[hull[top]]) > 0)
                        break;          // p[ii] is a new hull vertex
                    top--;              // pop top point off stack
                }
                hull[++top] = ii;       // push p[ii] onto stack
                phtop = pii;
            }
            if (minmax != minmin)
                ++top;

            return new __ipolygon2t__(hull, 0, top, p);
        }

        #endregion

        #region Ramer–Douglas–Peucker (__rtype__)

        /// <summary>
        /// Returns the strictly increasing source indices of a polyline simplified
        /// with the Ramer-Douglas-Peucker algorithm. Endpoints are retained and a
        /// point whose distance is equal to <paramref name="epsilon"/> is within
        /// tolerance. Farthest-point ties select the first source index.
        /// </summary>
        /// <param name="polyline">The source polyline.</param>
        /// <param name="epsilon">A non-negative distance tolerance. Positive infinity is allowed.</param>
        /// <returns>The retained source indices, or an empty array for an empty polyline.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="polyline"/> is <c>null</c>.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="epsilon"/> is negative or NaN.</exception>
        public static int[] Simplify(this __v2t__[] polyline, __rtype__ epsilon)
        {
            if (polyline == null) throw new ArgumentNullException(nameof(polyline));
            if (epsilon < 0 || __rtype__.IsNaN(epsilon))
                throw new ArgumentOutOfRangeException(nameof(epsilon), "Epsilon must be non-negative and not NaN.");

            int count = polyline.Length;
            if (count == 0) return Array.Empty<int>();
            if (count == 1) return new[] { 0 };
            if (count == 2) return new[] { 0, 1 };

            int last = count - 1;
            int rootSplit = SimplifyFarthestPoint(polyline, 0, last, out __rtype__ rootDistance);
            if (rootDistance <= epsilon) return new[] { 0, last };

            long[] segments = null;
            int[] selected = null;
            try
            {
                segments = ArrayPool<long>.Shared.Rent(count);
                selected = ArrayPool<int>.Shared.Rent(count);
                int segmentCount = 0;
                int selectedCount = 0;

                segments[segmentCount++] = ((long)rootSplit << 32) | (uint)last;
                segments[segmentCount++] = (uint)rootSplit;

                while (segmentCount > 0)
                {
                    long segment = segments[--segmentCount];
                    int indexFirst = (int)(segment >> 32);
                    int indexLast = (int)segment;

                    if (indexLast == indexFirst + 1)
                    {
                        selected[selectedCount++] = indexFirst;
                        continue;
                    }

                    int indexMax = SimplifyFarthestPoint(polyline, indexFirst, indexLast, out __rtype__ distanceMax);
                    if (distanceMax > epsilon)
                    {
                        segments[segmentCount++] = ((long)indexMax << 32) | (uint)indexLast;
                        segments[segmentCount++] = ((long)indexFirst << 32) | (uint)indexMax;
                    }
                    else
                    {
                        selected[selectedCount++] = indexFirst;
                    }
                }

                var result = new int[selectedCount + 1];
                Array.Copy(selected, result, selectedCount);
                result[selectedCount] = last;
                return result;
            }
            finally
            {
                if (selected != null) ArrayPool<int>.Shared.Return(selected);
                if (segments != null) ArrayPool<long>.Shared.Return(segments);
            }
        }

        private static int SimplifyFarthestPoint(
            __v2t__[] polyline, int indexFirst, int indexLast, out __rtype__ distanceMax)
        {
            var line = new __line2t__(polyline[indexFirst], polyline[indexLast]);
            distanceMax = 0;
            int indexMax = indexFirst;
            for (int i = indexFirst + 1; i < indexLast; i++)
            {
                __rtype__ distance = line.GetDistanceToLine(polyline[i]);
                if (distance > distanceMax)
                {
                    distanceMax = distance;
                    indexMax = i;
                }
            }
            return indexMax;
        }

        #endregion

        #region Delaunay Triangulation O(n^2/3) (__rtype__)

        /// <summary>
        /// Compute the Delaunay triangulation of the supplied x-sorted point
        /// array in the XY-plane and return a triangle index array with
        /// counter-clockwise triangles.
        /// </summary>
        public static int[] TriangulateXY(this __v3t__[] xSortedPoints)
        {
            int vc = xSortedPoints.Length;
            __v2t__[] pxy = new __v2t__[vc + 4].SetByIndexLong(0, vc, i => xSortedPoints[i].XY);
            return Triangulate2d(pxy);
        }

        /// <summary>
        /// Compute the Delaunay triangulation of the supplied x-sorted point
        /// array and return a triangle index array with counter-clockwise
        /// triangles.
        /// </summary>
        public static int[] Triangulate(this __v2t__[] xSortedPoints)
        {
            int vc = xSortedPoints.Length;
            __v2t__[] pxy = new __v2t__[vc + 4].SetByIndexLong(0, vc, i => xSortedPoints[i]);
            return Triangulate2d(pxy);
        }

        /// <summary>
        /// Internal wrapper around the Delaunay triangulation that constructs
        /// the triangle index array.
        /// </summary>
        private static int[] Triangulate2d(__v2t__[] pa)
        {
            Triangulate2d(pa, out Triangle1i[] tri, out int tc);
            var ia = new int[3 * tc];
            for (int ti = 0, i = 0; ti < tc; ti++)
            {
                var tr = tri[ti];
                ia[i++] = tr.I0; ia[i++] = tr.I1; ia[i++] = tr.I2;
            }
            return ia;
        }

        /// <summary>
        /// Compute the Delaunay triangluation of the supplied points. Note that
        /// the supplied point array must be by 3 larger than the actual number of
        /// points.
        /// </summary>
        private static void Triangulate2d(__v2t__[] pa,
            out Triangle1i[] ta, out int triangleCount)
        {
            int vc = pa.Length - 4;
            int tcMax = 2 * vc + 2; // sharp upper bound with no degenerates
            int ecMax = 6 * vc - 3; // sharp bound: last step replaces all tris

            ta = new Triangle1i[tcMax];
            var ra = new __rtype__[tcMax];
            var ca = new __v2t__[tcMax];
            var ea = new Line1i[ecMax];

            // -------------------------------------- set up the supertriangle
            ta[0] = new Triangle1i(vc, vc + 2, vc + 1);
            ra[0] = -1;
            ta[1] = new Triangle1i(vc, vc + 3, vc + 2);
            ra[1] = -1;
            int tc = 2, cc = 0; // triangle count, complete count

            // ------------- superquad vertices at the end of vertex array
            var box = new __box2t__(pa.Take(vc)).EnlargedBy(__zerodotone__);
            __v2t__ center = box.Center, size = box.Size;
            pa[vc + 0] = box.Min;
            pa[vc + 1] = new __v2t__(box.Min.X, box.Max.Y);
            pa[vc + 2] = box.Max;
            pa[vc + 3] = new __v2t__(box.Max.X, box.Min.Y); 

            // ------------------------------ include the points one at a time
            for (int i = 0; i < vc; i++)
            {
                __v2t__ p = pa[i];
                int ec = 0;
                /*
                   if the point lies inside the circumcircle then the triangle
                   is removed and its edges are added to the edge array
                */
                for (int ti = cc; ti < tc; ti++)
                {
                    var tr = ta[ti];
                    __rtype__ r2 = ra[ti];
                    if (r2 < 0)
                    {
                        __triangle2t__.ComputeCircumCircleSquared(
                                pa[tr.I0], pa[tr.I1], pa[tr.I2],
                                out center, out r2);
                        ra[ti] = r2; ca[ti] = center;
                    }
                    else
                        center = ca[ti];

                    // ---------------- include this if points are sorted by X
                    if (center.X < p.X && (p.X - center.X).Square() > r2)
                    {
                        Fun.Swap(ref ta[ti], ref ta[cc]);
                        ra[ti] = ra[cc]; ca[ti] = ca[cc];
                        ++cc; continue;
                    }
                    if (Vec.DistanceSquared(p, center) <= r2)
                    {
                        int nec = ec + 3;
                        if (nec >= ecMax)
                        {
                            ecMax = Fun.Max(nec, (int)(__onedotone__ * (__rtype__)ecMax));
                            Array.Resize(ref ea, ecMax);
                        }
                        ea[ec] = tr.Line01; ea[ec + 1] = tr.Line12; ea[ec + 2] = tr.Line20;
                        --tc; ec = nec;
                        ta[ti] = ta[tc]; ra[ti] = ra[tc]; ca[ti] = ca[tc];
                        --ti;
                    }
                }

                // ---------------------------------------- tag multiple edges
                for (int ei = 0; ei < ec - 1; ei++)
                    for (int ej = ei + 1; ej < ec; ej++)
                        if (ea[ei].I0 == ea[ej].I1 && ea[ei].I1 == ea[ej].I0)
                        {
                            ea[ei] = Line1i.Invalid; ea[ej] = Line1i.Invalid;
                        }

                // ------------------ form new triangles for the current point
                for (int ei = 0; ei < ec; ei++)
                {
                    var e = ea[ei];
                    if (e.I0 < 0 || e.I1 < 0) continue; // skip tagged edges
                    if (tc >= tcMax) // necessary for degenerate cases
                    {
                        tcMax = Fun.Max(tcMax + 1, (int)(1.1 * (__rtype__)tcMax));
                        Array.Resize(ref ta, tcMax);
                        Array.Resize(ref ra, tcMax);
                        Array.Resize(ref ca, tcMax);
                    }
                    ta[tc] = new Triangle1i(e.I0, e.I1, i);
                    ra[tc++] = -1;
                }
            }

            // ------------------ remove triangles with supertriangle vertices
            for (int ti = 0; ti < tc; ti++)
                if (ta[ti].I0 >= vc || ta[ti].I1 >= vc || ta[ti].I2 >= vc)
                    ta[ti--] = ta[--tc];

            triangleCount = tc;
        }

        #endregion

        #region Box containing Percentile of points (__rtype__)

        /// <summary>
        /// Compute a box containing approximately the supplied percentile
        /// of points, by performing a separate sorting operation on each
        /// coordinate. A percentile of one uses the full coordinate ranges
        /// for nonempty inputs.
        /// </summary>
        public static __box3t__ ComputeBoxContaining(
                this IEnumerable<__v3t__> points, __rtype__ percentile)
        {
            if (percentile < 0 || percentile > 1) throw new ArgumentOutOfRangeException();
            var pa = points.ToArray();
            long offset = (long)(pa.Length * percentile) / 2;
            long mid = pa.Length / 2;
            long lo = mid - offset, hi = Fun.Min(mid + offset, pa.LongLength - 1);

            var xa = pa.Map(v => v.X); xa.QuickSortAscending();
            var ya = pa.Map(v => v.Y); ya.QuickSortAscending();
            var za = pa.Map(v => v.Z); za.QuickSortAscending();

            return new __box3t__(new __v3t__(xa[lo], ya[lo], za[lo]),
                             new __v3t__(xa[hi], ya[hi], za[hi]));
        }

        #endregion

        //# }
    }
}
