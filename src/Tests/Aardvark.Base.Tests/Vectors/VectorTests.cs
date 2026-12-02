using System;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.Versioning;
using Aardvark.Base;
using NUnit.Framework;

namespace Aardvark.Tests
{
    [TestFixture]
    public class VectorTests
    {
        private sealed class SignedAngleApi
        {
            public readonly bool Single, Portable;
            public readonly string Name;
            private readonly ConstructorInfo create;
            private readonly MethodInfo angle;
            public SignedAngleApi(string target, bool single)
            {
                Single = single; Portable = target == "netstandard2.0"; Name = target + (single ? "/V2f" : "/V2d");
                string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "..", target, "Aardvark.Base.dll"));
                Assert.That(System.IO.File.Exists(path), Is.True, path);
                var assembly = Assembly.LoadFile(path);
                Assert.That(assembly.Location, Is.EqualTo(path));
                Assert.That(assembly.GetCustomAttribute<TargetFrameworkAttribute>().FrameworkName, Is.EqualTo(Portable ? ".NETStandard,Version=v2.0" : ".NETCoreApp,Version=v10.0"));
                var scalar = single ? typeof(float) : typeof(double); var vector = assembly.GetType("Aardvark.Base.V2" + (single ? "f" : "d"), true);
                create = vector.GetConstructor(new[] { scalar, scalar });
                var owner = assembly.GetType("Aardvark.Base.Vec", true);
                angle = owner.GetMethod("AngleBetweenSigned", new[] { vector, vector });
                Assert.That(angle.DeclaringType, Is.EqualTo(owner), Name); Assert.That(angle.ReturnType, Is.EqualTo(scalar), Name);
            }
            public V2d Round(V2d v) => Single ? (V2d)(V2f)v : v;
            public double Scalar(double v) => Single ? (float)v : v;
            private object Vector(V2d v) => create.Invoke(Single ? new object[] { (float)v.X, (float)v.Y } : new object[] { v.X, v.Y });
            public double Query(V2d x, V2d y) => Convert.ToDouble(angle.Invoke(null, new[] { Vector(x), Vector(y) }));
            public double Atan(double a, double b) => Single ? (Portable ? (float)Math.Atan2((float)a, (float)b) : MathF.Atan2((float)a, (float)b)) : Math.Atan2(a, b);
            public double Determinant(V2d x, V2d y) => Single ? (float)x.X*(float)y.Y-(float)x.Y*(float)y.X : x.X*y.Y-x.Y*y.X;
            public double Legacy(V2d x, V2d y) => Atan(Determinant(x, y), Single ? (float)x.X*(float)y.X+(float)x.Y*(float)y.Y : x.X*y.X+x.Y*y.Y);
        }
        private static SignedAngleApi[] SignedAngleImplementations() => new[] { new SignedAngleApi("net10.0", false), new SignedAngleApi("netstandard2.0", false), new SignedAngleApi("net10.0", true), new SignedAngleApi("netstandard2.0", true) };
        private static (BigInteger Mantissa, int Exponent) Dyadic(double value)
        {
            long bits = BitConverter.DoubleToInt64Bits(value); int exponent = (int)((bits >> 52) & 2047); long fraction = bits & 0x000fffffffffffffL;
            return ((bits < 0 ? -1 : 1) * (BigInteger)(exponent == 0 ? fraction : fraction | (1L << 52)), exponent == 0 ? -1074 : exponent - 1075);
        }
        private static double ScaledInteger(BigInteger value, int commonBits)
        {
            if (value.IsZero) return 0;
            var abs = BigInteger.Abs(value); int shift = Math.Max(0, (int)abs.GetBitLength() - 53);
            double scaled = Math.ScaleB((double)(abs >> shift), shift - commonBits);
            return Math.CopySign(scaled, value.Sign);
        }
        private static (double Angle, bool ExactZeroTurn) ExactSignedAngle(V2d x, V2d y)
        {
            // Exact represented-input determinant/dot, independent of max-component scaling.
            var values = new[] { Dyadic(x.X), Dyadic(x.Y), Dyadic(y.X), Dyadic(y.Y) };
            int exponent = values.Where(v => !v.Mantissa.IsZero).Min(v => v.Exponent);
            var n = values.Select(v => v.Mantissa.IsZero ? BigInteger.Zero : v.Mantissa << (v.Exponent - exponent)).ToArray();
            var determinant = n[0]*n[3]-n[1]*n[2]; var dot = n[0]*n[2]+n[1]*n[3];
            var ad = BigInteger.Abs(determinant); var ab = BigInteger.Abs(dot);
            if (!ad.IsZero && !ab.IsZero && ad.GetBitLength() + 1020 < ab.GetBitLength())
            {
                // Scaling the atan2 arguments could itself underflow. At this size
                // atan(d/b) rounds as d/b; round that rational to double subnormal units.
                if (dot.Sign < 0) return (Math.CopySign(Math.PI, determinant.Sign), false);
                var units = BigInteger.DivRem(ad << 1074, ab, out var remainder);
                if (2*remainder > ab || (2*remainder == ab && !units.IsEven)) units++;
                return (Math.CopySign(Math.ScaleB((double)units, -1074), determinant.Sign), false);
            }
            int bits = (int)BigInteger.Max(ad, ab).GetBitLength();
            return (Math.Atan2(ScaledInteger(determinant, bits), ScaledInteger(dot, bits)), determinant.IsZero);
        }
        private static void CheckSignedAngle(SignedAngleApi api, V2d x, V2d y, string label)
        {
            x = api.Round(x); y = api.Round(y); var reference = ExactSignedAngle(x, y); double expected = api.Scalar(reference.Angle), actual = api.Query(x, y);
            string context = $"{api.Name} {label} x={x} y={y}";
            Assert.That(double.IsFinite(actual), Is.True, context);
            if (reference.ExactZeroTurn && expected == 0) Assert.That(actual, Is.Zero, context + " parallel");
            else if (reference.ExactZeroTurn) Assert.That(Math.Abs(actual), Is.EqualTo(Math.Abs(expected)).Within(api.Single ? 8e-7 : 2e-15), context + " antiparallel magnitude");
            else if (expected == 0) Assert.That(actual, Is.Zero, context + " angle below represented range");
            else
            {
                Assert.That(actual != 0 && Math.Sign(actual) == Math.Sign(expected), Is.True, context + " nonzero direction");
                double e = Math.Abs(expected), ulp = api.Single ? MathF.BitIncrement((float)e)-(float)e : Math.BitIncrement(e)-e;
                Assert.That(actual, Is.EqualTo(expected).Within(Math.Max(2*ulp, 8*(api.Single ? Math.Pow(2,-23) : Math.Pow(2,-52))*e)), context);
            }
        }
        [Test]
        public void ExtremeFiniteSignedAnglesRetainDirectionsAndIndependentScales()
        {
            var directions = new[] { new V2d(1,0), new V2d(0,1), new V2d(-1,0), new V2d(0,-1), new V2d(1,1), new V2d(-1,1), new V2d(-1,-1), new V2d(1,-1), new V2d(1,.5), new V2d(-1,.5), new V2d(.5,-1), new V2d(-.5,-1) };
            foreach (var api in SignedAngleImplementations())
            {
                double tiny = api.Single ? float.Epsilon : double.Epsilon, max = api.Single ? float.MaxValue : double.MaxValue;
                var scales = new[] { tiny, 3*tiny, Math.Pow(2, api.Single ? -80 : -600), Math.Pow(2, api.Single ? -60 : -500), 1, Math.Pow(2, api.Single ? 60 : 500), Math.Pow(2, api.Single ? 80 : 600), max/2, max };
                foreach (double sx in scales) foreach (double sy in scales) foreach (var x in directions) foreach (var y in directions)
                    CheckSignedAngle(api, x*sx, y*sy, $"scales={sx:R}/{sy:R}");
                // A normal dominant component does not make tiny cross products safe.
                foreach (double size in new[] { .25, 1.0 }) foreach (int sign in new[] { 1, -1 })
                {
                    CheckSignedAngle(api, new V2d(sign*size,tiny), new V2d(sign*size,2*tiny), "normal dominant / subnormal minor");
                    CheckSignedAngle(api, new V2d(sign*size,tiny), new V2d(sign*size,-tiny), "opposite subnormal minors");
                }
            }
        }
        [Test]
        public void SignedAngleBranchCutsZerosAndNonfiniteInputsKeepTheirContracts()
        {
            foreach (var api in SignedAngleImplementations())
            {
                double tiny = api.Single ? float.Epsilon : double.Epsilon, max = api.Single ? float.MaxValue : double.MaxValue;
                var scales = new[] { tiny, Math.Pow(2, api.Single ? -80 : -600), 1, Math.Pow(2, api.Single ? 80 : 600), max };
                foreach (double sx in scales) foreach (double sy in scales) foreach (double zx in new[] { 0.0, -0.0 }) foreach (double zy in new[] { 0.0, -0.0 }) foreach (int heading in new[] { 1, -1 }) foreach (int side in new[] { 1, -1 }) foreach (bool swapAxes in new[] { false, true })
                {
                    var x = swapAxes ? new V2d(zx,heading*sx) : new V2d(heading*sx,zx); var y = swapAxes ? new V2d(zy,side*heading*sy) : new V2d(side*heading*sy,zy);
                    double expected = api.Atan(api.Determinant(x,y), side), actual = api.Query(x,y);
                    Assert.That(BitConverter.DoubleToInt64Bits(actual), Is.EqualTo(BitConverter.DoubleToInt64Bits(expected)), $"{api.Name} branch x={x} y={y} side={side} swapped={swapAxes}");
                }
                double minor = api.Scalar(max*tiny*.375);
                CheckSignedAngle(api, new V2d(max,minor), new V2d(max,-minor), "representable angle from two rounded-away direction components");
                CheckSignedAngle(api, new V2d(max,-minor), new V2d(max,minor), "opposite representable subnormal angle");
                CheckSignedAngle(api, new V2d(max,tiny), new V2d(-max,-2*tiny), "negative branch below scaled-component range");
                CheckSignedAngle(api, new V2d(-max,-2*tiny), new V2d(max,tiny), "positive branch below scaled-component range");
                var values = new[] { 0.0, -0.0, 1, -1, tiny, -tiny, max, -max, double.NaN, double.PositiveInfinity, double.NegativeInfinity };
                var vectors = (from x in values from y in values select api.Round(new V2d(x,y))).ToArray();
                foreach (var x in vectors) foreach (var y in vectors)
                    if (!double.IsFinite(x.X) || !double.IsFinite(x.Y) || !double.IsFinite(y.X) || !double.IsFinite(y.Y) || x == V2d.Zero || y == V2d.Zero)
                    {
                        double actual = api.Query(x,y), expected = api.Legacy(x,y); string context = $"{api.Name} legacy x={x} y={y}";
                        if (double.IsNaN(expected)) Assert.That(double.IsNaN(actual), Is.True, context);
                        else Assert.That(BitConverter.DoubleToInt64Bits(actual), Is.EqualTo(BitConverter.DoubleToInt64Bits(expected)), context);
                    }
            }
        }
        [Test]
        public void OrdinarySignedAnglesAndRangeTransitionsKeepTheirArithmetic()
        {
            foreach (var api in SignedAngleImplementations())
            {
                var random = new Random(277309);
                for (int i = 0; i < 4096; i++)
                {
                    var x = api.Round(new V2d(random.NextDouble()*32-16,random.NextDouble()*32-16)); var y = api.Round(new V2d(random.NextDouble()*32-16,random.NextDouble()*32-16));
                    Assert.That(BitConverter.DoubleToInt64Bits(api.Query(x,y)), Is.EqualTo(BitConverter.DoubleToInt64Bits(api.Legacy(x,y))), $"{api.Name} ordinary {i} x={x} y={y}");
                }
                double low = api.Scalar(api.Single ? 1e-18 : 1e-150), high = api.Scalar(api.Single ? 1e18 : 1e150);
                foreach (double boundary in new[] { low, high }) for (int step = -3; step <= 3; step++)
                {
                    double scale = boundary;
                    for (int i = 0; i < Math.Abs(step); i++) scale = api.Single ? (step < 0 ? MathF.BitDecrement((float)scale) : MathF.BitIncrement((float)scale)) : (step < 0 ? Math.BitDecrement(scale) : Math.BitIncrement(scale));
                    foreach (double other in new[] { 1.0, scale })
                    {
                        var x = api.Round(new V2d(scale,.5*scale)); var y = api.Round(new V2d(-.5*other,other));
                        CheckSignedAngle(api,x,y,$"transition={boundary:R} step={step} other={other:R}");
                        if (scale >= low && scale <= high && other >= low && other <= high)
                            Assert.That(BitConverter.DoubleToInt64Bits(api.Query(x,y)), Is.EqualTo(BitConverter.DoubleToInt64Bits(api.Legacy(x,y))), api.Name + " in-range literal arithmetic");
                    }
                }
            }
        }

        [Test]
        public void Vector_MinMaxElement()
        {
            var rnd = new RandomSystem(1);
            var v = rnd.UniformV4i();

            var min1 = v.MinElement;
            var min2 = Vec.MinElement(v);
            var min_ref = v.ToArray().Min();

            Assert.AreEqual(min1, min_ref);
            Assert.AreEqual(min2, min_ref);

            var max1 = v.MaxElement;
            var max2 = Vec.MaxElement(v);
            var max_ref = v.ToArray().Max();

            Assert.AreEqual(max1, max_ref);
            Assert.AreEqual(max2, max_ref);
        }

        [Test]
        public void Vector_Invalid1()
        {
            Assert.IsTrue(new V2d(double.NaN, double.NaN).IsNaN);
        }

        [Test]
        public void Vector_Invalid2()
        {
            Assert.IsTrue(new V2d(double.NaN, 0.0).IsNaN);
        }

        [Test]
        public void Vector_Invalid3()
        {
            Assert.IsTrue(new V2d(0.0, double.NaN).IsNaN);
        }

        [Test]
        public void Vector_Invalid4()
        {
            Assert.IsTrue(!new V2d(0.0, 0.0).IsNaN);
        }

        [Test]
        public void Vector_Bitwise()
        {
            var v = new V2l(1, 2);
            Assert.AreEqual(~v, new V2l(~v.X, ~v.Y));
            Assert.AreEqual(v << 1, new V2l(2, 4));
            Assert.AreEqual(v >> 1, new V2l(0, 1));
            Assert.AreEqual(v | 1, new V2l(v.X | 1,   v.Y | 1));
            Assert.AreEqual(1 | v, new V2l(1   | v.X, 1   | v.Y));
            Assert.AreEqual(v | v, new V2l(v.X | v.X, v.Y | v.Y));
            Assert.AreEqual(v & 1, new V2l(v.X & 1,   v.Y & 1));
            Assert.AreEqual(1 & v, new V2l(1   & v.X, 1   & v.Y));
            Assert.AreEqual(v & v, new V2l(v.X & v.X, v.Y & v.Y));
            Assert.AreEqual(v ^ 1, new V2l(v.X ^ 1,   v.Y ^ 1));
            Assert.AreEqual(1 ^ v, new V2l(1   ^ v.X, 1   ^ v.Y));
            Assert.AreEqual(v ^ v, new V2l(v.X ^ v.X, v.Y ^ v.Y));
        }

        [Test]
        public void Vector_SwizzleSetters()
        {
            var v = new V4l(1, 2, 3, 4);

            v.WX = new V2l(7, 8);
            Assert.AreEqual(v, new V4l(8, 2, 3, 7));

            v.WYX = new V3l(3, 5, 2);
            Assert.AreEqual(v, new V4l(2, 5, 3, 3));
        }
    }
}
