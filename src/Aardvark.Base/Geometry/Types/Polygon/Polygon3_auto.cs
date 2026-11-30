using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Aardvark.Base
{
    // AUTO GENERATED CODE - DO NOT CHANGE!

    #region Polygon3fExtensions

    public static partial class Polygon3fExtensions
    {
        #region Conversions

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Polygon2f ToPolygon2f(this Polygon3f polygon, Func<V3f, V2f> point_copyFun)
            => new Polygon2f(polygon.GetPointArray(point_copyFun));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Polygon2f ToPolygon2f(
            this Polygon3f polygon, Func<V3f, int, V2f> point_index_copyFun
            )
            => new Polygon2f(polygon.GetPointArray(point_index_copyFun));

        #endregion

        #region Geometric Properties

        /// <summary>
        /// Computes the area as the length of the sum of  the simple
        /// triangulation cross-product normals.
        /// NOTE: This has been tested to be slightly faster and slightly more
        /// accurate than the computation via the 3d Newell normal
        /// (see Math.Tests/GeometryTests, rft 2013-05-04).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ComputeArea(this Polygon3f polygon)
            => 0.5f * polygon.ComputeDoubleAreaNormal().Length;

        /// <summary>
        /// Computes the normalized normal as the sum of  the simple
        /// triangulation cross-product normals.
        /// NOTE: This has been tested to be slightly faster and slightly more
        /// accurate than the computation via the 3d Newell normal
        /// (see Math.Tests/GeometryTests, rft 2013-05-04).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V3f ComputeNormal(this Polygon3f polygon)
            => polygon.ComputeDoubleAreaNormal().Normalized;

        /// <summary>
        /// The geometric center of a 3-dimensional, flat polygon. Returns
        /// zero for fewer than three points or zero projected signed area.
        /// </summary>
        public static V3f ComputeCentroid(this Polygon3f polygon)
        {
            var pc = polygon.PointCount;
            if (pc < 3) return V3f.Zero;

            var anchor = polygon[0];
            var e0 = polygon[1] - anchor;
            var normal = V3f.Zero;
            for (int i = 2; i < pc; i++)
            {
                var e1 = polygon[i] - anchor;
                normal += e0.Cross(e1);
                e0 = e1;
            }

            var ax = Fun.Abs(normal.X);
            var ay = Fun.Abs(normal.Y);
            var az = Fun.Abs(normal.Z);
            float area2;
            var centroidOffset = V3f.Zero;
            e0 = polygon[1] - anchor;

            if (ax >= ay && ax >= az)
            {
                area2 = normal.X;
                if (area2 == 0) return V3f.Zero;
                for (int i = 2; i < pc; i++)
                {
                    var e1 = polygon[i] - anchor;
                    var weight = e0.Y * e1.Z - e0.Z * e1.Y;
                    centroidOffset += (e0 + e1) * weight;
                    e0 = e1;
                }
            }
            else if (ay >= az)
            {
                area2 = normal.Y;
                if (area2 == 0) return V3f.Zero;
                for (int i = 2; i < pc; i++)
                {
                    var e1 = polygon[i] - anchor;
                    var weight = e0.Z * e1.X - e0.X * e1.Z;
                    centroidOffset += (e0 + e1) * weight;
                    e0 = e1;
                }
            }
            else
            {
                area2 = normal.Z;
                if (area2 == 0) return V3f.Zero;
                for (int i = 2; i < pc; i++)
                {
                    var e1 = polygon[i] - anchor;
                    var weight = e0.X * e1.Y - e0.Y * e1.X;
                    centroidOffset += (e0 + e1) * weight;
                    e0 = e1;
                }
            }

            return anchor + centroidOffset * (ConstantF.OneThird / area2);
        }

        /// <summary>
        /// Computes the normal with the length of twice the polygon area as
        /// the sum of  the simple triangulation cross-product normals.
        /// NOTE: This has been tested to be slightly faster and slightly more
        /// accurate than the computation via the 3d Newell normal
        /// (see Math.Tests/GeometryTests, rft 2013-05-04).
        /// </summary>
        public static V3f ComputeDoubleAreaNormal(this Polygon3f polygon)
        {
            var pc = polygon.PointCount;
            if (pc < 3) return V3f.Zero;
            V3f p0 = polygon[0];
            V3f e0 = polygon[1] - p0;
            V3f normal = V3f.Zero;
            for (int pi = 2; pi < pc; pi++)
            {
                var e1 = polygon[pi] - p0;
                normal += e0.Cross(e1);
                e0 = e1;
            }
            return normal;
        }

        /// <summary>
        /// Computes the supporting plane of the polygon via the vertex centroid
        /// and the sum of  the simple triangulation cross-product normals.
        /// NOTE: This has been tested to be slightly faster and slightly more
        /// accurate than the computation via the 3d Newell normal
        /// (see Math.Tests/GeometryTests, rft 2013-05-04).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Plane3f ComputePlane3f(this Polygon3f polygon)
            => new Plane3f(polygon.ComputeNormal(), polygon.ComputeVertexCentroid());

        /// <summary>
        /// Returns the plane through the first 3 points of the polygon.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Plane3f GetPlane3f(this Polygon3f polygon)
            => new Plane3f(polygon[0], polygon[1], polygon[2]);

        #endregion

        #region FormFactor

        /// <summary>
        /// Computes the oriented form factor to a point. For positive polygon areas,
        /// returns zero when horizon clipping leaves fewer than three vertices.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ComputeToPointFormFactor(
                this Polygon3f sourcePolygon, float polygonArea,
                V3f targetPoint, V3f targetNormal,
                float eps = 1e-4f)
        {
            return sourcePolygon.ComputeUnscaledFormFactor(
                                        targetPoint, targetNormal, eps)
                    / (ConstantF.PiTimesTwo * polygonArea);
        }

        /// <summary>
        /// Computes the oriented form factor from a point; returns zero when
        /// horizon clipping leaves fewer than three vertices.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ComputeFromPointFormFactor(
                this Polygon3f targetPolygon,
                V3f sourcePoint, V3f sourceNormal,
                float eps = 1e-4f)
        {
            return targetPolygon.ComputeUnscaledFormFactor(
                                        sourcePoint, sourceNormal, eps)
                    / ConstantF.PiTimesTwo;
        }

        /// <summary>
        /// Computes the oriented unscaled form factor after horizon clipping.
        /// Returns zero when the clipped contour has fewer than three vertices.
        /// </summary>
        public static float ComputeUnscaledFormFactor(
                this Polygon3f polygon,
                V3f p, V3f n,
                float eps = 1e-4f)
        {
            var vc = polygon.PointCount;

            V3f[] cpa = new V3f[vc + 1];

            var cc = 0;
            var pb = polygon[0] - p;
            var hb = Vec.Dot(pb, n); bool hbp = hb > eps, hbn = hb < -eps;
            if (hb >= -eps) cpa[cc++] = pb;
            var p0 = pb; var h0 = hb; var h0p = hbp; var h0n = hbn;
            for (int vi = 1; vi < vc; vi++)
            {
                var p1 = polygon[vi] - p; var h1 = Vec.Dot(p1, n);
                bool h1p = h1 > eps, h1n = h1 < -eps;
                if (h0p && h1n || h0n && h1p)
                    cpa[cc++] = p0 + (p1 - p0) * (h0 / (h0 - h1));
                if (h1 >= -eps) cpa[cc++] = p1;
                p0 = p1; h0 = h1; h0p = h1p; h0n = h1n;
            }
            if (h0p && hbn || h0n && hbp)
                cpa[cc++] = p0 + (pb - p0) * (h0 / (h0 - hb));

            if (cc < 3) return 0;

            var cpr = cpa.Map(cc, v => v.Length);

            var cv = Vec.Cross(cpa[0], cpa[cc - 1]);
            float ff = Vec.Dot(n, cv)
                        * Fun.AcosClamped(Vec.Dot(cpa[0], cpa[cc - 1])
                                    / (cpr[0] * cpr[cc - 1]))
                        / cv.Length;

            for (int ci = 0; ci < cc - 1; ci++)
            {
                cv = Vec.Cross(cpa[ci + 1], cpa[ci]);
                ff += Vec.Dot(n, cv)
                       * Fun.AcosClamped(Vec.Dot(cpa[ci + 1], cpa[ci])
                                    / (cpr[ci + 1] * cpr[ci]))
                        / cv.Length;
            }
            return ff;
        }

        #endregion

        #region Shape Analysis

        /// <summary>
        /// Enumerates all pairs of coincident vertices (as pairs of vertex indices).
        /// </summary>
        public static IEnumerable<(int, int)> GetCoincidentPoints(
                this Polygon3f polygon, float toleranceAbsolute)
        {
            if (toleranceAbsolute < 0) throw new ArgumentOutOfRangeException();
            var pc = polygon.PointCount;
            for (int pi = 0; pi < pc; pi++)
            {
                for (int pj = pi + 1; pj < pc; pj++)
                {
                    if (polygon[pi].ApproximateEquals(polygon[pj], toleranceAbsolute))
                        yield return (pi, pj);
                }
            }
        }

        /// <summary>
        /// Returns true if at least two vertices are coincident.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool HasCoincidentPoints(
                this Polygon3f polygon, float toleranceAbsolute)
        {
            return GetCoincidentPoints(polygon, toleranceAbsolute).Any();
        }

        /// <summary>
        /// Enumerates all pairs of edges that intersect (as pairs of edge indices).
        /// </summary>
        public static IEnumerable<(int, int)> GetSelfIntersections(
                this Polygon3f polygon, float toleranceAbsolute)
        {
            if (toleranceAbsolute < 0) throw new ArgumentOutOfRangeException();
            var pc = polygon.PointCount;
            var la = polygon.GetEdgeLineArray();
            for (int i = 0; i < pc; i++)
            {
                int jmax = (i > 0) ? pc : pc - 1;
                for (int j = i + 2; j < jmax; j++)
                {
                    if (la[i].Intersects(la[j], toleranceAbsolute)) yield return (i, j);
                }
            }
        }

        /// <summary>
        /// Returns true if at least two edges intersect.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsSelfIntersecting(
                this Polygon3f self, float toleranceAbsolute = 1e-5f)
        {
            return GetSelfIntersections(self, toleranceAbsolute).Any();
        }

        /// <summary>
        /// Enumerates all vertex indexes at which
        /// both outgoing edges meet at an angle that
        /// is less than the given threshold.
        /// </summary>
        public static IEnumerable<int> GetSpikes(
                this Polygon3f self, float toleranceInDegrees = 0.1f)
        {
            if (toleranceInDegrees < 0) throw new ArgumentOutOfRangeException();
            var threshold = Conversion.RadiansFromDegrees(toleranceInDegrees).Cos();
            var edges = self.GetEdgeArray();
            edges.Apply(e => e.Normalized);
            var ec = edges.Length;
            if (Vec.Dot(-edges[ec - 1], edges[0]) > threshold) yield return 0;
            for (int i = 1; i < ec; i++)
            {
                if (Vec.Dot(-edges[i - 1], edges[i]) > threshold) yield return i;
            }
        }

        /// <summary>
        /// Returns true if at least one vertex
        /// both outgoing edges meet at an angle that
        /// is less than the given threshold.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool HasSpikes(
                this Polygon3f self, float toleranceInDegrees = 0.1f)
        {
            return GetSpikes(self, toleranceInDegrees).Any();
        }

        #endregion
    }

    #endregion

    #region IndexPolygon3fExtensions

    public static partial class IndexPolygon3fExtensions
    {
        #region Conversions

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Polygon2f ToPolygon3f(this IndexPolygon3f polygon, V2f[] pointArray)
            => new Polygon2f(polygon.GetPointArray(pointArray));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Polygon2f ToPolygon3f(this IndexPolygon3f polygon, List<V2f> pointList)
            => new Polygon2f(polygon.GetPointArray(pointList));

        #endregion
    }

    #endregion

    #region Polygon3dExtensions

    public static partial class Polygon3dExtensions
    {
        #region Conversions

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Polygon2d ToPolygon2d(this Polygon3d polygon, Func<V3d, V2d> point_copyFun)
            => new Polygon2d(polygon.GetPointArray(point_copyFun));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Polygon2d ToPolygon2d(
            this Polygon3d polygon, Func<V3d, int, V2d> point_index_copyFun
            )
            => new Polygon2d(polygon.GetPointArray(point_index_copyFun));

        #endregion

        #region Geometric Properties

        /// <summary>
        /// Computes the area as the length of the sum of  the simple
        /// triangulation cross-product normals.
        /// NOTE: This has been tested to be slightly faster and slightly more
        /// accurate than the computation via the 3d Newell normal
        /// (see Math.Tests/GeometryTests, rft 2013-05-04).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double ComputeArea(this Polygon3d polygon)
            => 0.5 * polygon.ComputeDoubleAreaNormal().Length;

        /// <summary>
        /// Computes the normalized normal as the sum of  the simple
        /// triangulation cross-product normals.
        /// NOTE: This has been tested to be slightly faster and slightly more
        /// accurate than the computation via the 3d Newell normal
        /// (see Math.Tests/GeometryTests, rft 2013-05-04).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V3d ComputeNormal(this Polygon3d polygon)
            => polygon.ComputeDoubleAreaNormal().Normalized;

        /// <summary>
        /// The geometric center of a 3-dimensional, flat polygon. Returns
        /// zero for fewer than three points or zero projected signed area.
        /// </summary>
        public static V3d ComputeCentroid(this Polygon3d polygon)
        {
            var pc = polygon.PointCount;
            if (pc < 3) return V3d.Zero;

            var anchor = polygon[0];
            var e0 = polygon[1] - anchor;
            var normal = V3d.Zero;
            for (int i = 2; i < pc; i++)
            {
                var e1 = polygon[i] - anchor;
                normal += e0.Cross(e1);
                e0 = e1;
            }

            var ax = Fun.Abs(normal.X);
            var ay = Fun.Abs(normal.Y);
            var az = Fun.Abs(normal.Z);
            double area2;
            var centroidOffset = V3d.Zero;
            e0 = polygon[1] - anchor;

            if (ax >= ay && ax >= az)
            {
                area2 = normal.X;
                if (area2 == 0) return V3d.Zero;
                for (int i = 2; i < pc; i++)
                {
                    var e1 = polygon[i] - anchor;
                    var weight = e0.Y * e1.Z - e0.Z * e1.Y;
                    centroidOffset += (e0 + e1) * weight;
                    e0 = e1;
                }
            }
            else if (ay >= az)
            {
                area2 = normal.Y;
                if (area2 == 0) return V3d.Zero;
                for (int i = 2; i < pc; i++)
                {
                    var e1 = polygon[i] - anchor;
                    var weight = e0.Z * e1.X - e0.X * e1.Z;
                    centroidOffset += (e0 + e1) * weight;
                    e0 = e1;
                }
            }
            else
            {
                area2 = normal.Z;
                if (area2 == 0) return V3d.Zero;
                for (int i = 2; i < pc; i++)
                {
                    var e1 = polygon[i] - anchor;
                    var weight = e0.X * e1.Y - e0.Y * e1.X;
                    centroidOffset += (e0 + e1) * weight;
                    e0 = e1;
                }
            }

            return anchor + centroidOffset * (Constant.OneThird / area2);
        }

        /// <summary>
        /// Computes the normal with the length of twice the polygon area as
        /// the sum of  the simple triangulation cross-product normals.
        /// NOTE: This has been tested to be slightly faster and slightly more
        /// accurate than the computation via the 3d Newell normal
        /// (see Math.Tests/GeometryTests, rft 2013-05-04).
        /// </summary>
        public static V3d ComputeDoubleAreaNormal(this Polygon3d polygon)
        {
            var pc = polygon.PointCount;
            if (pc < 3) return V3d.Zero;
            V3d p0 = polygon[0];
            V3d e0 = polygon[1] - p0;
            V3d normal = V3d.Zero;
            for (int pi = 2; pi < pc; pi++)
            {
                var e1 = polygon[pi] - p0;
                normal += e0.Cross(e1);
                e0 = e1;
            }
            return normal;
        }

        /// <summary>
        /// Computes the supporting plane of the polygon via the vertex centroid
        /// and the sum of  the simple triangulation cross-product normals.
        /// NOTE: This has been tested to be slightly faster and slightly more
        /// accurate than the computation via the 3d Newell normal
        /// (see Math.Tests/GeometryTests, rft 2013-05-04).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Plane3d ComputePlane3d(this Polygon3d polygon)
            => new Plane3d(polygon.ComputeNormal(), polygon.ComputeVertexCentroid());

        /// <summary>
        /// Returns the plane through the first 3 points of the polygon.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Plane3d GetPlane3d(this Polygon3d polygon)
            => new Plane3d(polygon[0], polygon[1], polygon[2]);

        #endregion

        #region FormFactor

        /// <summary>
        /// Computes the oriented form factor to a point. For positive polygon areas,
        /// returns zero when horizon clipping leaves fewer than three vertices.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double ComputeToPointFormFactor(
                this Polygon3d sourcePolygon, double polygonArea,
                V3d targetPoint, V3d targetNormal,
                double eps = 1e-6)
        {
            return sourcePolygon.ComputeUnscaledFormFactor(
                                        targetPoint, targetNormal, eps)
                    / (Constant.PiTimesTwo * polygonArea);
        }

        /// <summary>
        /// Computes the oriented form factor from a point; returns zero when
        /// horizon clipping leaves fewer than three vertices.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double ComputeFromPointFormFactor(
                this Polygon3d targetPolygon,
                V3d sourcePoint, V3d sourceNormal,
                double eps = 1e-6)
        {
            return targetPolygon.ComputeUnscaledFormFactor(
                                        sourcePoint, sourceNormal, eps)
                    / Constant.PiTimesTwo;
        }

        /// <summary>
        /// Computes the oriented unscaled form factor after horizon clipping.
        /// Returns zero when the clipped contour has fewer than three vertices.
        /// </summary>
        public static double ComputeUnscaledFormFactor(
                this Polygon3d polygon,
                V3d p, V3d n,
                double eps = 1e-6)
        {
            var vc = polygon.PointCount;

            V3d[] cpa = new V3d[vc + 1];

            var cc = 0;
            var pb = polygon[0] - p;
            var hb = Vec.Dot(pb, n); bool hbp = hb > eps, hbn = hb < -eps;
            if (hb >= -eps) cpa[cc++] = pb;
            var p0 = pb; var h0 = hb; var h0p = hbp; var h0n = hbn;
            for (int vi = 1; vi < vc; vi++)
            {
                var p1 = polygon[vi] - p; var h1 = Vec.Dot(p1, n);
                bool h1p = h1 > eps, h1n = h1 < -eps;
                if (h0p && h1n || h0n && h1p)
                    cpa[cc++] = p0 + (p1 - p0) * (h0 / (h0 - h1));
                if (h1 >= -eps) cpa[cc++] = p1;
                p0 = p1; h0 = h1; h0p = h1p; h0n = h1n;
            }
            if (h0p && hbn || h0n && hbp)
                cpa[cc++] = p0 + (pb - p0) * (h0 / (h0 - hb));

            if (cc < 3) return 0;

            var cpr = cpa.Map(cc, v => v.Length);

            var cv = Vec.Cross(cpa[0], cpa[cc - 1]);
            double ff = Vec.Dot(n, cv)
                        * Fun.AcosClamped(Vec.Dot(cpa[0], cpa[cc - 1])
                                    / (cpr[0] * cpr[cc - 1]))
                        / cv.Length;

            for (int ci = 0; ci < cc - 1; ci++)
            {
                cv = Vec.Cross(cpa[ci + 1], cpa[ci]);
                ff += Vec.Dot(n, cv)
                       * Fun.AcosClamped(Vec.Dot(cpa[ci + 1], cpa[ci])
                                    / (cpr[ci + 1] * cpr[ci]))
                        / cv.Length;
            }
            return ff;
        }

        #endregion

        #region Shape Analysis

        /// <summary>
        /// Enumerates all pairs of coincident vertices (as pairs of vertex indices).
        /// </summary>
        public static IEnumerable<(int, int)> GetCoincidentPoints(
                this Polygon3d polygon, double toleranceAbsolute)
        {
            if (toleranceAbsolute < 0) throw new ArgumentOutOfRangeException();
            var pc = polygon.PointCount;
            for (int pi = 0; pi < pc; pi++)
            {
                for (int pj = pi + 1; pj < pc; pj++)
                {
                    if (polygon[pi].ApproximateEquals(polygon[pj], toleranceAbsolute))
                        yield return (pi, pj);
                }
            }
        }

        /// <summary>
        /// Returns true if at least two vertices are coincident.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool HasCoincidentPoints(
                this Polygon3d polygon, double toleranceAbsolute)
        {
            return GetCoincidentPoints(polygon, toleranceAbsolute).Any();
        }

        /// <summary>
        /// Enumerates all pairs of edges that intersect (as pairs of edge indices).
        /// </summary>
        public static IEnumerable<(int, int)> GetSelfIntersections(
                this Polygon3d polygon, double toleranceAbsolute)
        {
            if (toleranceAbsolute < 0) throw new ArgumentOutOfRangeException();
            var pc = polygon.PointCount;
            var la = polygon.GetEdgeLineArray();
            for (int i = 0; i < pc; i++)
            {
                int jmax = (i > 0) ? pc : pc - 1;
                for (int j = i + 2; j < jmax; j++)
                {
                    if (la[i].Intersects(la[j], toleranceAbsolute)) yield return (i, j);
                }
            }
        }

        /// <summary>
        /// Returns true if at least two edges intersect.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsSelfIntersecting(
                this Polygon3d self, double toleranceAbsolute = 1e-10)
        {
            return GetSelfIntersections(self, toleranceAbsolute).Any();
        }

        /// <summary>
        /// Enumerates all vertex indexes at which
        /// both outgoing edges meet at an angle that
        /// is less than the given threshold.
        /// </summary>
        public static IEnumerable<int> GetSpikes(
                this Polygon3d self, double toleranceInDegrees = 0.1)
        {
            if (toleranceInDegrees < 0) throw new ArgumentOutOfRangeException();
            var threshold = Conversion.RadiansFromDegrees(toleranceInDegrees).Cos();
            var edges = self.GetEdgeArray();
            edges.Apply(e => e.Normalized);
            var ec = edges.Length;
            if (Vec.Dot(-edges[ec - 1], edges[0]) > threshold) yield return 0;
            for (int i = 1; i < ec; i++)
            {
                if (Vec.Dot(-edges[i - 1], edges[i]) > threshold) yield return i;
            }
        }

        /// <summary>
        /// Returns true if at least one vertex
        /// both outgoing edges meet at an angle that
        /// is less than the given threshold.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool HasSpikes(
                this Polygon3d self, double toleranceInDegrees = 0.1)
        {
            return GetSpikes(self, toleranceInDegrees).Any();
        }

        #endregion
    }

    #endregion

    #region IndexPolygon3dExtensions

    public static partial class IndexPolygon3dExtensions
    {
        #region Conversions

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Polygon2d ToPolygon3d(this IndexPolygon3d polygon, V2d[] pointArray)
            => new Polygon2d(polygon.GetPointArray(pointArray));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Polygon2d ToPolygon3d(this IndexPolygon3d polygon, List<V2d> pointList)
            => new Polygon2d(polygon.GetPointArray(pointList));

        #endregion
    }

    #endregion

}
