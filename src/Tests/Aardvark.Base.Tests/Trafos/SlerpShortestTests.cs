using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using Aardvark.Base;
using NUnit.Framework;

namespace Aardvark.Tests.Trafos
{
    [TestFixture]
    public class SlerpShortestTests
    {
        private sealed class Api
        {
            public readonly bool Single, Portable;
            public readonly string Name;
            private readonly ConstructorInfo create, rotation, vector;
            private readonly MethodInfo slerp, dot, transform;
            private readonly FieldInfo[] fields, coordinates;
            private readonly PropertyInfo norm;
            public Api(string target, bool single, bool quaternion)
            {
                Single = single; Portable = target == "netstandard2.0";
                string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "..", target, "Aardvark.Base.dll"));
                Assert.That(System.IO.File.Exists(path), Is.True, path);
                var assembly = Assembly.LoadFile(path);
                Assert.That(assembly.Location, Is.EqualTo(path));
                Assert.That(assembly.GetCustomAttribute<TargetFrameworkAttribute>().FrameworkName, Is.EqualTo(Portable ? ".NETStandard,Version=v2.0" : ".NETCoreApp,Version=v10.0"));
                var scalar = single ? typeof(float) : typeof(double);
                var type = assembly.GetType("Aardvark.Base." + (quaternion ? "Quaternion" + (single ? "F" : "D") : "Rot3" + (single ? "f" : "d")), true);
                Name = target + "/" + type.Name;
                create = type.GetConstructor(new[] { scalar, scalar, scalar, scalar });
                fields = new[] { "W", "X", "Y", "Z" }.Select(type.GetField).ToArray(); norm = type.GetProperty("Norm");
                var owner = assembly.GetType(quaternion ? "Aardvark.Base.Quaternion" : "Aardvark.Base.Rot", true);
                slerp = owner.GetMethod("SlerpShortest", new[] { type, type, scalar }); dot = owner.GetMethod("Dot", new[] { type, type });
                Assert.That(slerp.DeclaringType, Is.EqualTo(owner), Name); Assert.That(slerp.ReturnType, Is.EqualTo(type), Name);
                var rotType = assembly.GetType("Aardvark.Base.Rot3" + (single ? "f" : "d"), true);
                var vecType = assembly.GetType("Aardvark.Base.V3" + (single ? "f" : "d"), true);
                rotation = rotType.GetConstructor(new[] { scalar, scalar, scalar, scalar }); vector = vecType.GetConstructor(new[] { scalar, scalar, scalar });
                coordinates = new[] { "X", "Y", "Z" }.Select(vecType.GetField).ToArray();
                transform = assembly.GetType("Aardvark.Base.Rot", true).GetMethod("Transform", new[] { rotType, vecType });
                Assert.That(transform.ReturnType, Is.EqualTo(vecType), Name);
            }
            private object Scalar(double x) => Single ? (object)(float)x : x;
            public object Create(double[] q) => create.Invoke(q.Select(Scalar).ToArray());
            public double[] Components(object q) => fields.Select(f => Convert.ToDouble(f.GetValue(q))).ToArray();
            public double Dot(object a, object b) => Convert.ToDouble(dot.Invoke(null, new[] { a, b }));
            public object Slerp(object a, object b, double t) => slerp.Invoke(null, new[] { a, b, Scalar(t) });
            public double Norm(object q) => Convert.ToDouble(norm.GetValue(q));
            public double[] Transform(object q, int basis)
            {
                var r = rotation.Invoke(Components(q).Select(Scalar).ToArray());
                var v = vector.Invoke(Enumerable.Range(0, 3).Select(i => Scalar(i == basis ? 1 : 0)).ToArray());
                var result = transform.Invoke(null, new[] { r, v });
                return coordinates.Select(f => Convert.ToDouble(f.GetValue(result))).ToArray();
            }
        }
        private static Api[] Implementations() => (from target in new[] { "net10.0", "netstandard2.0" } from single in new[] { false, true } from quaternion in new[] { false, true } select new Api(target, single, quaternion)).ToArray();
        private static double[] AxisQuaternion(int axis, double angle)
        {
            var q = new[] { Math.Cos(angle / 2), 0.0, 0.0, 0.0 }; q[axis + 1] = Math.Sin(angle / 2); return q;
        }
        private static double[] BaseQuaternion(int axis, int kind)
        {
            if (kind == 0) return new[] { 1.0, 0, 0, 0 };
            var q = new[] { kind == 1 ? 0 : Math.Sqrt(.5), 0.0, 0.0, 0.0 };
            q[axis + 1] = kind == 1 ? 1 : Math.Sqrt(.5); return q;
        }
        private static double[] Product(double[] a, double[] b) => new[] {
            a[0]*b[0]-a[1]*b[1]-a[2]*b[2]-a[3]*b[3],
            a[0]*b[1]+a[1]*b[0]+a[2]*b[3]-a[3]*b[2],
            a[0]*b[2]-a[1]*b[3]+a[2]*b[0]+a[3]*b[1],
            a[0]*b[3]+a[1]*b[2]-a[2]*b[1]+a[3]*b[0] };
        private static double[] RotateAxis(double[] v, int axis, double angle)
        {
            double c = Math.Cos(angle), s = Math.Sin(angle);
            if (axis == 0) return new[] { v[0], c*v[1]-s*v[2], s*v[1]+c*v[2] };
            if (axis == 1) return new[] { c*v[0]+s*v[2], v[1], -s*v[0]+c*v[2] };
            return new[] { c*v[0]-s*v[1], s*v[0]+c*v[1], v[2] };
        }
        private static double[] RotateBase(double[] v, int axis, int kind)
        {
            if (kind == 0) return v;
            if (kind == 1) return v.Select((x, i) => i == axis ? x : -x).ToArray();
            if (axis == 0) return new[] { v[0], -v[2], v[1] };
            if (axis == 1) return new[] { v[2], v[1], -v[0] };
            return new[] { -v[1], v[0], v[2] };
        }
        private static void Near(Api api, double actual, double expected, string context, int factor = 8, double zeroBound = 0)
        {
            if (expected == 0) { Assert.That(double.IsFinite(actual) && Math.Abs(actual) <= zeroBound, Is.True, context + " zero-coordinate cancellation bound=" + zeroBound); return; }
            Assert.That(double.IsFinite(actual) && actual != 0 && Math.Sign(actual) == Math.Sign(expected), Is.True, context + " nonzero component/sign");
            double e = Math.Abs(expected), ulp = api.Single ? MathF.BitIncrement((float)e) - (float)e : Math.BitIncrement(e) - e;
            Assert.That(actual, Is.EqualTo(expected).Within(Math.Max(2 * ulp, factor * (api.Single ? Math.Pow(2, -23) : Math.Pow(2, -52)) * e)), context);
        }
        private static void CheckAnalytic(Api api, int axis, int kind, double angle, double[] weights, bool collapsed)
        {
            int baseAxis = (axis + 1) % 3; var b = BaseQuaternion(baseAxis, kind); var end = Product(b, AxisQuaternion(axis, angle));
            foreach (int sign1 in new[] { 1, -1 }) foreach (int sign2 in new[] { 1, -1 })
            {
                var q1 = api.Create(b.Select(x => sign1*x).ToArray()); var q2 = api.Create(end.Select(x => sign2*x).ToArray());
                string input = $"{api.Name} axis={axis} baseKind={kind} angle={angle:R} signs={sign1}/{sign2}";
                if (collapsed && kind != 2) Assert.That(Math.Abs(api.Dot(q1, q2)), Is.GreaterThanOrEqualTo(1), input + " rounded-dot path");
                foreach (double t in weights)
                {
                    string context = input + " t=" + t; var actual = api.Slerp(q1, q2, t); var components = api.Components(actual);
                    var expected = Product(b, AxisQuaternion(axis, t*angle)).Select(x => sign1*x).ToArray();
                    for (int i = 0; i < 4; i++) Near(api, components[i], expected[i], context + " component=" + i, collapsed ? 8 : 32);
                    Assert.That(api.Norm(actual), Is.EqualTo(1).Within(api.Single ? 8e-7 : 2e-15), context + " unit norm");
                    for (int basis = 0; basis < 3; basis++)
                    {
                        var vector = Enumerable.Range(0, 3).Select(i => i == basis ? 1.0 : 0.0).ToArray();
                        var reference = RotateBase(RotateAxis(vector, axis, t*angle), baseAxis, kind); var observed = api.Transform(actual, basis);
                        // A quarter-turn's mathematically zero coordinate can retain a
                        // minor-component square in the existing Hamilton transform:
                        // s*s + a*a - a*a - s*s. Bound that cancellation, not tiny motion.
                        double zeroBound = kind == 2 ? Math.Min(16 * (api.Single ? Math.Pow(2, -23) : Math.Pow(2, -52)), t*t*angle*angle) : 0;
                        for (int i = 0; i < 3; i++) Near(api, observed[i], reference[i], context + " basis=" + basis + " coordinate=" + i, collapsed ? 16 : 64, zeroBound);
                    }
                }
            }
        }
        [Test]
        public void SmallAxisRotationsRetainComponentsAndVectorMotion()
        {
            foreach (var api in Implementations()) for (int axis = 0; axis < 3; axis++)
                for (int power = api.Single ? -12 : -28; power >= (api.Single ? -30 : -60); power--)
                    CheckAnalytic(api, axis, 0, Math.Pow(2, power), new[] { 0.0, 1.0/16, .25, .5, .75, 15.0/16, 1 }, true);
        }
        [Test]
        public void SmallRelativeRotationsRetainNonidentityEndpoints()
        {
            foreach (var api in Implementations()) for (int axis = 0; axis < 3; axis++) foreach (int kind in new[] { 1, 2 })
                for (int power = api.Single ? -12 : -28; power >= (api.Single ? -30 : -60); power--)
                    CheckAnalytic(api, axis, kind, Math.Pow(2, power), new[] { 0.0, 1.0/16, .25, .5, .75, 15.0/16, 1 }, true);
        }
        private static double[] Legacy(Api api, double[] a, double[] b, double t)
        {
            if (api.Single)
            {
                var x = a.Select(v => (float)v).ToArray(); var y = b.Select(v => (float)v).ToArray(); float u = (float)t;
                float c = x[0]*y[0]+x[1]*y[1]+x[2]*y[2]+x[3]*y[3]; if (c < 0) { c = -c; y = y.Select(v => -v).ToArray(); }
                if (c >= 1) return a;
                float s = api.Portable ? (float)Math.Sqrt(1-c*c) : MathF.Sqrt(1-c*c); Assert.That(s * float.MaxValue, Is.GreaterThan(1));
                float omega = api.Portable ? (float)Math.Acos(c) : MathF.Acos(c);
                float f = (api.Portable ? (float)Math.Sin((1-u)*omega) : MathF.Sin((1-u)*omega))/s;
                float g = (api.Portable ? (float)Math.Sin(u*omega) : MathF.Sin(u*omega))/s;
                return Enumerable.Range(0, 4).Select(i => (double)(f*x[i]+g*y[i])).ToArray();
            }
            double cos = a[0]*b[0]+a[1]*b[1]+a[2]*b[2]+a[3]*b[3]; if (cos < 0) { cos = -cos; b = b.Select(v => -v).ToArray(); }
            if (cos >= 1) return a;
            double sin = Math.Sqrt(1-cos*cos); Assert.That(sin * double.MaxValue, Is.GreaterThan(1));
            double w = Math.Acos(cos), p = Math.Sin((1-t)*w)/sin, q = Math.Sin(t*w)/sin;
            return Enumerable.Range(0, 4).Select(i => p*a[i]+q*b[i]).ToArray();
        }
        [Test]
        public void OrdinaryIdenticalAndAntipodalInputsKeepLegacyArithmetic()
        {
            foreach (var api in Implementations()) for (int axis = 0; axis < 3; axis++) foreach (int kind in new[] { 0, 1, 2 })
            {
                foreach (double angle in new[] { .125, .75, 1.5, 2.7 })
                    CheckAnalytic(api, axis, kind, angle, new[] { 0.0, .125, .5, .875, 1 }, false);
                var b = BaseQuaternion((axis+1)%3, kind);
                foreach (double angle in new[] { 0.0, .125, .75, 1.5, 2.7 }) foreach (int sign1 in new[] { 1, -1 }) foreach (int sign2 in new[] { 1, -1 })
                    foreach (double t in new[] { 0.0, .125, .5, .875, 1 })
                    {
                        var x = api.Create(b.Select(v => sign1*v).ToArray()); var y = api.Create(Product(b, AxisQuaternion(axis, angle)).Select(v => sign2*v).ToArray());
                        var reference = Legacy(api, api.Components(x), api.Components(y), t); var actual = api.Components(api.Slerp(x, y, t));
                        for (int i = 0; i < 4; i++) Assert.That(BitConverter.DoubleToInt64Bits(actual[i]), Is.EqualTo(BitConverter.DoubleToInt64Bits(reference[i])), $"{api.Name} legacy axis={axis} kind={kind} angle={angle} signs={sign1}/{sign2} t={t} component={i}");
                    }
            }
        }
    }
}
