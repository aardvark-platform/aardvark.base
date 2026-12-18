using System;
using System.Reflection;
using System.Runtime.Versioning;
using Aardvark.Base;
using NUnit.Framework;

namespace Aardvark.Tests.Geometry
{
    [TestFixture]
    public class PolygonFormFactorTests
    {
        private sealed class Api
        {
            public readonly bool Single;
            public readonly string Name;
            private readonly ConstructorInfo vector, polygon;
            private readonly Type vectorType;
            private readonly MethodInfo unscaled, fromPoint, toPoint;
            public Api(string target, bool single)
            {
                Single = single; Name = target + (single ? "/float" : "/double");
                string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "..", target, "Aardvark.Base.dll"));
                Assert.That(System.IO.File.Exists(path), Is.True, path);
                var assembly = Assembly.LoadFile(path);
                Assert.That(assembly.Location, Is.EqualTo(path));
                Assert.That(assembly.GetCustomAttribute<TargetFrameworkAttribute>().FrameworkName,
                    Is.EqualTo(target == "net10.0" ? ".NETCoreApp,Version=v10.0" : ".NETStandard,Version=v2.0"));
                var scalar = single ? typeof(float) : typeof(double);
                vectorType = assembly.GetType("Aardvark.Base.V3" + (single ? "f" : "d"), true);
                var type = assembly.GetType("Aardvark.Base.Polygon3" + (single ? "f" : "d"), true);
                var owner = assembly.GetType(type.FullName + "Extensions", true);
                vector = vectorType.GetConstructor(new[] { scalar, scalar, scalar });
                polygon = type.GetConstructor(new[] { vectorType.MakeArrayType() });
                unscaled = owner.GetMethod("ComputeUnscaledFormFactor", new[] { type, vectorType, vectorType, scalar });
                fromPoint = owner.GetMethod("ComputeFromPointFormFactor", new[] { type, vectorType, vectorType, scalar });
                toPoint = owner.GetMethod("ComputeToPointFormFactor", new[] { type, scalar, vectorType, vectorType, scalar });
                foreach (var m in new[] { unscaled, fromPoint, toPoint })
                {
                    Assert.That(m.DeclaringType, Is.EqualTo(owner), Name);
                    Assert.That(m.ReturnType, Is.EqualTo(scalar), Name);
                    var parameters = m.GetParameters(); var eps = parameters[parameters.Length - 1];
                    Assert.That(eps.IsOptional, Is.True, Name);
                    Assert.That(Convert.ToDouble(eps.DefaultValue), Is.EqualTo(Convert.ToDouble(Scalar(single ? 1e-4 : 1e-6))), Name + " default tolerance");
                }
            }
            private object Scalar(double v) => Single ? (object)(float)v : v;
            private object Vector(V3d v) => vector.Invoke(new[] { Scalar(v.X), Scalar(v.Y), Scalar(v.Z) });
            public double[] Query(V3d[] points, V3d point, V3d normal, double area, bool useDefault)
            {
                var values = Array.CreateInstance(vectorType, points.Length);
                for (int i = 0; i < points.Length; i++) values.SetValue(Vector(points[i]), i);
                var p = polygon.Invoke(new object[] { values }); var q = Vector(point); var n = Vector(normal);
                object eps = useDefault ? Type.Missing : Scalar(0);
                return new[] {
                    Convert.ToDouble(unscaled.Invoke(null, new[] { p, q, n, eps })),
                    Convert.ToDouble(fromPoint.Invoke(null, new[] { p, q, n, eps })),
                    Convert.ToDouble(toPoint.Invoke(null, new[] { p, Scalar(area), q, n, eps })),
                    Convert.ToDouble(toPoint.Invoke(null, new[] { p, Scalar(3 * area), q, n, eps }))
                };
            }
        }
        private static Api[] Implementations() => new[] { new Api("net10.0", false), new Api("netstandard2.0", false), new Api("net10.0", true), new Api("netstandard2.0", true) };
        private static V3d[] Points(params double[] c)
        {
            var result = new V3d[c.Length / 3];
            for (int i = 0; i < result.Length; i++) result[i] = new V3d(c[3 * i], c[3 * i + 1], c[3 * i + 2]);
            return result;
        }
        private static V3d Frame(V3d p, int frame)
        {
            switch (frame)
            {
                case 0: return p;
                case 1: return new V3d(p.Z, p.X, p.Y);
                case 2: return new V3d(p.Y, p.Z, p.X);
                case 3: return new V3d(p.X, -p.Y, -p.Z);
                case 4: return new V3d(-p.X, p.Y, -p.Z);
                default: return new V3d(-p.X, -p.Y, p.Z);
            }
        }
        private static void Check(Api api, V3d[] source, double expected)
        {
            for (int frame = 0; frame < 6; frame++) foreach (var offset in new[] { V3d.Zero, new V3d(16, -32, 64), new V3d(-128, 256, -64) })
                foreach (double scale in new[] { .25, 1.0, 8.0 }) foreach (bool reverse in new[] { false, true })
                    for (int start = 0; start < source.Length; start++) foreach (bool useDefault in new[] { false, true })
                    {
                        string context = $"{api.Name} n={source.Length} frame={frame} offset={offset} scale={scale} reverse={reverse} start={start} defaultEps={useDefault}";
                        var points = new V3d[source.Length];
                        for (int i = 0; i < points.Length; i++)
                        {
                            int index = (start + (reverse ? points.Length - i : i)) % points.Length;
                            points[i] = Frame(source[index] * scale, frame) + offset;
                            if (api.Single) Assert.That((V3d)(V3f)points[i], Is.EqualTo(points[i]), context + " represented transform");
                        }
                        double area = 2 * scale * scale;
                        var values = api.Query(points, offset, Frame(V3d.ZAxis, frame), area, useDefault);
                        double oriented = reverse ? -expected : expected;
                        var references = new[] { oriented, oriented / (2 * Math.PI), oriented / (2 * Math.PI * area), oriented / (2 * Math.PI * 3 * area) };
                        for (int method = 0; method < values.Length; method++)
                        {
                            string message = context + " API index=" + method + " suppliedArea=" + area;
                            if (expected == 0) Assert.That(BitConverter.DoubleToInt64Bits(values[method]), Is.Zero, message + " exact positive zero");
                            else
                            {
                                Assert.That(double.IsFinite(values[method]) && values[method] != 0, Is.True, message);
                                Assert.That(values[method], Is.EqualTo(references[method]).Within(Math.Abs(references[method]) * (api.Single ? 2e-6 : 2e-14)), message);
                            }
                        }
                    }
        }
        [Test]
        public void FullyRejectedOutlinesContributeExactZero()
        {
            foreach (var api in Implementations())
            {
                Check(api, Points(1, -1, -1, 1, 1, -1, 1, 0, -2), 0);
                Check(api, Points(-1, -1, -1, 1, -1, -1, 1, 1, -1, -1, 1, -1), 0);
            }
        }
        [Test]
        public void HorizonOnlyVertexAndEdgeContactsContributeExactZero()
        {
            foreach (var api in Implementations())
            {
                Check(api, Points(1, 0, 0, 1, -1, -1, 1, 1, -1), 0);
                // Nonparallel boundary rays historically cancel to zero; parallel rays gave NaN.
                Check(api, Points(1, -1, 0, 1, 1, 0, 1, 1, -1, 1, -1, -1), 0);
                Check(api, Points(1, 0, 0, 2, 0, 0, 2, 0, -1, 1, 0, -1), 0);
                Check(api, Points(1, 0, 0, 2, 0, 0, 1, 0, -1), 0);
            }
        }
        [Test]
        public void VisibleAndPartiallyClippedOutlinesKeepAnalyticFormFactors()
        {
            // Independent analytic surface integrals: -2 integral (n.r)(normal.r)/|r|^4 dA.
            // Unit-height square: integrate 1/(1+x^2+y^2)^2 on [-1,1]^2.
            double square = -8 / Math.Sqrt(2) * Math.Atan(1 / Math.Sqrt(2));
            // Vertical rectangle x=1: integrate z/(1+y^2+z^2)^2 on y=[-1,1], z=[0,1].
            double upperRectangle = -2 * (Math.PI / 4 - Math.Atan(1 / Math.Sqrt(2)) / Math.Sqrt(2));
            foreach (var api in Implementations())
            {
                Check(api, Points(-1, -1, 1, 1, -1, 1, 1, 1, 1, -1, 1, 1), square);
                // Only the slanted edge contributes: arc pi/3, normal projection -1/sqrt(3).
                Check(api, Points(0, 0, 1, 1, 0, 1, 0, 1, 1), -Math.PI / (3 * Math.Sqrt(3)));
                Check(api, Points(1, -1, -1, 1, 1, -1, 1, 1, 1, 1, -1, 1), upperRectangle);
                Check(api, Points(1, -1, 0, 1, 1, 0, 1, 1, 1, 1, -1, 1), upperRectangle);
            }
        }
    }
}
