using System;
using System.Numerics;
using System.Reflection;
using System.Runtime.Versioning;
using Aardvark.Base;
using NUnit.Framework;

namespace Aardvark.Tests.Geometry
{
    [TestFixture]
    public class PolygonConvexityTests
    {
        private sealed class Api
        {
            public readonly bool Single;
            public readonly string Name;
            private readonly Type vectorType, windingType;
            private readonly ConstructorInfo vector, polygon;
            private readonly MethodInfo convex, concave, winding;
            private readonly PropertyInfo count;
            public Api(string target, bool single)
            {
                Single = single; Name = target + (single ? "/float" : "/double");
                string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "..", target, "Aardvark.Base.dll"));
                Assert.That(System.IO.File.Exists(path), Is.True, path);
                var assembly = Assembly.LoadFile(path);
                Assert.That(assembly.Location, Is.EqualTo(path));
                Assert.That(assembly.GetCustomAttribute<TargetFrameworkAttribute>().FrameworkName,
                    Is.EqualTo(target == "net10.0" ? ".NETCoreApp,Version=v10.0" : ".NETStandard,Version=v2.0"));
                vectorType = assembly.GetType("Aardvark.Base.V2" + (single ? "f" : "d"), true);
                var type = assembly.GetType("Aardvark.Base.Polygon2" + (single ? "f" : "d"), true);
                var owner = assembly.GetType(type.FullName + "Extensions", true);
                windingType = assembly.GetType("Aardvark.Base.Winding", true);
                vector = vectorType.GetConstructor(new[] { single ? typeof(float) : typeof(double), single ? typeof(float) : typeof(double) });
                polygon = type.GetConstructor(new[] { vectorType.MakeArrayType(), typeof(int) }); count = type.GetProperty("PointCount");
                convex = owner.GetMethod("IsConvex", new[] { type }); concave = owner.GetMethod("IsConcave", new[] { type }); winding = owner.GetMethod("HasWinding", new[] { type, windingType });
                foreach (var m in new[] { convex, concave, winding })
                {
                    Assert.That(m.DeclaringType.Assembly, Is.SameAs(assembly), Name); Assert.That(m.ReturnType, Is.EqualTo(typeof(bool)), Name);
                }
            }
            public object Polygon(V2d[] points, int active, bool padded = false)
            {
                Array values = null;
                if (points != null)
                {
                    values = Array.CreateInstance(vectorType, points.Length + (padded ? 3 : 0));
                    for (int i = 0; i < values.Length; i++)
                    {
                        var p = i < points.Length ? points[i] : new V2d(double.NaN, double.PositiveInfinity);
                        values.SetValue(vector.Invoke(Single ? new object[] { (float)p.X, (float)p.Y } : new object[] { p.X, p.Y }), i);
                    }
                }
                var result = polygon.Invoke(new object[] { values, active });
                Assert.That((int)count.GetValue(result), Is.EqualTo(points == null ? 0 : active), Name + " active count");
                return result;
            }
            public bool Query(object p, bool wantConcave) => (bool)(wantConcave ? concave : convex).Invoke(null, new[] { p });
            public bool HasWinding(object p, bool ccw) => (bool)winding.Invoke(null, new[] { p, Enum.Parse(windingType, ccw ? "CCW" : "CW") });
        }
        private static Api[] Implementations() => new[] { new Api("net10.0", false), new Api("netstandard2.0", false), new Api("net10.0", true), new Api("netstandard2.0", true) };
        private static V2d[] Points(params int[] coordinates)
        {
            var result = new V2d[coordinates.Length / 2];
            for (int i = 0; i < result.Length; i++) result[i] = new V2d(coordinates[2 * i], coordinates[2 * i + 1]);
            return result;
        }
        private static bool ExactGlobalConvexity(V2d[] p)
        {
            // Independent global half-plane oracle, not the implementation's local-turn scan.
            int side = 0; BigInteger area = 0;
            for (int i = 0; i < p.Length; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Length];
                area += (BigInteger)a.X * (BigInteger)b.Y - (BigInteger)a.Y * (BigInteger)b.X;
                foreach (var v in p)
                {
                    var cross = (BigInteger)(b.X - a.X) * (BigInteger)(v.Y - a.Y) - (BigInteger)(b.Y - a.Y) * (BigInteger)(v.X - a.X);
                    if (cross.IsZero) continue;
                    if (side != 0 && side != cross.Sign) return false;
                    side = cross.Sign;
                }
            }
            Assert.That(area.IsZero, Is.False, "nonzero-area oracle fixture");
            return true;
        }
        private static bool LegacyWinding(V2d[] p, bool ccw)
        {
            bool? orientation = null;
            for (int i = 0; i < p.Length; i++)
            {
                var a = p[(i + 1) % p.Length] - p[i]; var b = p[(i + 2) % p.Length] - p[(i + 1) % p.Length];
                double cross = a.X * b.Y - a.Y * b.X;
                bool value = ccw ? cross >= 0 : cross <= 0;
                if (orientation.HasValue && value != orientation.Value) return false;
                orientation = value;
            }
            return true;
        }
        private static void Variants(Api api, V2d[] source, Action<V2d[], string> check)
        {
            foreach (bool reverse in new[] { false, true }) for (int start = 0; start < source.Length; start++)
                foreach (int power in api.Single ? new[] { -40, -20, 0, 20, 40 } : new[] { -300, -100, 0, 100, 300 })
                    foreach (var offset in new[] { V2d.Zero, new V2d(16, -32), new V2d(Math.Pow(2, api.Single ? 20 : 40), -Math.Pow(2, api.Single ? 19 : 39)) })
                    {
                        double scale = Math.Pow(2, power); var p = new V2d[source.Length];
                        for (int i = 0; i < p.Length; i++)
                        {
                            int index = (start + (reverse ? p.Length - i : i)) % p.Length;
                            p[i] = (source[index] + offset) * scale;
                            if (api.Single) Assert.That((V2d)(V2f)p[i], Is.EqualTo(p[i]), api.Name + " exactly represented transform");
                        }
                        check(p, $"{api.Name} n={source.Length} reverse={reverse} start={start} power={power} offset={offset}");
                    }
        }
        private static void CheckShape(Api api, V2d[] source, bool expectedConvex)
        {
            Assert.That(ExactGlobalConvexity(source), Is.EqualTo(expectedConvex), "global half-plane fixture oracle");
            Variants(api, source, (points, context) =>
            {
                foreach (bool padded in new[] { false, true })
                {
                    var polygon = api.Polygon(points, points.Length, padded); string message = context + " padded=" + padded;
                    Assert.That(api.Query(polygon, false), Is.EqualTo(expectedConvex), message + " IsConvex");
                    Assert.That(api.Query(polygon, true), Is.EqualTo(!expectedConvex), message + " IsConcave");
                    // Winding APIs retain their literal old behavior, even when not equivalent to classification.
                    Assert.That(api.HasWinding(polygon, true), Is.EqualTo(LegacyWinding(points, true)), message + " HasWinding CCW");
                    Assert.That(api.HasWinding(polygon, false), Is.EqualTo(LegacyWinding(points, false)), message + " HasWinding CW");
                }
            });
        }
        [Test]
        public void SimplePolygonsClassifyIndependentlyOfWindingAndCyclicStart()
        {
            foreach (var api in Implementations())
            {
                CheckShape(api, Points(0, 0, 4, 0, 4, 4, 0, 4), true);
                CheckShape(api, Points(0, 0, 5, 0, 1, 3), true);
                CheckShape(api, Points(0, 0, 4, 0, 4, 4, 2, 2, 0, 4), false);
                CheckShape(api, Points(0, 0, 4, 0, 4, 1, 1, 1, 1, 4, 0, 4), false);
            }
        }
        [Test]
        public void CollinearBoundaryVerticesDoNotChangeClassification()
        {
            foreach (var api in Implementations())
            {
                CheckShape(api, Points(0, 0, 1, 0, 2, 0, 4, 0, 4, 1, 4, 3, 2, 3, 0, 3, 0, 2, 0, 1), true);
                CheckShape(api, Points(0, 0, 1, 0, 2, 0, 4, 0, 2, 2, 0, 4, 0, 2), true);
                CheckShape(api, Points(0, 0, 1, 0, 2, 0, 4, 0, 4, 4, 2, 2, 0, 4, 0, 2), false);
            }
        }
        [Test]
        public void ShortAndAllCollinearInputsKeepLegacyResultsAndExceptions()
        {
            foreach (var api in Implementations())
            {
                foreach (var p in new[] { Points(0, 0, 1, 0, 2, 0), Points(0, 0, 0, 1, 0, 2, 0, 3), Points(0, 0, 2, 2, 1, 1, 3, 3), Points(2, 3, 2, 3, 2, 3) })
                    Variants(api, p, (points, context) =>
                    {
                        foreach (bool padded in new[] { false, true }) foreach (bool concave in new[] { false, true })
                            Assert.That(api.Query(api.Polygon(points, points.Length, padded), concave), Is.True, context + " legacy all-collinear concave=" + concave);
                    });
                foreach (var p in new[] { Points(0, 0, 1, 1), Points(2, 3, 2, 3) }) foreach (bool concave in new[] { false, true })
                    Assert.That(api.Query(api.Polygon(p, 2), concave), Is.True, api.Name + " two points");
                foreach (int active in new[] { -1, 0, 1 }) foreach (bool concave in new[] { false, true })
                    Assert.That(api.Query(api.Polygon(Points(0, 0, 9, 7), active), concave), Is.True, api.Name + " padded short active=" + active);
                foreach (var input in new[] { (Points: (V2d[])null, Count: 0, Error: typeof(NullReferenceException)), (Points: Array.Empty<V2d>(), Count: 0, Error: typeof(IndexOutOfRangeException)), (Points: Points(1, 2), Count: 1, Error: typeof(IndexOutOfRangeException)) })
                    foreach (bool concave in new[] { false, true })
                    {
                        var error = Assert.Throws<TargetInvocationException>(() => api.Query(api.Polygon(input.Points, input.Count), concave));
                        Assert.That(error.InnerException.GetType(), Is.EqualTo(input.Error), api.Name + " legacy short concave=" + concave);
                    }
            }
        }
    }
}
