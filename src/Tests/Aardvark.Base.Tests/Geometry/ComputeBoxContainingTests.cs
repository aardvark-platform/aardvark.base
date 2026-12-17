using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using Aardvark.Base;
using NUnit.Framework;

namespace Aardvark.Tests.Geometry
{
    [TestFixture]
    public class ComputeBoxContainingTests
    {
        private abstract class SequenceState
        {
            public int Enumerations, Moves, Disposals;
            public int ThrowAfter = -1;
        }
        private sealed class OnePass<T> : SequenceState, IEnumerable<T>
        {
            private readonly T[] items;
            public OnePass(T[] items) { this.items = items; }
            public IEnumerator<T> GetEnumerator()
            {
                if (++Enumerations != 1) throw new InvalidOperationException("Repeated enumeration");
                return Read().GetEnumerator();
            }
            private IEnumerable<T> Read()
            {
                try
                {
                    for (int i = 0; i < items.Length; i++)
                    {
                        if (i == ThrowAfter) throw new InvalidOperationException("Stopped enumeration");
                        Moves++;
                        yield return items[i];
                    }
                }
                finally { Disposals++; }
            }
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }
        private sealed class Api
        {
            public readonly string Name;
            public readonly bool Single;
            private readonly Type vector;
            private readonly ConstructorInfo constructor;
            private readonly MethodInfo compute;
            private readonly FieldInfo min, max;
            private readonly FieldInfo[] coordinates;
            public Api(string target, bool single)
            {
                Name = target + (single ? "/float" : "/double"); Single = single;
                string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "..", target, "Aardvark.Base.dll"));
                Assert.That(System.IO.File.Exists(path), Is.True, path);
                var assembly = Assembly.LoadFile(path);
                Assert.That(assembly.Location, Is.EqualTo(path));
                Assert.That(assembly.GetCustomAttribute<TargetFrameworkAttribute>().FrameworkName, Is.EqualTo(target == "net10.0" ? ".NETCoreApp,Version=v10.0" : ".NETStandard,Version=v2.0"));
                var number = single ? typeof(float) : typeof(double);
                vector = assembly.GetType("Aardvark.Base.V3" + (single ? "f" : "d"), true);
                var box = assembly.GetType("Aardvark.Base.Box3" + (single ? "f" : "d"), true);
                var owner = assembly.GetType("Aardvark.Base.GeometryFun", true);
                constructor = vector.GetConstructor(new[] { number, number, number });
                compute = owner.GetMethod("ComputeBoxContaining", new[] { typeof(IEnumerable<>).MakeGenericType(vector), number });
                Assert.That(compute.DeclaringType, Is.EqualTo(owner), Name);
                Assert.That(compute.ReturnType, Is.EqualTo(box), Name);
                coordinates = new[] { "X", "Y", "Z" }.Select(vector.GetField).ToArray();
                min = box.GetField("Min"); max = box.GetField("Max");
            }
            public Array Points(V3d[] points)
            {
                var result = Array.CreateInstance(vector, points.Length);
                for (int i = 0; i < points.Length; i++)
                {
                    var p = points[i];
                    result.SetValue(constructor.Invoke(Single ? new object[] { (float)p.X, (float)p.Y, (float)p.Z } : new object[] { p.X, p.Y, p.Z }), i);
                }
                return result;
            }
            public SequenceState Once(Array points) => (SequenceState)Activator.CreateInstance(typeof(OnePass<>).MakeGenericType(vector), new object[] { points });
            public double[] Compute(object input, double percentile)
            {
                object p = Single ? (object)(float)percentile : percentile;
                object result;
                try { result = compute.Invoke(null, new[] { input, p }); }
                catch (TargetInvocationException e) { throw e.InnerException; }
                return new[] { min.GetValue(result), max.GetValue(result) }.SelectMany(v => coordinates.Select(c => Convert.ToDouble(c.GetValue(v)))).ToArray();
            }
            public void Unchanged(Array actual, V3d[] expected, string context)
            {
                for (int i = 0; i < expected.Length; i++)
                {
                    var p = actual.GetValue(i);
                    Assert.That(coordinates.Select(c => Convert.ToDouble(c.GetValue(p))).ToArray(), Is.EqualTo(new[] { expected[i].X, expected[i].Y, expected[i].Z }), context + " input order " + i);
                }
            }
        }
        private static Api[] Implementations() => new[] { new Api("net10.0", true), new Api("net10.0", false), new Api("netstandard2.0", true), new Api("netstandard2.0", false) };
        private static V3d[] Points(int count, int layout)
        {
            var points = Enumerable.Range(0, count).Select(i => layout == 0 ? new V3d((i-count/2)*.25, (count-2*i)*.5, (i*17%47)-23) :
                layout == 1 ? new V3d(7.25,-3.5,19) : i%3 == 0 ? new V3d(-8,2,7) : i%3 == 1 ? new V3d(4,-16,1) : new V3d(3,2,-9)).ToArray();
            var random = new Random(307327+count);
            for (int i = points.Length-1; i > 0; i--) { int j = random.Next(i+1); (points[i],points[j]) = (points[j],points[i]); }
            return points;
        }
        private static double[] Extrema(V3d[] points)
        {
            var min = new[] { double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity };
            var max = new[] { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
            foreach (var p in points)
            {
                var v = new[] { p.X,p.Y,p.Z };
                for (int c = 0; c < 3; c++) { min[c] = Math.Min(min[c],v[c]); max[c] = Math.Max(max[c],v[c]); }
            }
            return min.Concat(max).ToArray();
        }
        private static double[] LegacySelection(V3d[] points, double percentile, bool single)
        {
            // Preserve each precision's existing represented rank arithmetic, not a new quantile convention.
            long offset = (long)(single ? (double)(points.Length*(float)percentile) : points.Length*percentile)/2;
            long mid = points.Length/2, lo = mid-offset, hi = mid+offset;
            var axes = new[] { points.Select(p => p.X).OrderBy(x => x).ToArray(), points.Select(p => p.Y).OrderBy(x => x).ToArray(), points.Select(p => p.Z).OrderBy(x => x).ToArray() };
            return new[] { axes[0][lo],axes[1][lo],axes[2][lo],axes[0][hi],axes[1][hi],axes[2][hi] };
        }
        private static void Query(Api api, V3d[] points, double percentile, double[] expected, bool enumerable, string label)
        {
            var array = api.Points(points); var sequence = enumerable ? api.Once(array) : null;
            string context = $"{api.Name} {label} count={points.Length} percentile={percentile:R} enumerable={enumerable}";
            double[] actual = null;
            Assert.DoesNotThrow(() => actual = api.Compute(sequence ?? (object)array, percentile), context);
            Assert.That(actual, Is.EqualTo(expected), context);
            if (sequence != null)
            {
                Assert.That(sequence.Enumerations, Is.EqualTo(1), context);
                Assert.That(sequence.Moves, Is.EqualTo(points.Length), context);
                Assert.That(sequence.Disposals, Is.EqualTo(1), context);
            }
            api.Unchanged(array, points, context);
        }
        [Test]
        public void FullPercentileBoundsMatchIndependentCoordinateExtrema()
        {
            foreach (var api in Implementations()) for (int n = 1; n <= 129; n++) for (int layout = 0; layout < 3; layout++)
                foreach (bool reversed in new[] { false,true }) foreach (bool enumerable in new[] { false,true })
                {
                    var points = Points(n,layout); if (reversed) Array.Reverse(points);
                    Query(api,points,1,Extrema(points),enumerable,$"layout={layout} reversed={reversed}");
                }
        }
        [Test]
        public void InteriorPercentilesKeepTheirCoordinateOrderStatistics()
        {
            foreach (var api in Implementations()) for (int n = 1; n <= 129; n++) for (int layout = 0; layout < 3; layout++)
                foreach (double p in new[] { 0,.125,.25,.5,.75,.875,api.Single ? MathF.BitDecrement(1) : Math.BitDecrement(1) })
                    foreach (bool enumerable in new[] { false,true })
                    {
                        var points = Points(n,layout);
                        Query(api,points,p,LegacySelection(points,p,api.Single),enumerable,$"layout={layout}");
                    }
        }
        [Test]
        public void ValidationEmptyAndEnumerationContractsAreUnchanged()
        {
            foreach (var api in Implementations())
            {
                foreach (double p in new[] { double.NegativeInfinity,-1,-(api.Single ? float.Epsilon : double.Epsilon),api.Single ? MathF.BitIncrement(1) : Math.BitIncrement(1),1.25,double.PositiveInfinity })
                {
                    var sequence = api.Once(api.Points(Points(4,0))); sequence.ThrowAfter = 0;
                    Assert.Throws<ArgumentOutOfRangeException>(() => api.Compute(sequence,p), api.Name + " invalid=" + p);
                    Assert.Throws<ArgumentOutOfRangeException>(() => api.Compute(null,p), api.Name + " invalid null=" + p);
                    Assert.That(sequence.Enumerations, Is.Zero, api.Name + " validation before enumeration");
                }
                foreach (double p in new[] { 0,.25,.5,1,double.NaN })
                {
                    var empty = api.Once(api.Points(Array.Empty<V3d>()));
                    Assert.Throws<IndexOutOfRangeException>(() => api.Compute(empty,p), api.Name + " empty=" + p);
                    Assert.That(empty.Enumerations, Is.EqualTo(1)); Assert.That(empty.Moves, Is.Zero); Assert.That(empty.Disposals, Is.EqualTo(1));
                    var nullError = Assert.Throws<ArgumentNullException>(() => api.Compute(null,p));
                    Assert.That(nullError.ParamName, Is.EqualTo("source"));
                }
                foreach (double p in new[] { 0,.5,1 })
                {
                    var sequence = api.Once(api.Points(Points(4,0))); sequence.ThrowAfter = 2;
                    var error = Assert.Throws<InvalidOperationException>(() => api.Compute(sequence,p));
                    Assert.That(error.Message, Is.EqualTo("Stopped enumeration"));
                    Assert.That(sequence.Enumerations, Is.EqualTo(1)); Assert.That(sequence.Moves, Is.EqualTo(2)); Assert.That(sequence.Disposals, Is.EqualTo(1));
                }
                var points = Points(3,0); double[] expected = null;
                try { expected = LegacySelection(points,double.NaN,api.Single); } catch (IndexOutOfRangeException) { }
                if (expected == null) Assert.Throws<IndexOutOfRangeException>(() => api.Compute(api.Points(points),double.NaN),api.Name + " NaN legacy rank");
                else Query(api,points,double.NaN,expected,true,"NaN legacy rank");
            }
        }
    }
}
