using System.Collections.Generic;
using System.Linq;
using Aardvark.Base;
using NUnit.Framework;
using Flags = Aardvark.Base.BbTree.BuildFlags;

namespace Aardvark.Tests.Geometry
{
    [TestFixture]
    public class BbTreeTests
    {
        [Test]
        public void NodeCountCoversExactlyTheReachableInternalNodes()
        {
            foreach (var count in new[] { 4, 37 })
            foreach (var (limit, size) in new[] { (Flags.LeafLimit04, 4), (Flags.LeafLimit08, 8),
                                                  (Flags.LeafLimit16, 16), (Flags.LeafLimit01, 1) })
            foreach (var storage in new[] { Flags.None, Flags.CreateBoxArrays, Flags.CreateCombinedArray,
                                            Flags.CreateBoxArrays | Flags.CreateCombinedArray })
            foreach (var weighted in new[] { false, true })
            {
                var flags = limit | storage;
                var context = $"count={count}, flags={flags}, weighted={weighted}";
                var boxes = Enumerable.Range(0, count).Select(i => new Box3d(2 * i, 0, 0, 2 * i + 1, 1, 1)).ToArray();
                var weights = weighted ? Enumerable.Range(0, count).Select(i => 1 + i % 5).ToArray() : null;
                var tree = new BbTree(boxes, flags, weights);
                var nodes = new HashSet<int>();
                var items = new List<int>();

                void Visit(int index)
                {
                    if (index >= 0)
                    {
                        Assert.That(nodes.Add(index), Is.True, $"Repeated node {index}: {context}");
                        Visit(tree.GetLeft(index));
                        Visit(tree.GetRight(index));
                    }
                    else if (size == 1)
                    {
                        items.Add(-1 - index);
                    }
                    else
                    {
                        int start = -index;
                        int length = tree.LeafArray[start - 1];
                        Assert.That(length, Is.InRange(1, size), context);
                        for (int i = 0; i < length; i++) items.Add(tree.LeafArray[start + i]);
                    }
                }

                Visit(0);
                CollectionAssert.AreEquivalent(Enumerable.Range(0, count), items, context);
                if (count <= size) Assert.That(nodes.Count, Is.EqualTo(1), context);
                Assert.That(tree.NodeCount, Is.EqualTo(nodes.Count), context);
                CollectionAssert.AreEquivalent(Enumerable.Range(0, tree.NodeCount), nodes, context);
                Assert.That(tree.IndexArray.Length, Is.EqualTo(2 * (count - 1)), context);
                int? capacity = flags.HasFlag(Flags.CreateBoxArrays) ? count - 1 : null;
                Assert.That(tree.LeftBoxArray?.Length, Is.EqualTo(capacity), context);
                Assert.That(tree.RightBoxArray?.Length, Is.EqualTo(capacity), context);
            }
        }

        [Test]
        public void EmptyAndSingletonTreesHaveNoInternalNodes()
        {
            foreach (var boxes in new[] { new Box3d[0], new[] { Box3d.Unit } })
            foreach (var flags in new[] { Flags.Default, Flags.LeafLimit04 | Flags.CreateBoxArrays })
            {
                var context = $"count={boxes.Length}, flags={flags}";
                var tree = new BbTree(boxes, flags);
                Assert.That(tree.NodeCount, Is.Zero, context);
                Assert.That(tree.Box3d, Is.EqualTo(boxes.Length == 0 ? Box3d.Invalid : boxes[0]), context);
                Assert.That(tree.IndexArray, Is.Null, context);
                Assert.That(tree.LeafArray, Is.Null, context);
            }
        }
    }
}
